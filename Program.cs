using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Dinbox for Windows: one Dinbox.exe. It starts Dinbox TV (Dinbox Reborn in the Android emulator) and falls back to
// Dinbox Live (the native Xtream Codes player with its built-in VLC) when Dinbox TV can't run.
//
//   Dinbox.exe                 Dinbox TV, or Dinbox Live if Dinbox TV can't run here
//   Dinbox.exe --tv            Dinbox TV even after an earlier fallback
//   Dinbox.exe --live          Dinbox Live
//   Dinbox.exe --xtream        Dinbox Live, straight to the Xtream Codes sign-in
//   Dinbox.exe --maximize-only resize an open Dinbox TV window
//   Dinbox.exe --test-tv       headless Dinbox TV start (emulator already set up), exit code 0 = OK
//   Dinbox.exe --test / --test-provider / --test-xtream <url>   Dinbox Live tests (test.py)

static class Program {
 internal static readonly string DataDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DinboxWindows");
 static readonly string settingsFile=Path.Combine(DataDir,"settings.txt");

 internal static string Setting(string key){
   try{
     if(File.Exists(settingsFile))
       foreach(var line in File.ReadAllLines(settingsFile))
         if(line.StartsWith(key+"="))return line.Substring(key.Length+1);
   }catch(Exception){}
   return null;
 }

 internal static void Save(string key,string value){
   try{
     Directory.CreateDirectory(DataDir);
     var lines=File.Exists(settingsFile)?File.ReadAllLines(settingsFile).Where(l=>!l.StartsWith(key+"=")).ToList():new List<string>();
     if(value!=null)lines.Add(key+"="+value);
     File.WriteAllLines(settingsFile,lines);
   }catch(Exception){}
 }

 [STAThread] static int Main(string[] args){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   string first=args.Length>0?args[0]:"";
   if(first=="--maximize-only"){
     int port;
     if(!int.TryParse(Setting("tvport"),out port))port=Tv.DefaultPort;
     Tv.SetProcessDPIAware();
     return Tv.Maximize(port)?0:1;
   }
   if(first=="--test-tv")return Tv.HeadlessTest();
   Application.EnableVisualStyles();
   if(first=="--live")return Live(new string[0],null);
   if(first=="--xtream"||first.StartsWith("--test"))return Live(args,null);
   if(first=="--tv")Save("mode",null);
   else if(Setting("mode")=="live"){
     // Remembered for this version only (or for good, "*", when the user declined Dinbox TV):
     // a new version tries Dinbox TV again.
     string version=Setting("modeversion");
     if(version=="*"||version==BuildInfo.AppVersion)return Live(new string[0],null);
     Save("mode",null);
   }
   return TvFirst();
 }

 static int TvFirst(){
   string note;
   bool acquired;
   using(var mutex=new Mutex(true,@"Local\DinboxWindowsLauncher",out acquired)){
     if(!acquired)return 2;
     var splash=new Splash();
     Application.Run(splash);
     if(splash.Outcome==Outcome.TvStarted)return 0;
     if(splash.Outcome==Outcome.Quit){splash.Finish();return 0;}
     note=splash.Note;
   }
   return Live(new string[0],note);
 }

 static int Live(string[] args,string note){
   bool test=args.Any(a=>a.StartsWith("--test"));
   if(Embedded.VlcNeedsUnpack()){
     var error=Busy("Preparing Dinbox Live…",Embedded.UnpackVlc);
     if(error!=null){
       Tv.Log("VLC unpack failed: "+error);
       if(!test)MessageBox.Show("The built-in VLC player couldn't be unpacked to "+DataDir+".\n\n"+error.Message,"Dinbox Live",MessageBoxButtons.OK,MessageBoxIcon.Error);
     }
   }
   return Player.Run(args,note);
 }

