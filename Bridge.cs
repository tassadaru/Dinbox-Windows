using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

// The Android app's side of the portal: answers what web/shim.js forwards (DeviceInfo, settings, exit, ...)
// and runs VLC for the streams the page asks it to play.
class Bridge {
 readonly MainForm form;
 readonly CoreWebView2Environment env;
 readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
 readonly string portalSettingsFile=Path.Combine(Program.DataDir,"portal-settings.json");
 Dictionary<string,string> portalSettings;
 Vlc vlc;
 Task vlcUnpack;
 internal string Player;
 internal int Volume;
 internal bool PageReady;   // shim.js runs in the current page (never on a site's check page)
 internal bool Playing;     // a stream plays (between "playing" and "idle")

 internal Bridge(MainForm form,CoreWebView2Environment env){
   this.form=form;
   this.env=env;
   Player=Program.Opt.Player??Program.Setting("player")??"auto";
   if(Player!="auto"&&Player!="web"&&Player!="vlc")Player="auto";
   if(Program.Opt.Player!=null)Program.Save("player",Player);
   int v;
   Volume=int.TryParse(Program.Setting("volume"),out v)?Math.Max(0,Math.Min(100,v)):100;
   try{portalSettings=File.Exists(portalSettingsFile)?json.Deserialize<Dictionary<string,string>>(File.ReadAllText(portalSettingsFile,Encoding.UTF8)):null;}
   catch(Exception e){Program.Log("portal-settings.json unreadable: "+e.Message);}
   if(portalSettings==null)portalSettings=new Dictionary<string,string>();
 }

 static void Log(string s){Program.Log(s);}
 static string S(Dictionary<string,object> m,string key){
   object v;
   return m.TryGetValue(key,out v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture):null;
 }
 static long N(Dictionary<string,object> m,string key){
   double d;
   return double.TryParse(S(m,key),NumberStyles.Float,CultureInfo.InvariantCulture,out d)?(long)d:0;
 }
 static string[] Args(Dictionary<string,object> m){
   object v;
   if(!m.TryGetValue("a",out v)||!(v is IEnumerable)||v is string)return new string[0];
   return ((IEnumerable)v).Cast<object>().Select(x=>x==null?null:Convert.ToString(x,CultureInfo.InvariantCulture)).ToArray();
 }
 static string Arg(string[] a,int i){return i<a.Length?a[i]:null;}

 internal void Post(Dictionary<string,object> message){
   try{if(form.Core!=null)form.Core.PostWebMessageAsJson(json.Serialize(message));}
   catch(Exception e){Log("post to page failed: "+e.Message);}
 }
 void Reply(string id,string value){Post(new Dictionary<string,object>{{"t","cb"},{"id",id},{"v",value??""}});}

 internal void SendPrefs(){
   Post(new Dictionary<string,object>{{"t","prefs"},{"player",Player},{"volume",Volume},{"fullscreen",form.IsFullscreen},{"debug",Program.Opt.Debug},{"relay",form.Relay!=null?form.Relay.Base:null},{"hover",Program.Setting("mousehover")=="1"},{"smooth",Program.Setting("smoothmotion")!="0"},{"version",BuildInfo.AppVersion},{"update",form.UpdateVersion}});
 }

