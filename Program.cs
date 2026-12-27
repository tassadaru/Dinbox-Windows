using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Dinbox for Windows: the Dinbox portal (the same one the Android box opens) in a Windows window, through
// Microsoft Edge WebView2. Dinbox.exe plays the role of the Android app: it answers the portal's commands and
// plays the video, with the browser's own player or with the built-in VLC.
//
//   Dinbox.exe                       open Dinbox in a window (F11: full screen)
//   Dinbox.exe --fullscreen          open full screen
//   Dinbox.exe --windowed            open in a window (the default; kept for older shortcuts)
//   Dinbox.exe --player auto|web|vlc which player plays the channels (remembered)
//   Dinbox.exe --debug               developer tools (F12 / Ctrl+Shift+I) and a detailed log
//   Dinbox.exe --portal <url>        another portal address (for testing)
//   Dinbox.exe --selftest <page> <folder>   automatic test (tests\selftest.ps1)
//   Dinbox.exe --install-update <exe> <pid> the updater's second half, run by the new version (Updater.cs)
//   Dinbox.exe --update-check <feed>        the self-test's update check, without a window

static class Program {
 internal static readonly string DataDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DinboxWindows");
 static readonly string settingsFile=Path.Combine(DataDir,"settings.txt");
 internal static readonly string LogFile=Path.Combine(DataDir,"dinbox.log");
 internal const string DefaultPortal="https://portal.cri007.pro";
 static readonly object fileLock=new object();
 internal static Options Opt=new Options();

