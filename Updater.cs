// Dinbox for Windows: updates itself from the project's GitHub releases.
//
// Every release of tassadaru/Dinbox-Windows carries Dinbox.exe and dinbox-update.json (version, file name,
// SHA-256 and size, written by build.ps1). Dinbox looks 20 seconds after it starts, then every 6 hours. A newer
// version is downloaded in the background into the DinboxWindows folder and checked (size, SHA-256, product
// name). If nothing is playing, Dinbox asks whether to restart into it now; otherwise, or if you say no, it
// installs when you close Dinbox.
// Installing: the new Dinbox.exe, started with --install-update, waits for the old one to close, copies itself
// over it (asking Windows for permission only if that folder needs it) and, when asked to, starts it.
// F12 > "Check for updates" looks right away; F12 > "Update automatically" turns the automatic checks off or on.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Updater{
 internal const string DefaultFeed="https://api.github.com/repos/tassadaru/Dinbox-Windows/releases?per_page=20";
 internal const string InfoFile="dinbox-update.json";
 static string Folder{get{return Path.Combine(Program.DataDir,"update");}}
 internal static string Feed{get{return Program.Setting("updatefeed")??DefaultFeed;}}
 internal static bool Automatic{get{return Program.Setting("autoupdate")!="0";}}

 internal sealed class Found{
   internal string Version,Tag,Page,Path;
 }

 // Is this version newer than that one? 0.3.0 > 0.2.13-beta; 0.3.0 > 0.3.0-beta; two suffixes of the same
 // numbers (0.3.0-b, 0.3.0-beta) count as the same version.
 internal static bool Newer(string candidate,string current){
   int[] a=Numbers(candidate),b=Numbers(current);
   if(a==null||b==null)return false;
   for(int i=0;i<3;i++)if(a[i]!=b[i])return a[i]>b[i];
   return !candidate.Contains("-")&&current.Contains("-");
 }
 static int[] Numbers(string v){
   var m=Regex.Match((v??"").Trim(),@"^[vV]?(\d+)(?:\.(\d+))?(?:\.(\d+))?");
   if(!m.Success)return null;
   return new[]{int.Parse(m.Groups[1].Value),m.Groups[2].Success?int.Parse(m.Groups[2].Value):0,m.Groups[3].Success?int.Parse(m.Groups[3].Value):0};
 }
 internal static string SelfCheck(){
   var cases=new[]{
     new object[]{"0.3.0-b","0.2.13-beta",true},new object[]{"0.2.13-beta","0.2.12-beta",true},new object[]{"0.2.12-beta","0.2.12-beta",false},
     new object[]{"0.2.0-b","0.2.12-beta",false},new object[]{"1.0.0","1.0.0-beta",true},new object[]{"1.0.0-beta","1.0.0",false},
     new object[]{"0.3.0-beta","0.3.0-b",false},new object[]{"v1.2","1.1.9",true},new object[]{"nonsense","0.1.0",false}};
   foreach(var c in cases)
     if(Newer((string)c[0],(string)c[1])!=(bool)c[2])return "failed: "+c[0]+" newer than "+c[1]+" should be "+c[2];
   return "passed";
 }

 static HttpWebRequest Request(string url,int timeoutMs){
   var req=(HttpWebRequest)WebRequest.Create(url);
   req.UserAgent="Dinbox-Windows/"+BuildInfo.AppVersion;
   req.Accept="application/vnd.github+json, application/json, */*";
   req.Timeout=timeoutMs;
   req.ReadWriteTimeout=timeoutMs;
   req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   return req;
 }
 static string GetText(string url){
   using(var resp=Request(url,20000).GetResponse())
   using(var r=new StreamReader(resp.GetResponseStream(),Encoding.UTF8))return r.ReadToEnd();
 }
 static string S(Dictionary<string,object> d,string k){
   object v;
   return d!=null&&d.TryGetValue(k,out v)&&v!=null?Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture):null;
 }

 // The newest release newer than this build, downloaded and checked; null when this build is the newest.
 // Told when a newer version is found, before its download (which can take a minute or two).
 internal static Action<string,long> Downloading;

 internal static Found Check(string feed){
   var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
   var releases=json.Deserialize<List<Dictionary<string,object>>>(GetText(feed));
   Found best=null;
   Dictionary<string,object> bestInfo=null;
   string bestUrl=null;
   foreach(var rel in releases){
     object draft;
     if(rel.TryGetValue("draft",out draft)&&draft is bool&&(bool)draft)continue;
     object list;
     if(!rel.TryGetValue("assets",out list)||!(list is IEnumerable))continue;
     var urls=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
     foreach(var item in (IEnumerable)list){
       var a=item as Dictionary<string,object>;
       string name=S(a,"name"),url=S(a,"browser_download_url");
       if(name!=null&&url!=null)urls[name]=url;
     }
     if(!urls.ContainsKey(InfoFile))continue;   // releases made before the updater
     Dictionary<string,object> info;
     try{info=json.Deserialize<Dictionary<string,object>>(GetText(urls[InfoFile]));}
     catch(Exception e){Program.Log("update: "+S(rel,"tag_name")+": "+e.Message);continue;}
     string version=S(info,"version"),file=S(info,"file");
     if(version==null||file==null||!urls.ContainsKey(file)||!Newer(version,BuildInfo.AppVersion))continue;
     if(best!=null&&!Newer(version,best.Version))continue;
     best=new Found{Version=version,Tag=S(rel,"tag_name"),Page=S(rel,"html_url")};
     bestInfo=info;
     bestUrl=urls[file];
   }
   if(best==null)return null;
   long size=0;
   long.TryParse(S(bestInfo,"size")??"0",out size);
   var tell=Downloading;
   if(tell!=null)try{tell(best.Version,size);}catch(Exception){}
   best.Path=Download(bestUrl,best.Version,S(bestInfo,"sha256"),size);
   return best;
 }

 static string Hash(string path){
   using(var sha=SHA256.Create())
   using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
 }
 static string Download(string url,string version,string sha256,long size){
   sha256=(sha256??"").Trim().ToLowerInvariant();
   if(!Regex.IsMatch(sha256,"^[0-9a-f]{64}$"))throw new InvalidDataException("the release gives no SHA-256 for Dinbox.exe");
   Directory.CreateDirectory(Folder);
   string target=Path.Combine(Folder,"Dinbox-"+Regex.Replace(version,@"[^0-9A-Za-z.\-]","_")+".exe");
   if(File.Exists(target)&&Hash(target)==sha256)return target;   // downloaded before
   string part=target+".part";
   // A download cut short (Dinbox closed, the network dropped) carries on where it stopped next time.
   long have=File.Exists(part)?new FileInfo(part).Length:0;
   if(size>0&&have>=size){File.Delete(part);have=0;}
   var req=Request(url,60000);
   if(have>0)req.AddRange(have);
   using(var resp=(HttpWebResponse)req.GetResponse())
   using(var s=resp.GetResponseStream()){
     bool resumed=have>0&&resp.StatusCode==HttpStatusCode.PartialContent;
     if(have>0)Program.Log("update: "+(resumed?"carrying on from "+have/1048576+" MB":"starting the download again"));
     using(var f=new FileStream(part,resumed?FileMode.Append:FileMode.Create,FileAccess.Write))s.CopyTo(f);
   }
   long got=new FileInfo(part).Length;
   string why=size>0&&got!=size?"the download has "+got+" bytes, the release says "+size
             :Hash(part)!=sha256?"the download's SHA-256 doesn't match the release's"
             :FileVersionInfo.GetVersionInfo(part).ProductName!="Dinbox for Windows"?"the download isn't Dinbox for Windows":null;
   if(why!=null){File.Delete(part);throw new InvalidDataException(why);}
   if(File.Exists(target))File.Delete(target);
   File.Move(part,target);
   return target;
 }

 // Downloads left from earlier updates (the new version is installed by then).
 internal static void CleanUp(string keep){
   try{
     if(!Directory.Exists(Folder))return;
     foreach(var f in Directory.GetFiles(Folder))
       if(!string.Equals(f,keep,StringComparison.OrdinalIgnoreCase)&&!string.Equals(f,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
         try{File.Delete(f);}catch(Exception){}
   }catch(Exception){}
 }

 // Starts the downloaded version, which replaces this Dinbox.exe as soon as this one has closed.
 internal static bool Launch(string newExe,bool restart){
   try{
     string args="--install-update \""+Application.ExecutablePath+"\" "+Process.GetCurrentProcess().Id+(restart?" --restart":"");
     Process.Start(new ProcessStartInfo(newExe,args){UseShellExecute=false,WorkingDirectory=Folder});
     Program.Log("update: "+Path.GetFileName(newExe)+" replaces Dinbox.exe once this one has closed"+(restart?", then starts it":""));
     return true;
   }catch(Exception e){
     Program.Log("update: couldn't start "+newExe+": "+e.Message);
     return false;
   }
 }

 // Dinbox.exe --install-update <Dinbox.exe to replace> <its process id> [--restart] [--elevated]
 // (run as the new version, from the DinboxWindows\update folder)
 internal static int Install(string target,int pid,bool restart,bool elevated){
   string me=Application.ExecutablePath;
   Program.Log("update: installing "+BuildInfo.AppVersion+" over "+target+(elevated?" (with permission)":""));
   try{using(var p=Process.GetProcessById(pid))p.WaitForExit(90000);}catch(ArgumentException){}   // closed already
   Exception error=null;
   for(int i=0;i<40;i++){
     try{File.Copy(me,target,true);error=null;break;}
     catch(UnauthorizedAccessException e){error=e;break;}   // the folder needs permission
     catch(IOException e){error=e;Thread.Sleep(500);}       // still closing
   }
   if(error is UnauthorizedAccessException&&!elevated){
     try{
       // Windows asks for permission; the new version then starts without it, as before.
       using(var p=Process.Start(new ProcessStartInfo(me,"--install-update \""+target+"\" "+pid+" --elevated"){UseShellExecute=true,Verb="runas"})){
         p.WaitForExit();
         error=p.ExitCode==0?null:new IOException("the copy with permission failed (exit code "+p.ExitCode+")");
       }
     }catch(Exception e){error=e;}   // permission refused
   }
   if(error!=null){
     Program.Log("update: couldn't replace "+target+": "+error.Message);
     if(!elevated)MessageBox.Show("Dinbox couldn't update itself in\n"+Path.GetDirectoryName(target)+"\n\n"+error.Message+"\n\nThe new version is here; you can copy it over Dinbox.exe yourself:\n"+me,"Dinbox update",MessageBoxButtons.OK,MessageBoxIcon.Warning);
     return 1;
   }
   Program.Log("update: Dinbox "+BuildInfo.AppVersion+" installed");
   if(restart&&!elevated){
     try{Process.Start(new ProcessStartInfo(target,"--updated"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(target)});}
     catch(Exception e){Program.Log("update: couldn't start the new version: "+e.Message);}
   }
   return 0;
 }

 // Dinbox.exe --update-check <feed>: the self-test's check, without a window (exit 0: a newer version is ready,
 // 10: this is the newest, 1: error).
 internal static int CommandLineCheck(string feed){
   Program.Log("version comparison test: "+SelfCheck());
   try{
     var f=Check(feed);
     Program.Log(f==null?"update check: "+BuildInfo.AppVersion+" is the newest":"update: Dinbox "+f.Version+" downloaded and checked: "+f.Path);
     return f==null?10:0;
   }catch(Exception e){
     Program.Log("update check failed: "+e.Message);
     return 1;
   }
 }
}