 static Exception Busy(string text,Action work){
   Exception error=null;
   using(var form=new Form{Text="Dinbox",ClientSize=new Size(380,96),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,ControlBox=false,BackColor=Splash.Navy,ForeColor=Color.White}){
     form.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
     form.Controls.Add(new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",11)});
     form.Controls.Add(new ProgressBar{Dock=DockStyle.Bottom,Height=6,Style=ProgressBarStyle.Marquee});
     form.Shown+=async delegate{
       try{await Task.Run(work);}catch(Exception e){error=e;}
       form.Close();
     };
     Application.Run(form);
   }
   return error;
 }
}

enum Outcome {None,TvStarted,Live,Quit}

// The start window: shows Dinbox TV's progress and always offers Dinbox Live.
class Splash : Form,ITvHost {
 internal static readonly Color Navy=Color.FromArgb(19,29,45);
 readonly Label status=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",11),Padding=new Padding(16),Text="Starting Dinbox TV…"};
 readonly ProgressBar bar=new ProgressBar{Dock=DockStyle.Bottom,Height=6,Style=ProgressBarStyle.Marquee,Maximum=1000};
 readonly Button live=new Button{Text="Use Dinbox Live instead",Dock=DockStyle.Bottom,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(37,54,78),ForeColor=Color.White,UseVisualStyleBackColor=false};
 readonly CancellationTokenSource cancel=new CancellationTokenSource();
 readonly Tv tv;
 Task launch;
 internal Outcome Outcome;
 internal string Note;

 internal Splash(){
   Text="Dinbox for Windows "+BuildInfo.AppVersion;
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   ClientSize=new Size(520,190);
   StartPosition=FormStartPosition.CenterScreen;
   FormBorderStyle=FormBorderStyle.FixedDialog;
   MaximizeBox=false;
   BackColor=Navy;
   ForeColor=Color.White;
   live.FlatAppearance.BorderSize=0;
   Controls.Add(status);
   Controls.Add(bar);
   Controls.Add(live);
   tv=new Tv(this,cancel.Token);
   live.Click+=delegate{
     if(Outcome!=Outcome.None)return;
     Outcome=Outcome.Live;
     live.Enabled=false;
     status.Text="Switching to Dinbox Live…";
     cancel.Cancel();
   };
   FormClosing+=delegate{if(Outcome==Outcome.None){Outcome=Outcome.Quit;cancel.Cancel();}};
   Shown+=async delegate{await Start();};
 }

 async Task Start(){
   string message=null;
   bool stop=true;
   launch=Task.Run((Action)tv.Launch);
   try{
     await launch;
     if(Outcome==Outcome.None){Outcome=Outcome.TvStarted;stop=false;}
   }catch(OperationCanceledException){
   }catch(TvUnavailable e){
     Tv.Log("Dinbox TV unavailable: "+e.Message);
     if(e.Permanent){
       Program.Save("mode","live");
       Program.Save("modeversion",e is TvDeclined?"*":BuildInfo.AppVersion);
     }
     if(!(e is TvDeclined))message=e.Message;
     Note=e is TvDeclined?"Dinbox TV isn't set up. More options → Try Dinbox TV sets it up.":"Dinbox TV couldn't start, so Dinbox Live opened.";
   }catch(Exception e){
     Tv.Log(e.ToString());
     message="Dinbox TV couldn't start: "+e.Message;
     Note="Dinbox TV couldn't start, so Dinbox Live opened.";
   }
   if(Outcome==Outcome.Quit||IsDisposed)return;
   if(stop){
     status.Text="Opening Dinbox Live…";
     bar.Style=ProgressBarStyle.Marquee;
     live.Enabled=false;
     await Task.Run((Action)tv.StopEmulator);
     if(Outcome==Outcome.None)Outcome=Outcome.Live;
     if(message!=null&&!IsDisposed){
       string later=Program.Setting("mode")=="live"?"\n\nTo try Dinbox TV again later: More options → Try Dinbox TV (Android).":"";
       MessageBox.Show(this,message+"\n\nDinbox Live opens instead."+later+"\n\nDetails: "+Tv.LogFile,"Dinbox TV",MessageBoxButtons.OK,MessageBoxIcon.Information);
     }
   }
   if(!IsDisposed)Close();
 }

 // The window was closed mid-start: let the start notice, then stop the emulator it launched.
 internal void Finish(){
   try{if(launch!=null)launch.Wait(TimeSpan.FromSeconds(20));}catch(Exception){}
   tv.StopEmulator();
 }