 internal static void Log(string text){
   lock(fileLock){
     try{
       Directory.CreateDirectory(DataDir);
       var info=new FileInfo(LogFile);
       if(info.Exists&&info.Length>2*1024*1024){
         File.Copy(LogFile,Path.Combine(DataDir,"dinbox.old.log"),true);
         File.Delete(LogFile);
       }
       File.AppendAllText(LogFile,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ")+text+Environment.NewLine,Encoding.UTF8);
     }catch(Exception){}
   }
 }

 // Addresses in the log without their query (stream addresses carry an access token).
 internal static string SafeUrl(string url){
   if(url==null)return null;
   int q=url.IndexOf('?');
   return q>=0&&(url.StartsWith("http://")||url.StartsWith("https://"))?url.Substring(0,q)+"?…":url;
 }

 // Dinbox 0.2.0–0.2.2 wrote the portal's saved settings (account and password) and stream tokens into the log.
 // Those lines go; the rest of the log stays.
 static void CleanOldLogs(){
   foreach(var file in new[]{LogFile,Path.Combine(DataDir,"dinbox.old.log")}){
     try{
       if(!File.Exists(file))continue;
       var lines=File.ReadAllLines(file,Encoding.UTF8);
       var kept=lines.Where(l=>!l.Contains("_settingsset(")).Select(l=>Regex.Replace(l,@"(https?://[^\s""?]+)\?[^\s""]*","$1?…")).ToArray();
       if(kept.Length!=lines.Length||!kept.SequenceEqual(lines))File.WriteAllLines(file,kept,new UTF8Encoding(false));
     }catch(Exception){}
   }
 }

 internal static string Setting(string key){
   lock(fileLock){
     try{
       if(File.Exists(settingsFile))
         foreach(var line in File.ReadAllLines(settingsFile,Encoding.UTF8))
           if(line.StartsWith(key+"="))return line.Substring(key.Length+1);
     }catch(Exception){}
   }
   return null;
 }

 internal static void Save(string key,string value){
   lock(fileLock){
     try{
       Directory.CreateDirectory(DataDir);
       var lines=File.Exists(settingsFile)?File.ReadAllLines(settingsFile,Encoding.UTF8).Where(l=>!l.StartsWith(key+"=")).ToList():new List<string>();
       if(value!=null)lines.Add(key+"="+value);
       File.WriteAllLines(settingsFile,lines,new UTF8Encoding(false));
     }catch(Exception){}
   }
 }

 // A setting that is made once and then kept (the device's identity): created by make() the first time.
 internal static string Kept(string key,Func<string> make){
   string value=Setting(key);
   if(string.IsNullOrEmpty(value)){value=make();Save(key,value);}
   return value;
 }

 [STAThread] static int Main(string[] args){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   try{Opt=Options.Parse(args);}
   catch(ArgumentException e){MessageBox.Show(e.Message+"\n\n"+Options.Usage,"Dinbox");return 64;}
   Native.DpiAware();
   if(Opt.InstallTarget!=null)return Updater.Install(Opt.InstallTarget,Opt.InstallPid,Opt.Restart,Opt.Elevated);   // the updater's second half
   if(Opt.UpdateCheck!=null)return Updater.CommandLineCheck(Opt.UpdateCheck);
   CleanOldLogs();
   Application.EnableVisualStyles();
   Application.SetCompatibleTextRenderingDefault(false);
   Application.ThreadException+=(s,e)=>Log("UI error: "+e.Exception);
   AppDomain.CurrentDomain.UnhandledException+=(s,e)=>{Log("Fatal error: "+e.ExceptionObject);DisplayRate.Restore();};
   Log("Dinbox for Windows "+BuildInfo.AppVersion+" on "+Environment.OSVersion+(Environment.Is64BitOperatingSystem?" 64-bit":" 32-bit")+", args: "+string.Join(" ",args));
   bool first=true;
   using(var mutex=Opt.SelfTest==null?new Mutex(true,@"Local\DinboxWindows",out first):null){
     if(!first){Native.ShowRunning();return 2;}
     string error=Embedded.PrepareWebView2();
     if(error!=null){
       Log("WebView2 SDK: "+error);
       if(Opt.SelfTest==null)MessageBox.Show("Dinbox couldn't prepare its files in "+DataDir+".\n\n"+error,"Dinbox",MessageBoxButtons.OK,MessageBoxIcon.Error);
       return 1;
     }
     return Start.Run();
   }
 }
}

class Options {
 internal string Portal,Player,SelfTestPage,SelfTest,InstallTarget,UpdateCheck;
 internal int InstallPid;
 internal bool Windowed,Fullscreen,Debug,Restart,Elevated,Updated;
 internal const string Usage="Dinbox.exe [--fullscreen] [--player auto|web|vlc] [--debug] [--portal <url>]";
 internal static Options Parse(string[] args){
   var o=new Options();
   for(int i=0;i<args.Length;i++){
     string a=args[i];
     Func<string> next=()=>{if(i+1>=args.Length)throw new ArgumentException(a+" needs a value.");return args[++i];};
     if(a=="--windowed")o.Windowed=true;
     else if(a=="--fullscreen")o.Fullscreen=true;
     else if(a=="--debug")o.Debug=true;
     else if(a=="--portal")o.Portal=next();
     else if(a=="--player"){o.Player=next().ToLowerInvariant();if(o.Player!="auto"&&o.Player!="web"&&o.Player!="vlc")throw new ArgumentException("--player is auto, web or vlc.");}
     else if(a=="--selftest"){o.SelfTestPage=next();o.SelfTest=next();o.Windowed=true;}
     else if(a=="--install-update"){
       o.InstallTarget=next();
       int pid;
       if(!int.TryParse(next(),out pid))throw new ArgumentException("--install-update needs a file and a process number.");
       o.InstallPid=pid;
     }
     else if(a=="--restart")o.Restart=true;
     else if(a=="--elevated")o.Elevated=true;
     else if(a=="--updated")o.Updated=true;
     else if(a=="--update-check")o.UpdateCheck=next();
     else throw new ArgumentException("Unknown option "+a+".");
   }
   return o;
 }
}

// Code that uses WebView2 lives outside Program, so that its DLLs load only after Embedded.PrepareWebView2().
static class Start {
 [MethodImpl(MethodImplOptions.NoInlining)]
 internal static int Run(){
   string version=null;
   try{version=Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(null);}
   catch(Exception e){Log("WebView2 runtime not found: "+e.Message);}
   if(string.IsNullOrEmpty(version)){
     if(Program.Opt.SelfTest!=null)return 3;
     var answer=MessageBox.Show("Dinbox needs Microsoft Edge WebView2 Runtime, which comes with Windows 10 and 11 but is missing here.\n\nOpen Microsoft's download page now? Install the \"Evergreen Bootstrapper\", then start Dinbox again.","Dinbox",MessageBoxButtons.YesNo,MessageBoxIcon.Information);
     if(answer==DialogResult.Yes)Native.Open("https://developer.microsoft.com/microsoft-edge/webview2/");
     return 1;
   }
   Log("WebView2 runtime "+version);
   var form=new MainForm();
   Application.Run(form);
   return form.ExitCode;
 }
 static void Log(string s){Program.Log(s);}
}

static class Native {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 internal const string WindowTitle="Dinbox";

 internal static void DpiAware(){
   try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch(Exception){}   // per monitor v2
   try{SetProcessDPIAware();}catch(Exception){}
 }

 // A second Dinbox.exe brings the open window to the front instead.
 internal static void ShowRunning(){
   try{
     IntPtr h=FindWindow(null,WindowTitle);
     if(h==IntPtr.Zero)return;
     if(IsIconic(h))ShowWindow(h,9);
     SetForegroundWindow(h);
   }catch(Exception){}
 }

 internal static void Open(string target){
   try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
   catch(Exception e){Program.Log("Couldn't open "+target+": "+e.Message);}
 }
}

// Files built into Dinbox.exe by build.ps1: the WebView2 SDK, the page scripts and VLC.
static class Embedded {
 static Assembly Me{get{return Assembly.GetExecutingAssembly();}}
 internal static bool Has(string name){return Me.GetManifestResourceInfo(name)!=null;}

 internal static string Text(string name){
   using(var s=Me.GetManifestResourceStream(name)){
     if(s==null)throw new FileNotFoundException("Dinbox.exe is missing its built-in "+name+".");
     using(var r=new StreamReader(s,Encoding.UTF8))return r.ReadToEnd();
   }
 }