 internal void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs e){
   if(!form.Trusted(e.Source)){Log("ignored a message from "+e.Source);return;}
   Dictionary<string,object> m;
   try{m=json.Deserialize<Dictionary<string,object>>(e.WebMessageAsJson);}
   catch(Exception){return;}
   if(m==null)return;
   try{Handle(m);}
   catch(Exception x){Log("bridge error on "+e.WebMessageAsJson+": "+x);}
 }

 void Handle(Dictionary<string,object> m){
   switch(S(m,"t")){
     case "hello":
       PageReady=true;
       Log("page ready: "+S(m,"url")+(S(m,"hls")=="True"?"":" (hls.js missing)")+(S(m,"mpegts")=="True"?"":" (mpegts.js missing)"));
       SendPrefs();
       break;
     case "log": Log("page: "+S(m,"m")); break;
     case "call": Call(S(m,"n"),Args(m)); break;
     case "vlc": VlcCommand(m); break;
     case "player": SetPlayer(S(m,"v")); break;
     case "volume":
       Volume=(int)Math.Max(0,Math.Min(100,N(m,"v")));
       Program.Save("volume",Volume.ToString(CultureInfo.InvariantCulture));
       if(vlc!=null)vlc.SetVolume(Volume);
       break;
     case "host": form.HostCommand(S(m,"a")); break;
     case "viewport":{
       double iw;
       double.TryParse(S(m,"iw"),NumberStyles.Float,CultureInfo.InvariantCulture,out iw);
       form.PageViewport((int)N(m,"w"),(int)N(m,"h"),iw);
       break;
     }
     case "playing": Playing=true; Log("playing with "+S(m,"engine")+": "+Program.SafeUrl(S(m,"url"))); break;
     case "failed": Log("couldn't play "+Program.SafeUrl(S(m,"url"))+": "+S(m,"reason")); break;
     case "selftest": form.SelfTestMessage(m); break;
     case "clearance": form.RenewClearance(S(m,"url")); break;
     case "memory": if(form.Memory!=null)form.Memory.PlayerState(m); break;
     case "fps":{
       double fps;
       if(double.TryParse(S(m,"fps"),NumberStyles.Float,CultureInfo.InvariantCulture,out fps)){Log("film frame rate "+fps.ToString("0.###",CultureInfo.InvariantCulture)+" fps ("+S(m,"engine")+")");form.FilmRate(fps);}
       break;
     }
     case "idle": Playing=false; Log("playback stopped at "+S(m,"pos")+" s"); form.PlaybackIdle(); break;
   }
 }

 internal void SetPlayer(string p){
   if(p!="auto"&&p!="web"&&p!="vlc")return;
   Player=p;
   Program.Save("player",p);
   Log("player: "+p);
   SendPrefs();
 }

 // CallSub commands that need Windows (the rest are handled in the page by shim.js).
 void Call(string name,string[] a){
   Log("CallSub _"+name+"("+string.Join(", ",a.Select((x,i)=>x==null?"null":name=="settingsset"&&i==1?"("+x.Length+" characters)":"\""+Program.SafeUrl(x)+"\""))+")");
   switch(name){
     case "deviceinfo": Reply(Arg(a,0),DeviceInfo(Arg(a,1),Arg(a,2))); break;
     case "settingsget":{
       string value;
       Reply(Arg(a,0),Arg(a,1)!=null&&portalSettings.TryGetValue(Arg(a,1),out value)?FitByDefault(Arg(a,1),value):"");
       break;
     }
     case "settingsset":
       if(Arg(a,0)==null)break;
       portalSettings[Arg(a,0)]=FitByDefault(Arg(a,0),Arg(a,1)??"");
       try{File.WriteAllText(portalSettingsFile,json.Serialize(portalSettings),new UTF8Encoding(false));}
       catch(Exception e){Log("couldn't save portal-settings.json: "+e.Message);}
       break;
     case "exitapp": form.BeginInvoke(new Action(form.Close)); break;
     case "rebootportal": form.BeginInvoke(new Action(form.ReloadPortal)); break;
     case "openwebbrowser":{
       string url=Arg(a,0)??"";
       if(!url.StartsWith("http://")&&!url.StartsWith("https://"))url="http://"+url;
       Uri u;
       if(Uri.TryCreate(url,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https"))Native.Open(u.AbsoluteUri);
       break;
     }
     case "showsystemsettings": form.BeginInvoke(new Action(form.ShowMenu)); break;
     case "setdeviceuid": Program.Save("device.uid",Arg(a,0)); break;
     case "openappbyid": Log("the portal asked for the Android app "+Arg(a,0)+", which doesn't exist on Windows"); break;
   }
 }

 // The portal's picture shape is Fit unless one was picked in its menu: an empty aspectRatioMode in its saved
 // settings ("settings", URL-encoded JSON) would make it apply the Android player's default, Fill (stretched).
 static string FitByDefault(string key,string value){
   if(key!="settings"||value==null)return value;
   return value.Replace("%22aspectRatioMode%22%3A%22%22","%22aspectRatioMode%22%3A%22Fit%22")
               .Replace("\"aspectRatioMode\":\"\"","\"aspectRatioMode\":\"Fit\"");
 }

 // ---- DeviceInfo: the same JSON as the Android app, with this PC's own, stable identity.
 static string Random(int bytes){
   var b=new byte[bytes];
   using(var r=RandomNumberGenerator.Create())r.GetBytes(b);
   return BitConverter.ToString(b).Replace("-","");
 }
 internal static string DeviceId{get{return Program.Kept("device.id",()=>Random(8).ToLowerInvariant());}}
 static string Serial{get{return Program.Kept("device.serial",()=>Random(8));}}
 static string Mac{get{return Program.Kept("device.mac",()=>{   // a locally administered address, never a real one
   var b=Random(6).ToCharArray();
   b[1]="26AE"[Convert.ToInt32(b[1].ToString(),16)%4];
   return string.Join(":",Enumerable.Range(0,6).Select(i=>new string(b,i*2,2)));
 });}}
 static string Get(string key,string fallback){string v=Program.Setting(key);return string.IsNullOrEmpty(v)?fallback:v;}

 static string Js(string s){
   var sb=new StringBuilder();
   foreach(char c in s??""){
     if(c=='"'||c=='\\'||c=='\'')sb.Append('\\').Append(c);
     else if(c<' ')sb.Append("\\u").Append(((int)c).ToString("x4"));
     else sb.Append(c);
   }
   return sb.ToString();
 }

 string DeviceInfo(string width,string height){
   string lang=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
   if(lang.Contains("en"))lang="en";
   var v=Environment.OSVersion.Version;
   string common="{\"brand\":\""+Js(Get("device.brand","Dinbox"))+"\",\"Product\":\""+Js(Get("device.product","DinboxWindows"))+
     "\",\"Release\":\"11\",\"Codename\":\"REL\",\"SDK\":\"30\",\"IsLauncher\":\"false\",\"AppVersionCode\":\""+Js(Get("device.appversion","206"))+"\",\"Meta\":{}}";
   string device="{\"DevName\":\""+Js(Get("device.name","DinboxWindows"))+"\",\"Board\":\"windows\",\"Hardware\":\""+(Environment.Is64BitOperatingSystem?"x86_64":"x86")+
     "\",\"Display\":\""+Js("Windows "+v.Major+"."+v.Minor+"."+v.Build)+"\",\"Serial\":\""+Js(Serial)+"\",\"DeviceId\":\""+Js(DeviceId)+"\",\"Language\":\""+Js(lang)+"\"}";
   string screen="{\"Height\":\""+Js(height??"1080")+"\",\"Width\":\""+Js(width??"1920")+"\"}";
   string info="{\"Brand\":\""+Js(Get("device.brand","Dinbox"))+"\",\"Manufacturer\":\""+Js(Get("device.manufacturer","Dinbox"))+"\",\"Model\":\""+Js(Get("device.model","Windows PC"))+
     "\",\"MacAddress\":\""+Js(Mac)+"\"}";
   return "{\"Common\":"+common+",\"Device\":"+device+",\"Screen\":"+screen+",\"DevInfo\":"+info+"}";
 }

 // ---- VLC
 internal void PrepareVlcSoon(){
   if(vlcUnpack==null&&Embedded.VlcNeedsUnpack())
     vlcUnpack=Task.Run(()=>{
       var t=DateTime.Now;
       Embedded.UnpackVlc();
       Log("VLC unpacked in "+(int)(DateTime.Now-t).TotalSeconds+" s");
     });
 }

 void VlcEvent(string e,int gen,Dictionary<string,object> more){
   var m=new Dictionary<string,object>{{"t","vlc"},{"e",e},{"gen",gen}};
   if(more!=null)foreach(var kv in more)m[kv.Key]=kv.Value;
   Post(m);
 }

 async void VlcCommand(Dictionary<string,object> m){
   string a=S(m,"a");
   if(a=="load"){
     int gen=(int)N(m,"gen");
     string url=S(m,"url");
     PrepareVlcSoon();
     if(vlcUnpack!=null&&!vlcUnpack.IsCompleted){
       Log("waiting for VLC to unpack");
       try{await vlcUnpack;}catch(Exception){}
     }
     if(vlcUnpack!=null&&vlcUnpack.IsFaulted){
       VlcEvent("error",gen,new Dictionary<string,object>{{"msg","The built-in VLC couldn't be unpacked: "+vlcUnpack.Exception.GetBaseException().Message}});
       vlcUnpack=null;
       return;
     }
     if(vlc==null){
       try{vlc=new Vlc(form,env,Embedded.VlcFolder(),VlcEvent);}
       catch(Exception e){
         Log("VLC couldn't start: "+e);
         VlcEvent("error",gen,new Dictionary<string,object>{{"msg","VLC couldn't start: "+e.Message}});
         return;
       }
     }
     vlc.Load(url,gen,Volume,form.UserAgent);
     return;
   }
   if(vlc==null)return;
   switch(a){
     case "stop": vlc.Stop(); break;
     case "play": vlc.Pause(false); break;
     case "pause": vlc.Pause(true); break;
     case "seek": vlc.Seek(N(m,"ms")); break;
     case "audio": vlc.SetAudio((int)N(m,"id")); break;
     case "subs": vlc.SetSubs((int)N(m,"id")); break;
     case "tracks": vlc.ReportTracks(); break;
   }
 }

 internal void StopVideo(){if(vlc!=null)vlc.Stop();}
 internal void Shutdown(){if(vlc!=null){vlc.Dispose();vlc=null;}}
}