 void Ui(Action action){
   try{if(!IsDisposed&&IsHandleCreated)BeginInvoke(action);}
   catch(InvalidOperationException){}
 }
 public void Status(string text){Ui(()=>status.Text=text);}
 public void Progress(long done,long total){
   Ui(()=>{
     if(total<=0||done<0){bar.Style=ProgressBarStyle.Marquee;return;}
     bar.Style=ProgressBarStyle.Continuous;
     bar.Value=(int)Math.Max(0,Math.Min(1000,done*1000/total));
   });
 }
 public bool Ask(string title,string text,string details,string yes,string no){
   try{
     if(IsDisposed||!IsHandleCreated)return false;
     return (bool)Invoke(new Func<bool>(()=>Question.Show(this,title,text,details,yes,no)));
   }
   catch(InvalidOperationException){return false;}
 }
}

static class Question {
 internal static bool Show(IWin32Window owner,string title,string text,string details,string yes,string no){
   using(var d=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Splash.Navy,ForeColor=Color.White,Font=new Font("Segoe UI",10),ClientSize=new Size(660,details==null?280:600)}){
     var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=58,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(10)};
     var ok=new Button{Text=yes,AutoSize=true,MinimumSize=new Size(150,36),DialogResult=DialogResult.Yes,FlatStyle=FlatStyle.Flat,BackColor=Color.Coral,ForeColor=Color.FromArgb(7,14,26),UseVisualStyleBackColor=false};
     var cancel=new Button{Text=no,AutoSize=true,MinimumSize=new Size(150,36),DialogResult=DialogResult.No,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(37,54,78),ForeColor=Color.White,UseVisualStyleBackColor=false};
     ok.FlatAppearance.BorderSize=0;
     cancel.FlatAppearance.BorderSize=0;
     buttons.Controls.Add(ok);
     buttons.Controls.Add(cancel);
     var label=new Label{Text=text,Dock=details==null?DockStyle.Fill:DockStyle.Top,Height=230,Padding=new Padding(16,14,16,8)};
     if(details!=null)
       d.Controls.Add(new TextBox{Text=details,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=Color.FromArgb(7,14,26),ForeColor=Color.Gainsboro,BorderStyle=BorderStyle.None,Font=new Font("Consolas",9)});
     d.Controls.Add(label);
     d.Controls.Add(buttons);
     d.CancelButton=cancel;
     return d.ShowDialog(owner)==DialogResult.Yes;
   }
 }
}

// Files built into Dinbox.exe by build.ps1: the Android device template, the Dinbox Reborn APK and VLC.
static class Embedded {
 static Assembly Me{get{return Assembly.GetExecutingAssembly();}}
 internal static bool Has(string name){return Me.GetManifestResourceInfo(name)!=null;}

 internal static void Extract(string name,string path){
   using(var s=Me.GetManifestResourceStream(name)){
     if(s==null)throw new FileNotFoundException("Dinbox.exe is missing its built-in "+name+".");
     using(var f=File.Create(path))s.CopyTo(f);
   }
 }

 internal static string Sha256(string path){
   using(var sha=SHA256.Create())
   using(var f=File.OpenRead(path))
     return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
 }

 static string Beside{get{return Path.Combine(Application.StartupPath,"VLC");}}
 static string Unpacked{get{return Path.Combine(Program.DataDir,"vlc-"+BuildInfo.VlcVersion+"-"+(BuildInfo.VlcSha256.Length>=8?BuildInfo.VlcSha256.Substring(0,8):"0"));}}

 // A VLC folder next to Dinbox.exe wins, then the built-in VLC, then an installed VLC 3.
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
   Directory.CreateDirectory(Program.DataDir);
   if(Directory.Exists(temp))Directory.Delete(temp,true);
   using(var s=Me.GetManifestResourceStream("vlc"))
   using(var zip=new ZipArchive(s,ZipArchiveMode.Read))
     zip.ExtractToDirectory(temp);
   if(Directory.Exists(target))Directory.Delete(target,true);
   Directory.Move(temp,target);
   File.WriteAllText(Path.Combine(target,".ready"),BuildInfo.VlcSha256);
   foreach(var old in Directory.GetDirectories(Program.DataDir,"vlc-*"))
     if(!string.Equals(old,target,StringComparison.OrdinalIgnoreCase))
       try{Directory.Delete(old,true);}catch(Exception){}
 }
}