 static string Hash(string name){
   using(var s=Me.GetManifestResourceStream(name))
   using(var sha=SHA256.Create())
     return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").Substring(0,12);
 }

 static readonly string[][] webView2Files={
   new[]{"wv2core","Microsoft.Web.WebView2.Core.dll"},
   new[]{"wv2winforms","Microsoft.Web.WebView2.WinForms.dll"},
   new[]{"wv2loader","WebView2Loader.dll"}};
 static string webView2Dir;

 // Unpacks the WebView2 SDK DLLs next to the user's Dinbox data and lets .NET and WebView2 find them there.
 internal static string PrepareWebView2(){
   try{
     webView2Dir=Path.Combine(DataDir,"webview2-"+BuildInfo.WebView2Version+"-"+Hash("wv2core"));
     if(!File.Exists(Path.Combine(webView2Dir,".ready"))){
       string temp=webView2Dir+".tmp";
       if(Directory.Exists(temp))Directory.Delete(temp,true);
       Directory.CreateDirectory(temp);
       foreach(var f in webView2Files)
         using(var s=Me.GetManifestResourceStream(f[0]))
         using(var o=File.Create(Path.Combine(temp,f[1])))
           s.CopyTo(o);
       if(Directory.Exists(webView2Dir))Directory.Delete(webView2Dir,true);
       Directory.Move(temp,webView2Dir);
       File.WriteAllText(Path.Combine(webView2Dir,".ready"),BuildInfo.WebView2Version);
       foreach(var old in Directory.GetDirectories(DataDir,"webview2-*"))
         if(!string.Equals(old,webView2Dir,StringComparison.OrdinalIgnoreCase)&&!old.EndsWith(".tmp"))
           try{Directory.Delete(old,true);}catch(Exception){}
     }
     AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
       string name=new AssemblyName(e.Name).Name;
       string path=Path.Combine(webView2Dir,name+".dll");
       return name.StartsWith("Microsoft.Web.WebView2.")&&File.Exists(path)?Assembly.LoadFrom(path):null;
     };
     SetLoader();
     try{   // the licences of what's built in (WebView2 SDK, hls.js, mpegts.js, VLC)
       string notices=Path.Combine(DataDir,"THIRD-PARTY-NOTICES.txt");
       string text=Text("notices");
       if(!File.Exists(notices)||File.ReadAllText(notices,Encoding.UTF8)!=text)File.WriteAllText(notices,text,Encoding.UTF8);
     }catch(Exception){}
     return null;
   }catch(Exception e){return e.Message;}
 }
 [MethodImpl(MethodImplOptions.NoInlining)]
 static void SetLoader(){Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(webView2Dir);}

 static string DataDir{get{return Program.DataDir;}}

 // ---- VLC
 static string Beside{get{return Path.Combine(Application.StartupPath,"VLC");}}
 static string Unpacked{get{return Path.Combine(DataDir,"vlc-"+BuildInfo.VlcVersion+"-"+(BuildInfo.VlcSha256.Length>=8?BuildInfo.VlcSha256.Substring(0,8):"0"));}}

 // A VLC folder next to Dinbox.exe wins, then the built-in VLC, then an installed VLC 3 (64-bit).
 internal static string VlcFolder(){
   if(File.Exists(Path.Combine(Beside,"libvlc.dll")))return Beside;
   if(Has("vlc")&&File.Exists(Path.Combine(Unpacked,".ready")))return Unpacked;
   return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"VideoLAN\VLC");
 }

 internal static bool VlcNeedsUnpack(){
   return !File.Exists(Path.Combine(Beside,"libvlc.dll"))&&Has("vlc")&&!File.Exists(Path.Combine(Unpacked,".ready"));
 }

 internal static void UnpackVlc(){
   string target=Unpacked,temp=target+".tmp";
   Directory.CreateDirectory(DataDir);
   if(Directory.Exists(temp))Directory.Delete(temp,true);
   using(var s=Me.GetManifestResourceStream("vlc"))
   using(var zip=new ZipArchive(s,ZipArchiveMode.Read))
     zip.ExtractToDirectory(temp);
   if(Directory.Exists(target))Directory.Delete(target,true);
   Directory.Move(temp,target);
   // VLC starts faster with a plugin cache, which has to be made where the plugins are.
   string cacheGen=Path.Combine(target,"vlc-cache-gen.exe");
   if(File.Exists(cacheGen))
     try{
       using(var p=Process.Start(new ProcessStartInfo(cacheGen,"\""+Path.Combine(target,"plugins")+"\""){CreateNoWindow=true,UseShellExecute=false}))
         if(!p.WaitForExit(120000))p.Kill();
     }catch(Exception e){Program.Log("vlc-cache-gen: "+e.Message);}
   File.WriteAllText(Path.Combine(target,".ready"),BuildInfo.VlcSha256);
   foreach(var old in Directory.GetDirectories(DataDir,"vlc-*"))
     if(!string.Equals(old,target,StringComparison.OrdinalIgnoreCase))
       try{Directory.Delete(old,true);}catch(Exception){}
 }
}
