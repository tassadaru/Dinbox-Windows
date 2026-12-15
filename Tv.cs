using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Dinbox TV: runs Dinbox Reborn (https://github.com/tassadaru/Dinbox-Reborn, the patched Dinbox.TV
// Android app, built into Dinbox.exe) in its own Android emulator. Based on the launcher from r0gu3ptm/Dinbox-Windows, used with the
// author's permission. Anything that stops it throws TvUnavailable, and Dinbox Live takes over.

class TvUnavailable : Exception {
 // Permanent: the same thing would fail next time too, so Dinbox opens Dinbox Live straight away
 // until the user picks More options → Try Dinbox TV.
 public readonly bool Permanent;
 public TvUnavailable(string message,bool permanent):base(message){Permanent=permanent;}
}

class TvDeclined : TvUnavailable {
 public TvDeclined():base("Dinbox TV isn't set up on this PC.",true){}
}

interface ITvHost {
 void Status(string text);
 void Progress(long done,long total);
 bool Ask(string title,string text,string details,string yes,string no);
}

class Tv {
 internal const string Name="DinboxReborn",Package="tv.dinboxtv.stb";
 internal const string Activity=Package+"/ru.dienet.wolfy.tv.androidstb.view.SplashActivity";
 // Dinbox Home (home/ in this repository): Android's home screen here; it opens Dinbox when Android starts.
 internal const string HomePackage="io.github.tassadaru.dinboxhome",HomeActivity=HomePackage+"/.HomeActivity";
 // The emulator's console port (its adb port is the next one) and Dinbox's own adb server port sit
 // above 35000, away from the ports old adb copies and other emulators use (5037, 5554-5585).
 // Each start picks ports Windows lets us open; Dinbox connects to the emulator directly.
 internal const int DefaultPort=35582;
 const int DefaultAdbPort=37041;
 internal const string Target="android-35";
 internal const string ImageId="system-images;android-35;google_apis_playstore;x86_64";
 internal const string ImageDir=@"system-images\android-35\google_apis_playstore\x86_64";
 // The emulator has trouble with non-ASCII paths, e.g. a Windows user name with ș or ă.
 internal static readonly string Root=Ascii(Program.DataDir)?Program.DataDir:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"DinboxWindows");
 static readonly string home=Path.Combine(Root,"avd");
 internal static readonly string LogFile=Path.Combine(Program.DataDir,"startup.log");
 string emulatorLog=Path.Combine(Program.DataDir,"emulator.log");
 int port=DefaultPort,adbPort=DefaultAdbPort;
 static bool adbProcessesLogged;
 string serial="emulator-"+DefaultPort;   // becomes 127.0.0.1:<port+1> after a direct adb connect
 string Device{get{return "-s "+serial+" ";}}

 readonly ITvHost host;
 readonly CancellationToken token;
 internal bool headless;
 string sdk,adb,emulator;
 Dictionary<string,string> env;
 Process child;

 internal Tv(ITvHost host,CancellationToken token){this.host=host;this.token=token;}

 internal static bool Ascii(string s){return s.All(c=>c<128);}
 internal static void Log(string message){
   try{Directory.CreateDirectory(Program.DataDir);File.AppendAllText(LogFile,DateTime.Now.ToString("HH:mm:ss")+" "+message+Environment.NewLine);}
   catch(Exception){}
 }
 void Report(string message){Log(message);host.Status(message);}
 static string Gb(long bytes){return (bytes/1073741824.0).ToString("0.0")+" GB";}
 static string Mb(long bytes){return (bytes/1048576.0).ToString("0")+" MB";}
 static string FirstLines(string text,int count){
   return string.Join(" ",(text??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Trim()).Where(l=>l.Length>0).Take(count));
 }

 // Runs a tool and returns stdout+stderr. Stops early when the user cancels.
 static string Exec(string file,string args,int seconds,Dictionary<string,string> vars,CancellationToken stop,out int code){
   var info=new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   if(vars!=null)foreach(var v in vars)info.EnvironmentVariables[v.Key]=v.Value;
   using(var p=Process.Start(info)){
     var output=p.StandardOutput.ReadToEndAsync();
     var error=p.StandardError.ReadToEndAsync();
     var timer=Stopwatch.StartNew();
     while(!p.WaitForExit(250)){
       if(stop.IsCancellationRequested){Kill(p);stop.ThrowIfCancellationRequested();}
       if(timer.Elapsed.TotalSeconds>seconds){
         Kill(p);
         throw new TvUnavailable("Android didn't answer in time ("+Path.GetFileNameWithoutExtension(file)+" "+args.Split(' ').Last()+"). Close the Dinbox emulator window and try again.",false);
       }
     }
     code=p.ExitCode;
     return (Collect(output)+" "+Collect(error)).Trim();
   }
 }
 static string Collect(Task<string> t){try{return t.Wait(3000)?t.Result:"";}catch(Exception){return "";}}
 static void Kill(Process p){try{if(!p.HasExited)p.Kill();}catch(Exception){}}
 string Shell(string file,string args,int seconds,CancellationToken stop){int code;return Exec(file,args,seconds,env,stop,out code);}
 string Adb(string args,int seconds=10){
   string answer=Shell(adb,args,seconds,token);
   if(answer.Contains("doesn't match this client")&&!adbProcessesLogged){
     adbProcessesLogged=true;
     Log("Another adb took over Dinbox's adb port "+adbPort+":");
     LogAdbProcesses();
   }
   return answer;
 }

 internal void Launch(){
   Directory.CreateDirectory(Root);
   Directory.CreateDirectory(home);
   try{File.WriteAllText(LogFile,"");}catch(Exception){}
   Report("Checking Dinbox TV…");
   sdk=Sdk.Find()??SetUp();
   adb=Path.Combine(sdk,@"platform-tools\adb.exe");
   emulator=Path.Combine(sdk,@"emulator\emulator.exe");
   adbPort=ChooseAdbPort();
   env=Variables();
   Log("Android SDK: "+sdk+" | adb server port "+adbPort);
   token.ThrowIfCancellationRequested();
   CheckAcceleration();
   PrepareDevice();
   ChoosePort();
   Log("adb: "+FirstLines(Adb("version",30),1));
   if(!Adb("devices",30).Contains(serial+"\t")){
     if(EmulatorRunning())Log("Dinbox's emulator is already running; connecting to it.");
     else StartEmulator();
   }
   WaitForBoot();
   if(serial.StartsWith("emulator-")){
     string name=Adb(Device+"emu avd name").Split('\r','\n')[0].Trim();
     if(name!=Name)throw new TvUnavailable("Port "+port+" is already used by another Android emulator ("+name+"). Close it and open Dinbox again.",false);
   }
   Adb(Device+"shell wm dismiss-keyguard");
   // An empty or error answer means adb lost Android, not that the processor is wrong: ask again.
   string abis="";
   for(int i=0;i<4;i++){
     EnsureConnected();
     abis=Adb(Device+"shell getprop ro.product.cpu.abilist");
     if(Regex.IsMatch(abis,@"^[a-z0-9_,-]+$")&&abis.Contains("x86"))break;
     Log("No processor answer from Android yet: "+abis);
     Thread.Sleep(3000);
   }
   Log("ABIs: "+abis);
   if(!abis.Contains("x86"))
     throw new TvUnavailable("Dinbox lost its connection to Android while it was starting. Open Dinbox again.",false);
   if(!abis.Contains("arm64-v8a")&&!abis.Contains("armeabi-v7a"))
     throw new TvUnavailable("This Android emulator image can't run ARM apps, and Dinbox Reborn "+BuildInfo.ApkName+" is built for ARM (like every Fire TV and Android TV box).",true);
   int installed=Installed(Package);
   Log("Installed versionCode "+installed+", built-in "+BuildInfo.ApkCode);
   if(installed<BuildInfo.ApkCode)Install();
   SetUpHome();
   // Lets Dinbox Reborn's own updater install new releases inside the emulator without a detour
   // through Android's settings (it still checks each download's SHA-256).
   Adb(Device+"shell appops set "+Package+" REQUEST_INSTALL_PACKAGES allow");
   Report("Opening Dinbox…");
   string launch=Adb(Device+"shell am start -W -n "+Activity,45);
   if(!launch.Contains("Status: ok")&&!launch.Contains("Activity not started, intent has been delivered"))
     throw new TvUnavailable("Dinbox didn't open: "+FirstLines(launch,2),false);
   Thread.Sleep(3500);
   if(!Adb(Device+"shell pidof "+Package).Any(char.IsDigit))throw new TvUnavailable("Dinbox closed while it was starting.",false);
   if(!headless)try{Maximize(port);}catch(Exception ex){Log("Window sizing skipped. "+ex.Message);}
   Report("Dinbox TV started.");
 }

 Dictionary<string,string> Variables(){
   var vars=new Dictionary<string,string>();
   vars["ANDROID_AVD_HOME"]=home;
   vars["ANDROID_HOME"]=sdk;
   vars["ANDROID_SDK_ROOT"]=sdk;
   vars["ANDROID_ADB_SERVER_PORT"]=adbPort.ToString();
   // The emulator also runs "adb" by name: make that find Dinbox's adb, not another one on the PATH
   // (an old C:\adb\adb.exe took over Dinbox's adb server this way on a real PC).
   vars["PATH"]=Path.Combine(sdk,"platform-tools")+";"+Path.Combine(sdk,"emulator")+";"+(Environment.GetEnvironmentVariable("PATH")??"");
   if(Root!=Program.DataDir){
     string user=Path.Combine(Root,"android-home"),temp=Path.Combine(Root,"tmp");
     Directory.CreateDirectory(user);Directory.CreateDirectory(temp);
     vars["ANDROID_USER_HOME"]=user;
     vars["ANDROID_EMULATOR_HOME"]=user;
     vars["ANDROID_TMP"]=temp;
   }
   return vars;
 }

 string SetUp(){
   string root=Sdk.Private;
   Report("Checking Google's Android emulator downloads…");
   List<SdkPart> parts;
   Dictionary<string,string> licences;
   try{parts=Sdk.Missing(root,out licences);}
   catch(Exception e){
     Log(e.ToString());
     throw new TvUnavailable("Dinbox TV couldn't reach Google's download server (dl.google.com) to set up the Android emulator. Check the internet connection. ("+e.GetBaseException().Message+")",false);
   }
   long total=parts.Sum(p=>p.Size);
   long need=total*3+(5L<<30);
   var drive=new DriveInfo(Path.GetPathRoot(root));
   if(drive.AvailableFreeSpace<need)
     throw new TvUnavailable("Dinbox TV needs about "+Gb(need)+" free on drive "+drive.Name+" for the Android emulator; "+Gb(drive.AvailableFreeSpace)+" is free.",false);
   string list=string.Join("\n",parts.Select(p=>"•  "+p.Title+"  ("+(p.Size<(1L<<30)?Mb(p.Size):Gb(p.Size))+")"));
   string text="Dinbox TV runs Dinbox Reborn "+BuildInfo.ApkName+" in Google's Android Emulator, which isn't on this PC yet.\n\n"+
     "Download it now from Google (dl.google.com)? About "+Gb(total)+":\n"+list+"\n\n"+
     "It's saved in "+root+" and only downloaded once. Choosing \"Accept and download\" means you accept Google's licence terms below.";
   string details=string.Join("\r\n\r\n",parts.SelectMany(p=>p.Licences).Distinct().Where(licences.ContainsKey)
     .Select(id=>"=====  "+id+"  =====\r\n\r\n"+licences[id].Replace("\r\n","\n").Replace("\n","\r\n")));
   if(details.Length==0)details="Google's licence text wasn't included in its download list. See https://developer.android.com/studio/terms";
   if(!host.Ask("Set up Dinbox TV",text,details,"Accept and download","Use Dinbox Live"))throw new TvDeclined();
   Log("Licences accepted: "+string.Join(", ",parts.SelectMany(p=>p.Licences).Distinct()));
   for(int i=0;i<parts.Count;i++){
     var part=parts[i];
     string label="Downloading "+part.Title+" ("+(i+1)+" of "+parts.Count+")";
     Report(label+"…");
     string zip;
     try{
       zip=Sdk.Download(part,root,(done,size)=>{
         if(done<0){host.Progress(0,0);host.Status("Checking "+part.Title+"…");}
         else{host.Progress(done,size);host.Status(label+"\n"+Mb(done)+" of "+Mb(size));}
       },token);
       host.Progress(0,0);
       Report("Unpacking "+part.Title+"…");
       Sdk.Unpack(part,zip,root);
     }
     catch(OperationCanceledException){throw;}
     catch(Exception e){
       Log(e.ToString());
       throw new TvUnavailable("Setting up the Android emulator stopped: "+e.GetBaseException().Message+"\nOpen Dinbox again to continue; finished downloads are kept.",false);
     }
   }
   if(!Sdk.Complete(root))throw new TvUnavailable("The Android emulator is incomplete after the download. Open Dinbox again to retry.",false);
   return root;
 }

 void CheckAcceleration(){
   Report("Checking hardware virtualisation…");
   int code;
   string output=Exec(emulator,"-accel-check",60,env,token,out code);
   Log("accel-check "+code+": "+output);
   if(code==0)return;
   string reason=FirstLines(output,4);
   if(!headless&&host.Ask("Dinbox TV needs virtualisation",
       "This PC can't run the Android emulator yet:\n\n"+reason+"\n\n"+
       "It needs virtualisation (Intel VT-x or AMD-V / SVM) turned on in the BIOS/UEFI, and the Windows feature \"Windows Hypervisor Platform\".\n\n"+
       "Turn on Windows Hypervisor Platform now? Windows asks for administrator permission; restart the PC afterwards.",
       null,"Turn it on","Not now")){
     try{
       using(var p=Process.Start(new ProcessStartInfo("dism.exe","/online /enable-feature /featurename:HypervisorPlatform /all /norestart"){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden})){
         p.WaitForExit();
         Log("dism exit "+p.ExitCode);
         if(p.ExitCode==0||p.ExitCode==3010)
           throw new TvUnavailable("Windows Hypervisor Platform is now on. Restart the PC and open Dinbox again for Dinbox TV. If it still can't start, turn on virtualisation in the BIOS/UEFI.",false);
         throw new TvUnavailable("Windows couldn't turn on Windows Hypervisor Platform (code "+p.ExitCode+"). Turn it on in Windows Features (optionalfeatures.exe), then restart.",false);
       }
     }catch(System.ComponentModel.Win32Exception){Log("Administrator prompt declined.");}
   }
   throw new TvUnavailable("Dinbox TV can't run on this PC until virtualisation is on ("+reason+").",true);
 }

 void PrepareDevice(){
   string dir=Path.Combine(home,Name+".avd");
   Directory.CreateDirectory(dir);
   File.WriteAllText(Path.Combine(home,Name+".ini"),"avd.ini.encoding=UTF-8\r\npath="+dir+"\r\ntarget="+Target+"\r\n");
   string config=Path.Combine(dir,"config.ini");
   if(!File.Exists(config))Embedded.Extract("config",config);
 }

 static bool Free(int p){
   try{var l=new TcpListener(IPAddress.Loopback,p);l.ExclusiveAddressUse=true;l.Start();l.Stop();return true;}
   catch(SocketException){return false;}
 }

 // Re-uses the port of an emulator that is already running, otherwise the first free pair.
 void ChoosePort(){
   int saved;
   bool known=int.TryParse(Program.Setting("tvport"),out saved)&&saved>=35000&&saved<=39998&&saved%2==0;
   bool running=EmulatorRunning();
   if(running&&!known){
     // Left over from an older Dinbox on the old ports: stop it, a fresh start uses the new ones.
     Log("Stopping Dinbox's emulator from an earlier version.");
     foreach(int id in EmulatorProcesses())
       if(id>0)try{using(var p=Process.GetProcessById(id))p.Kill();}catch(Exception){}
     Thread.Sleep(3000);
     running=false;
   }
   if(known&&running)port=saved;
   else{
     var candidates=new List<int>();
     if(known)candidates.Add(saved);
     if(!candidates.Contains(DefaultPort))candidates.Add(DefaultPort);
     for(int p=DefaultPort+2;p<=35998;p+=2)candidates.Add(p);
     port=candidates.FirstOrDefault(candidate=>Free(candidate)&&Free(candidate+1));
     if(port==0){
       port=DefaultPort;
       Log("No usable emulator port between 35582 and 35999; trying "+port+" anyway.");
     }
   }
   try{
     int code;
     string ranges=Exec("netsh.exe","interface ipv4 show excludedportrange protocol=tcp",15,null,token,out code);
     Log("Windows reserved TCP ports: "+Regex.Replace(ranges,@"\s+"," ").Trim());
   }catch(OperationCanceledException){throw;}
   catch(Exception){}
   serial="emulator-"+port;
   Program.Save("tvport",port.ToString());
   Log("Emulator ports "+port+"/"+(port+1)+(running?" (emulator already running)":""));
 }

 // The emulator's own messages go to emulator.log (through cmd, so nothing breaks when Dinbox.exe exits).
 void LogEmulatorOutput(){
   try{
     using(var f=new FileStream(emulatorLog,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
     using(var r=new StreamReader(f)){
       var lines=r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
       var tail=lines.Skip(Math.Max(0,lines.Length-40));
       Log(Path.GetFileName(emulatorLog)+", last "+Math.Min(40,lines.Length)+" lines:"+Environment.NewLine+"    "+string.Join(Environment.NewLine+"    ",tail));
     }
   }catch(Exception e){Log(Path.GetFileName(emulatorLog)+" unreadable: "+e.Message);}
 }

 // A log file Windows lets us write: emulator.log, or a dated one while an old emulator helper
 // (netsimd keeps running after the emulator) still holds emulator.log open.
 static string NewEmulatorLog(){
   string path=Path.Combine(Program.DataDir,"emulator.log");
   try{using(new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite))return path;}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
   try{
     foreach(var old in Directory.GetFiles(Program.DataDir,"emulator-*.log").OrderByDescending(f=>f).Skip(3))
       try{File.Delete(old);}catch(Exception){}
   }catch(Exception){}
   return Path.Combine(Program.DataDir,"emulator-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".log");
 }

 // Stops programs still running from Dinbox's own emulator folder (netsimd and the like stay behind
 // after the emulator closes). Never touches an Android Studio SDK that Dinbox merely borrows.
 void KillLeftovers(){
   if(sdk==null||!string.Equals(sdk,Sdk.Private,StringComparison.OrdinalIgnoreCase))return;
   string dir=Path.Combine(sdk,"emulator").ToLowerInvariant()+"\\";
   try{
     using(var search=new ManagementObjectSearcher("SELECT ProcessId, ExecutablePath FROM Win32_Process"))
       foreach(ManagementObject o in search.Get())
         using(o){
           string path=Convert.ToString(o["ExecutablePath"]).ToLowerInvariant();
           if(!path.StartsWith(dir))continue;
           Log("Stopping leftover "+Path.GetFileName(path)+" ("+o["ProcessId"]+")");
           try{using(var p=Process.GetProcessById(Convert.ToInt32(o["ProcessId"])))p.Kill();}catch(Exception){}
         }
   }catch(Exception e){Log("Leftover check failed: "+e.Message);}
 }

 void StartEmulator(){
   Report("Starting Android. The first start takes a few minutes.");
   KillLeftovers();
   emulatorLog=NewEmulatorLog();
   string args="-avd "+Name+" -ports "+port+","+(port+1)+" -no-snapshot -no-boot-anim -no-metrics"+(headless?" -no-window -no-audio":"");
   Log("emulator "+args);
   string shell=Environment.GetEnvironmentVariable("ComSpec")??"cmd.exe";
   var info=new ProcessStartInfo(shell,"/d /s /c \"\""+emulator+"\" "+args+" > \""+emulatorLog+"\" 2>&1\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=sdk};
   foreach(var v in env)info.EnvironmentVariables[v.Key]=v.Value;
   child=Process.Start(info);
 }

 void WaitForBoot(){
   var timer=Stopwatch.StartNew();
   var check=Stopwatch.StartNew();
   bool restarted=false,connected=false;
   while(Adb(Device+"shell getprop sys.boot_completed")!="1"){
     token.ThrowIfCancellationRequested();
     if(child!=null&&child.HasExited&&child.ExitCode!=0)
       {LogEmulatorOutput();throw new TvUnavailable("The Android emulator stopped (exit code "+child.ExitCode+"). Check that virtualisation is on.",false);}
     if(timer.Elapsed.TotalMinutes>8){LogEmulatorOutput();throw new TvUnavailable("Android didn't finish starting within 8 minutes. Close the Dinbox emulator window and try again.",false);}
     if(check.Elapsed.TotalSeconds>=30){
       check.Restart();
       string devices=Adb("devices",30);
       Log("adb devices: "+devices.Replace("\r","").Replace("\n"," | "));
       if(timer.Elapsed.TotalSeconds>40&&!EmulatorRunning()){
         LogEmulatorOutput();
         throw new TvUnavailable("The Android emulator closed before Android finished starting. Open Dinbox again.",false);
       }
       // adb hasn't found the emulator by itself: connect to its adb port directly.
       if(!connected&&timer.Elapsed.TotalSeconds>45&&!devices.Contains(serial)){
         connected=true;
         string direct="127.0.0.1:"+(port+1);
         string answer=Adb("connect "+direct,30);
         Log("adb connect "+direct+": "+answer);
         if(answer.Contains("connected to"))serial=direct;
       }
       // Still nothing: restart adb's server once, look again, and keep the emulator's messages.
       if(!restarted&&timer.Elapsed.TotalSeconds>90&&!devices.Contains(serial)){
         restarted=true;
         LogEmulatorOutput();
         Log("adb kill-server: "+Adb("kill-server",30));
         Log("adb start-server: "+Adb("start-server",60));
         string direct="127.0.0.1:"+(port+1);
         string answer=Adb("connect "+direct,30);
         Log("adb connect "+direct+": "+answer);
         if(answer.Contains("connected to"))serial=direct;
       }
     }
     Thread.Sleep(1500);
   }
   Log("Android started after "+(int)timer.Elapsed.TotalSeconds+" s");
   // On a first start Android reports "booted" well before its package manager can install apps.
   Report("Waiting for Android to be ready…");
   var ready=Stopwatch.StartNew();
   while(!Adb(Device+"shell pm path android",20).Contains("package:")&&ready.Elapsed.TotalMinutes<3){
     token.ThrowIfCancellationRequested();
     Thread.Sleep(2000);
   }
   Log("Package manager ready after "+(int)ready.Elapsed.TotalSeconds+" s");
 }

 int Installed(string package){
   var m=Regex.Match(Adb(Device+"shell dumpsys package "+package,20),@"versionCode=(\d+)");
   int v;
   return m.Success&&int.TryParse(m.Groups[1].Value,out v)?v:0;
 }

 void Install(){
   Report("Installing Dinbox Reborn "+BuildInfo.ApkName+"…");
   string path=Path.Combine(home,"Dinbox.apk");
   try{
     Embedded.Extract("app",path);
     if(Embedded.Sha256(path)!=BuildInfo.ApkSha256)throw new TvUnavailable("The Dinbox app inside Dinbox.exe is damaged. Download Dinbox.exe again.",false);
     // Play Protect would otherwise check (and can hold up) an app installed over adb in this private emulator.
     Adb(Device+"shell settings put global verifier_verify_adb_installs 0");
     string result=InstallApk(path,true);
     if(result.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE")||result.Contains("signatures do not match")){
       if(!host.Ask("Replace the Dinbox app?",
           "The Dinbox app already inside Dinbox TV is signed differently; it's probably the original Dinbox.\n\n"+
           "To install Dinbox Reborn "+BuildInfo.ApkName+" it has to be removed first. Its login and settings are deleted, so you sign in to Dinbox again afterwards.",
           null,"Replace it","Keep the current app")){Log("Kept the installed app.");return;}
       Log("uninstall: "+Adb(Device+"uninstall "+Package,60));
       result=InstallApk(path,false);
     }
     if(result.Contains("INSTALL_FAILED_VERSION_DOWNGRADE"))return;
     if(result.Contains("NO_MATCHING_ABIS"))throw new TvUnavailable("This Android emulator image can't run Dinbox Reborn (no ARM support).",true);
     if(!result.Contains("Success")){
       string reason=Reason(result);
       throw new TvUnavailable(reason.Length>0?"Android refused to install Dinbox: "+reason
         :"Android didn't accept the Dinbox app and gave no reason. Open Dinbox again; if it keeps happening, report it with startup.log.",false);
     }
   }finally{try{File.Delete(path);}catch(Exception){}}
 }

 // Installs Dinbox Home and makes it Android's home screen, so Android opens Dinbox by itself every
 // time it starts, even without Dinbox.exe. Dinbox TV still works without it, so nothing here is fatal.
 void SetUpHome(){
   if(BuildInfo.HomeCode<=0||!Embedded.Has("home"))return;
   try{
     int installed=Installed(HomePackage);
     Log("Dinbox Home versionCode "+installed+", built-in "+BuildInfo.HomeCode);
     if(installed<BuildInfo.HomeCode){
       Report("Setting Android to open Dinbox when it starts…");
       string path=Path.Combine(home,"DinboxHome.apk");
       try{
         Embedded.Extract("home",path);
         string result=InstallApk(path,true);
         // Each build of Dinbox Home has its own signature; it keeps no data, so just reinstall it.
         if(result.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE")||result.Contains("signatures do not match")){
           Log("uninstall Dinbox Home: "+Adb(Device+"uninstall "+HomePackage,60));
           result=InstallApk(path,false);
         }
         if(!result.Contains("Success")&&!result.Contains("INSTALL_FAILED_VERSION_DOWNGRADE")){Log("Dinbox Home not installed.");return;}
       }finally{try{File.Delete(path);}catch(Exception){}}
     }
     Log("set-home-activity: "+Adb(Device+"shell cmd package set-home-activity "+HomeActivity,20));
   }catch(OperationCanceledException){throw;}
   catch(Exception e){Log("Dinbox Home skipped: "+e.Message);}
 }

 // Dinbox's own adb server version, from "Android Debug Bridge version 1.0.41" (41).
 int ClientVersion(){
   int code;
   var m=Regex.Match(Exec(adb,"version",30,null,token,out code),@"version 1\.0\.(\d+)");
   int v;
   return m.Success&&int.TryParse(m.Groups[1].Value,out v)?v:-1;
 }

 // Asks whatever listens on this port for its adb version ("host:version"), without disturbing it.
 static int AdbServerVersion(int p){
   try{
     using(var client=new TcpClient()){
       if(!client.ConnectAsync(IPAddress.Loopback,p).Wait(2000))return -1;
       var stream=client.GetStream();
       stream.ReadTimeout=2000;
       var request=Encoding.ASCII.GetBytes("000chost:version");
       stream.Write(request,0,request.Length);
       var buffer=new byte[12];
       int n=0,r;
       while(n<12&&(r=stream.Read(buffer,n,12-n))>0)n+=r;
       string text=Encoding.ASCII.GetString(buffer,0,n);
       return n==12&&text.StartsWith("OKAY")?Convert.ToInt32(text.Substring(8,4),16):-1;
     }
   }catch(Exception){return -1;}
 }

 // A free port, or one where Dinbox's own adb server (same version) already runs.
 int ChooseAdbPort(){
   int mine=ClientVersion(),saved;
   var candidates=new List<int>();
   if(int.TryParse(Program.Setting("adbport"),out saved)&&saved>=35000&&saved<=39999)candidates.Add(saved);
   if(!candidates.Contains(DefaultAdbPort))candidates.Add(DefaultAdbPort);
   for(int p=DefaultAdbPort+2;p<=37999;p+=2)candidates.Add(p);
   foreach(int p in candidates){
     if(Free(p)){Program.Save("adbport",p.ToString());return p;}
     int theirs=AdbServerVersion(p);
     if(theirs==mine&&mine>0){Program.Save("adbport",p.ToString());return p;}
     Log("Port "+p+" is in use"+(theirs>0?" by another adb (version "+theirs+")":"")+"; trying another.");
   }
   return DefaultAdbPort;
 }

 // Makes sure adb still has the emulator (another adb may have restarted adb's server meanwhile).
 void EnsureConnected(){
   string devices=Adb("devices",30);
   if(devices.Contains(serial+"\tdevice"))return;
   string direct="127.0.0.1:"+(port+1);
   string answer=Adb("connect "+direct,30);
   Log("adb devices: "+devices.Replace("\r","").Replace("\n"," | ")+" -> connect "+direct+": "+answer);
   if(answer.Contains("connected to"))serial=direct;
 }

 // Every running adb-like program, with the program that started it: shows who fights over adb.
 static void LogAdbProcesses(){
   try{
     using(var search=new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name, ExecutablePath, CommandLine FROM Win32_Process WHERE Name LIKE '%adb%'"))
       foreach(ManagementObject o in search.Get())
         using(o){
           string parent="?";
           try{
             using(var q=new ManagementObjectSearcher("SELECT Name, CommandLine FROM Win32_Process WHERE ProcessId = "+Convert.ToInt32(o["ParentProcessId"])))
               foreach(ManagementObject p in q.Get())using(p)parent=Convert.ToString(p["CommandLine"]??p["Name"]);
           }catch(Exception){}
           Log("  adb process "+o["ProcessId"]+": "+Convert.ToString(o["CommandLine"]??o["ExecutablePath"]??o["Name"])+" | started by: "+parent);
         }
   }catch(Exception e){Log("  adb process list unavailable: "+e.Message);}
 }

 // adb install, up to three tries: right after a first boot Android may refuse without a reason.
 // Later tries copy the APK to the device first (--no-streaming), which also gives clearer errors.
 string InstallApk(string path,bool replace){
   string result="";
   for(int attempt=1;attempt<=3;attempt++){
     token.ThrowIfCancellationRequested();
     if(attempt>1)EnsureConnected();
     result=Adb(Device+"install "+(replace?"-r ":"")+(attempt>1?"--no-streaming ":"")+"\""+path+"\"",240);
     Log("install (try "+attempt+"): "+result);
     if(result.Contains("Success")||Regex.IsMatch(result,"INSTALL_FAILED_|INSTALL_PARSE_FAILED_|signatures do not match"))break;
     if(attempt<3){
       Report("Android isn't ready to install Dinbox yet, trying again…");
       for(int i=0;i<10;i++){token.ThrowIfCancellationRequested();Thread.Sleep(1000);}
     }
   }
   return result;
 }

 // The useful part of adb's answer, without its progress lines and the APK's path.
 static string Reason(string result){
   var lines=(result??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Trim())
     .Where(l=>l.Length>0&&!l.StartsWith("Performing ")&&!Regex.IsMatch(l,@"file pushed|^\[\s*\d+%\]"));
   string text=string.Join(" ",lines);
   text=Regex.Replace(text,@"adb(\.exe)?: failed to install .*?\.apk:\s*","").Trim();
   return text.Length>300?text.Substring(0,300)+"…":text;
 }

 // Process ids of this AVD's emulator (qemu) processes.
 static List<int> EmulatorProcesses(){
   var ids=new List<int>();
   try{
     using(var search=new ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name LIKE 'qemu-system%' OR Name = 'emulator.exe'"))
       foreach(ManagementObject o in search.Get())
         using(o){
           string line=Convert.ToString(o["CommandLine"]);
           if(line.Contains("-avd "+Name)||line.Contains(Name+".avd"))ids.Add(Convert.ToInt32(o["ProcessId"]));
         }
   }catch(Exception e){Log("Process list unavailable: "+e.Message);ids.Add(-1);}   // unknown: assume running
   return ids;
 }
 static bool EmulatorRunning(){return EmulatorProcesses().Count>0;}

 // Only stops an emulator this run started (after a failure or when the user picks Dinbox Live).
 internal void StopEmulator(){
   if(child==null)return;
   if(serial.StartsWith("emulator-"))
     try{Log("emu kill: "+Shell(adb,Device+"emu kill",10,CancellationToken.None));Thread.Sleep(1500);}catch(Exception){}
   foreach(int id in EmulatorProcesses())
     if(id>0)try{using(var p=Process.GetProcessById(id))p.Kill();}catch(Exception){}
   Kill(child);
   child=null;
   KillLeftovers();
 }

 [StructLayout(LayoutKind.Sequential)] struct Bounds {public int left,top,right,bottom;}
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Bounds b);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int d,uint flags);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds b);
 [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

 // Fits the 16:9 emulator picture to the monitor, leaving room for the taskbar and emulator controls.
 internal static bool Maximize(int port){
   IntPtr previous=IntPtr.Zero;
   try{previous=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
   try{
     string title="Android Emulator - "+Name+":"+port;
     for(int i=0;i<10;i++){
       foreach(var p in Process.GetProcessesByName("qemu-system-x86_64"))
       using(p){
         if(p.MainWindowTitle!=title)continue;
         var h=p.MainWindowHandle;
         if(h==IntPtr.Zero)continue;
         if(IsIconic(h)){ShowWindowAsync(h,9);Thread.Sleep(350);}
         Bounds b,c;
         if(!GetWindowRect(h,out b)||!GetClientRect(h,out c))continue;
         var work=Screen.FromHandle(h).WorkingArea;
         int dx=b.right-b.left-c.right,dy=b.bottom-b.top-c.bottom;
         int scale=Math.Min((work.Width-dx-60)/16,(work.Height-dy)/9);
         int w=scale*16+dx,d=scale*9+dy;
         PostMessage(h,0x231,IntPtr.Zero,IntPtr.Zero);
         SetWindowPos(h,IntPtr.Zero,work.X+(work.Width-w-50)/2,work.Y+(work.Height-d)/2,w,d,0x0004);
         PostMessage(h,0x232,IntPtr.Zero,IntPtr.Zero);
         Thread.Sleep(1200);
         if(!GetWindowRect(h,out b))continue;
         Log("Window "+(b.right-b.left)+" x "+(b.bottom-b.top)+" at "+b.left+","+b.top+" work area "+work+" maximised="+IsZoomed(h));
         return Math.Abs(b.bottom-b.top-d)<15;
       }
       Thread.Sleep(250);
     }
     return false;
   }finally{
     if(previous!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(previous);}catch(EntryPointNotFoundException){}
   }
 }

 class LogHost : ITvHost {
   public void Status(string text){}
   public void Progress(long done,long total){}
   public bool Ask(string title,string text,string details,string yes,string no){Log("Question \""+title+"\": no (test run)");return false;}
 }

 // Dinbox.exe --test-tv: headless start with an emulator that is already set up.
 internal static int HeadlessTest(){
   var tv=new Tv(new LogHost(),CancellationToken.None);
   tv.headless=true;
   try{tv.Launch();return 0;}
   catch(Exception e){Log(e.ToString());return 1;}
 }
}
