using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// The Dinbox window: the portal in WebView2, in a window (F11: full screen like a TV box), with a small menu (F12).
class MainForm : Form {
 internal int ExitCode;
 internal CoreWebView2 Core;
 internal Bridge Bridge;
 internal string UserAgent;   // the browser's own, also for the stream servers (VLC and the relay)
 internal Relay Relay;
 internal MemoryLog Memory;
 internal Clearance Clearance;
 readonly WebView2 web=new WebView2();
 readonly Label status=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.Gainsboro,BackColor=Color.Black,Font=new Font("Segoe UI",14),Text="Dinbox"};
 readonly string portalUrl;
 readonly string portalDomain;
 readonly bool selfTest=Program.Opt.SelfTest!=null;
 bool fullscreen,folded;
 int lastCommandTick;
 string lastCommand;
 // The portal is a fixed-size page (<meta name="viewport" content="width=1280, height=720">). The Android box
 // scales it to the whole TV; Dinbox does the same in the largest area of that shape in the window.
 Size design=new Size(1280,720);
 double zoomFix=1;
 bool zoomChecked;
 FormBorderStyle savedBorder;
 Rectangle savedBounds;
 FormWindowState savedState;
 ContextMenuStrip menu;

 internal MainForm(){
   Text=Native.WindowTitle;
   try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch(Exception){}
   BackColor=Color.Black;
   ClientSize=new Size(1280,720);
   MinimumSize=new Size(480,300);
   StartPosition=FormStartPosition.CenterScreen;
   web.DefaultBackgroundColor=Color.Black;
   Controls.Add(web);
   Controls.Add(status);
   status.BringToFront();   // until the portal shows
   portalUrl=Program.Opt.SelfTestPage??Program.Opt.Portal??Program.Setting("portal")??Program.DefaultPortal;
   Uri u;
   portalDomain=Uri.TryCreate(portalUrl,UriKind.Absolute,out u)?Domain(u.Host):"";
   Load+=async delegate{await Init();};
   // it starts in a window (centred, at most 90% of the screen); F11 or --fullscreen for full screen
   try{var wa=Screen.FromPoint(Cursor.Position).WorkingArea;ClientSize=new Size(Math.Min(1280,wa.Width*9/10),Math.Min(720,wa.Height*9/10));}catch(Exception){}
   Shown+=delegate{if(Program.Opt.Fullscreen&&!Program.Opt.Windowed)SetFullscreen(true);};
   Resize+=delegate{Folded(WindowState==FormWindowState.Minimized);LayoutPage();RateForWindow();};
   DpiChanged+=delegate{LayoutPage();};
   var saved=Regex.Match(Program.Setting("viewport")??"",@"^(\d+)x(\d+)$");
   if(saved.Success)design=new Size(int.Parse(saved.Groups[1].Value),int.Parse(saved.Groups[2].Value));
   FormClosing+=OnClosing;
   FormClosed+=delegate{DisplayRate.Restore();if(Memory!=null)Memory.Dispose();if(Bridge!=null)Bridge.Shutdown();if(Relay!=null)Relay.Dispose();if(Clearance!=null)Clearance.Dispose();if(Ipv4!=null)Ipv4.Dispose();if(updateReady!=null)Updater.Launch(updateReady,false);};
 }

 static void Log(string s){Program.Log(s);}
 internal bool IsFullscreen{get{return fullscreen;}}

 // "portal.cri007.pro" -> "cri007.pro": the portal may use other names of its own domain.
 static string Domain(string host){
   var parts=host.ToLowerInvariant().Split('.');
   return parts.Length>=2?parts[parts.Length-2]+"."+parts[parts.Length-1]:host.ToLowerInvariant();
 }
 bool PortalHost(string host){
   host=(host??"").ToLowerInvariant();
   if(portalDomain.Length>0&&(host==portalDomain||host.EndsWith("."+portalDomain)))return true;
   foreach(var extra in (Program.Setting("allowhosts")??"").Split(new[]{',',' ',';'},StringSplitOptions.RemoveEmptyEntries))
     if(host==extra.ToLowerInvariant()||host.EndsWith("."+extra.ToLowerInvariant()))return true;
   return false;
 }
 internal bool Trusted(string source){
   if(selfTest)return true;
   Uri u;
   if(!Uri.TryCreate(source,UriKind.Absolute,out u))return false;
   return u.Scheme=="about"||u.Scheme=="data"||((u.Scheme=="https"||u.Scheme=="http")&&PortalHost(u.Host));
 }

 static string BrowserArguments(Ipv4Proxy ipv4){
   // A normal Edge WebView2 with the browser's security checks on: the portal's site protection
   // ("Verify you are human") must see an ordinary browser. Streams reach the browser player through
   // the relay (Relay.cs). Media keys reach the page as keys; the page may call the local relay.
   // Over IPv4 only, through Ipv4Proxy.cs (127.0.0.1 itself, the relay, stays direct).
   return "--autoplay-policy=no-user-gesture-required --disable-features=HardwareMediaKeyHandling,LocalNetworkAccessChecks"+
     (ipv4!=null?" --proxy-server=http://"+ipv4.Address:"");
 }
 internal Ipv4Proxy Ipv4;
 internal long LastSpeedBps;   // the last download speed the page measured (F12 menu)
 void StartIpv4(){
   if(!Ipv4Proxy.Wanted){Log("IPv4 only: off (ipv4only=0 in settings.txt)");return;}
   try{
     Ipv4=new Ipv4Proxy();
     System.Net.WebRequest.DefaultWebProxy=new System.Net.WebProxy("http://"+Ipv4.Address){BypassProxyOnLocal=true};
     Log("IPv4 only: the browser, the relay and updates go through "+Ipv4.Address+" (IPv4 addresses only); VLC uses --ipv4");
   }catch(Exception e){Log("IPv4 only: the proxy didn't start ("+e.Message+"), so IPv6 stays possible");}
 }
 // Self-test: a plain-HTTP request through the proxy, the way the relay fetches streams.
 void TestIpv4(){
   if(Ipv4==null){Log("IPv4 proxy test (plain HTTP): failed: no proxy");return;}
   Task.Run(()=>{
     try{
       var url=new Uri("http://example.com/");
       if(System.Net.WebRequest.DefaultWebProxy.IsBypassed(url))throw new Exception("requests bypass the proxy");
       var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
       req.Timeout=20000;
       using(var resp=(System.Net.HttpWebResponse)req.GetResponse())
       using(var r=new StreamReader(resp.GetResponseStream())){
         string body=r.ReadToEnd();
         Log("IPv4 proxy test (plain HTTP): "+((int)resp.StatusCode==200&&body.Contains("Example Domain")?"passed":"failed: HTTP "+(int)resp.StatusCode));
       }
     }catch(Exception e){Log("IPv4 proxy test (plain HTTP): failed: "+e.Message);}
     // A big piece through the relay, in parts over several connections: the same bytes as asked in one go.
     try{
       if(Relay==null)throw new Exception("no relay");
       string url="http://127.0.0.1:8765/media/big.ts";
       byte[] whole,parted;
       using(var wc=new System.Net.WebClient{Proxy=null})whole=wc.DownloadData(url);
       var t0=DateTime.UtcNow;
       using(var wc=new System.Net.WebClient{Proxy=null})parted=wc.DownloadData(Relay.Address(url));
       bool same=whole.Length==parted.Length&&whole.SequenceEqual(parted);
       Log("relay in parts test: "+(same&&whole.Length>2*1048576?"passed: "+parted.Length/1024+" KB in "+(int)(DateTime.UtcNow-t0).TotalMilliseconds+" ms":"failed: "+whole.Length+" bytes asked, "+parted.Length+" through the relay"+(same?"":", different")));
     }catch(Exception e){Log("relay in parts test: failed: "+e.Message);}
     // The relay's own way: straight to the server's IPv4 address with its name in Host, following a redirect
     // (http://github.com/ answers 301 to https://github.com/).
     foreach(var target in new[]{"http://example.com/","http://github.com/"}){
       try{
         if(Relay==null)throw new Exception("no relay");
         var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(Relay.Address(target));
         req.Timeout=30000;
         req.Proxy=null;
         using(var resp=(System.Net.HttpWebResponse)req.GetResponse())
         using(var r=new StreamReader(resp.GetResponseStream())){
           string body=r.ReadToEnd();
           bool ok=(int)resp.StatusCode==200&&body.IndexOf(target.Contains("github")?"GitHub":"Example Domain",StringComparison.OrdinalIgnoreCase)>=0;
           Log("relay over IPv4 test ("+target+"): "+(ok?"passed":"failed: HTTP "+(int)resp.StatusCode+", "+body.Length+" bytes"));
         }
       }catch(Exception e){Log("relay over IPv4 test ("+target+"): failed: "+e.Message);}
     }
   });
 }

 async Task Init(){
   try{
     string folder=Path.Combine(Program.DataDir,selfTest?"WebView2-test":"WebView2");
     StartIpv4();
     var options=new CoreWebView2EnvironmentOptions(BrowserArguments(Ipv4),null,null,false,null);
     var env=await CoreWebView2Environment.CreateAsync(null,folder,options);
     await web.EnsureCoreWebView2Async(env);
     Core=web.CoreWebView2;
     LayoutPage();
     Bridge=new Bridge(this,env);
     Memory=new MemoryLog(this,env);
     Clearance=new Clearance(this,env);
     StartUpdates();
     // Streams (relay, VLC) go out with the browser's own identity: the provider sees one device.
     UserAgent=Program.Setting("useragent")??Core.Settings.UserAgent;
     try{
       Relay=new Relay(UserAgent);
       Relay.Speed=(bps,conns)=>{try{BeginInvoke(new Action(()=>{if(Bridge!=null)Bridge.Post(new Dictionary<string,object>{{"t","netspeed"},{"bps",bps},{"conns",conns}});}));}catch(Exception){}};
     }catch(Exception e){Log("stream relay didn't start: "+e.Message);}
     var s=Core.Settings;
     s.AreDevToolsEnabled=Program.Opt.Debug;
     s.AreDefaultContextMenusEnabled=Program.Opt.Debug;
     s.AreBrowserAcceleratorKeysEnabled=false;
     s.IsStatusBarEnabled=false;
     s.IsZoomControlEnabled=false;
     s.IsPinchZoomEnabled=false;
     s.IsSwipeNavigationEnabled=false;
     s.IsGeneralAutofillEnabled=false;
     s.IsPasswordAutosaveEnabled=false;
     s.IsBuiltInErrorPageEnabled=false;
     s.AreHostObjectsAllowed=false;
     await Core.AddScriptToExecuteOnDocumentCreatedAsync(PageScripts());
     Core.WebMessageReceived+=Bridge.OnMessage;
     Core.NavigationStarting+=OnNavigationStarting;
     Core.NavigationCompleted+=OnNavigationCompleted;
     Core.NewWindowRequested+=OnNewWindowRequested;
     Core.PermissionRequested+=OnPermissionRequested;
     Core.ProcessFailed+=OnProcessFailed;
     Core.DocumentTitleChanged+=delegate{if(!selfTest)Text=Native.WindowTitle;};
     if(Program.Opt.Debug)Core.WebResourceResponseReceived+=OnResponse;
     Core.WebResourceResponseReceived+=OnApiResponse;
     WatchMedia();
     if(selfTest&&portalUrl.StartsWith("https://selftest.dinbox/"))   // the self-test page, on an address of its own
       Core.SetVirtualHostNameToFolderMapping("selftest.dinbox",Path.Combine(Program.Opt.SelfTest,"site"),CoreWebView2HostResourceAccessKind.Allow);
     Log("portal "+portalUrl+", browser "+s.UserAgent+", player "+Bridge.Player);
     status.Text="Opening Dinbox…";
     Core.Navigate(portalUrl);
     ForgetAutofill();
     if(selfTest){Log("rate choice test: "+DisplayRate.SelfCheck());TestIpv4();StartSelfTestTimer();}
     else{
       var t=new Timer{Interval=8000};   // VLC is ready before it's needed
       t.Tick+=delegate{t.Dispose();Bridge.PrepareVlcSoon();};
       t.Start();
     }
   }catch(Exception e){
     Log("WebView2 start failed: "+e);
     if(selfTest){ExitCode=3;Close();return;}
     MessageBox.Show(this,"Dinbox couldn't open its window (Microsoft Edge WebView2).\n\n"+e.Message+"\n\nDetails: "+Program.LogFile,"Dinbox",MessageBoxButtons.OK,MessageBoxIcon.Error);
     Close();
   }
 }

 // hls.js and mpegts.js, kept out of the portal's own globals, then shim.js (the Android side). None of it runs
 // on a page the server sent with an error status: that's how a site's check page ("Verify you are human",
 // HTTP 403) arrives, and it must see the browser exactly as it is.
 static string PageScripts(){
   var sb=new StringBuilder();
   sb.Append("(function(){if(window.top!==window)return;try{var n=performance.getEntriesByType('navigation')[0];if(n&&n.responseStatus>=400)return;}catch(e){}if(/^\\/cdn-cgi\\//.test(location.pathname))return;\n");
   foreach(var lib in new[]{new[]{"hls","Hls"},new[]{"mpegts","mpegts"}}){
     if(!Embedded.Has(lib[0]))continue;
     string code=Regex.Replace(Embedded.Text(lib[0]),@"//# sourceMappingURL=\S*","");
     string g=lib[1];
     sb.Append("(function(){if(window.top!==window||window.__dinbox)return;var had=Object.prototype.hasOwnProperty.call(window,'"+g+"'),old=window."+g+";var exports,module,define;\n");
     sb.Append(code);
     sb.Append("\n;var L=window.__dinboxLibs=window.__dinboxLibs||{};L."+g+"=window."+g+";if(had)window."+g+"=old;else try{delete window."+g+";}catch(e){window."+g+"=undefined;}}).call(window);\n");
   }
   sb.Append(Embedded.Text("shim"));
   sb.Append("\n})();\n");
   return sb.ToString();
 }

 void OnNavigationStarting(object sender,CoreWebView2NavigationStartingEventArgs e){
   if(Bridge!=null)Bridge.PageReady=false;
   Uri u;
   if(selfTest||!Uri.TryCreate(e.Uri,UriKind.Absolute,out u))return;
   if(u.Scheme=="about"||u.Scheme=="data")return;
   if((u.Scheme=="https"||u.Scheme=="http")&&PortalHost(u.Host)){Log("open "+Program.SafeUrl(e.Uri));return;}
   e.Cancel=true;
   Log("kept out of the Dinbox window: "+Program.SafeUrl(e.Uri)+(e.IsUserInitiated?" (opened in the browser)":""));
   if(e.IsUserInitiated&&(u.Scheme=="https"||u.Scheme=="http"))Native.Open(u.AbsoluteUri);
 }

 void OnNavigationCompleted(object sender,CoreWebView2NavigationCompletedEventArgs e){
   status.Visible=false;
   if(e.IsSuccess){LayoutPage();Bridge.SendPrefs();web.Focus();return;}
   var error=e.WebErrorStatus;
   Log("page didn't open: "+error+", HTTP "+e.HttpStatusCode);
   // A server's own error or check page (HTTP 403, 503...) stays visible; network failures get the retry page.
   if(error==CoreWebView2WebErrorStatus.Unknown||error==CoreWebView2WebErrorStatus.OperationCanceled||selfTest)return;
   Core.NavigateToString(OfflinePage(error.ToString()));
 }

 static string OfflinePage(string error){
   return "<!DOCTYPE html><html><head><meta charset='utf-8'><title>Dinbox</title><style>body{margin:0;height:100vh;display:flex;align-items:center;justify-content:center;background:#0b1320;color:#dfe6f0;font:20px 'Segoe UI',sans-serif;text-align:center}"+
     "button{font:inherit;margin-top:28px;padding:12px 34px;border:0;border-radius:6px;background:#ff7f50;color:#0b1320}small{color:#8899aa}</style></head><body><div>"+
     "<div style='font-size:30px'>Dinbox nu se poate conecta</div><div>Dinbox can't connect to the portal</div><p><small>"+System.Net.WebUtility.HtmlEncode(error)+"</small></p>"+
     "<div>Verifică internetul. Reîncerc în <span id=s>15</span> s.<br><small>Check your internet connection. Retrying in a moment.</small></div>"+
     "<button id=b autofocus>Reîncearcă / Retry</button></div><script>var n=15,s=document.getElementById('s');function go(){chrome.webview.postMessage({t:'host',a:'reload'});}"+
     "document.getElementById('b').onclick=go;setInterval(function(){n--;if(n<=0)go();else s.textContent=n;},1000);</script></body></html>";
 }

 void OnNewWindowRequested(object sender,CoreWebView2NewWindowRequestedEventArgs e){
   e.Handled=true;
   Uri u;
   if(Uri.TryCreate(e.Uri,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")){
     Log("new window: "+Program.SafeUrl(e.Uri)+" (opened in the browser)");
     Native.Open(u.AbsoluteUri);
   }
 }

 void OnPermissionRequested(object sender,CoreWebView2PermissionRequestedEventArgs e){
   var k=e.PermissionKind;
   bool allow=k==CoreWebView2PermissionKind.Autoplay||k==CoreWebView2PermissionKind.LocalNetwork||k==CoreWebView2PermissionKind.LoopbackNetwork;
   e.State=allow?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
   Log("permission "+k+" for "+e.Uri+": "+(allow?"allowed":"denied"));
 }

 void OnProcessFailed(object sender,CoreWebView2ProcessFailedEventArgs e){
   Log("WebView2 process failed: "+e.ProcessFailedKind+" "+e.Reason+" exit "+e.ExitCode);
   if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited){
     if(selfTest){ExitCode=4;Close();return;}
     MessageBox.Show(this,"Dinbox's browser stopped. Start Dinbox again.\n\nDetails: "+Program.LogFile,"Dinbox",MessageBoxButtons.OK,MessageBoxIcon.Warning);
     Close();
   }else if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited||e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessUnresponsive){
     if(Bridge!=null)Bridge.StopVideo();
     try{Core.Reload();}catch(Exception){}
   }
 }

 // --debug: keeps a copy of the portal's scripts (portal-dump folder), to see what the portal expects.
 async void OnResponse(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
   try{
     Uri u=new Uri(e.Request.Uri);
     if(!PortalHost(u.Host)||!(u.AbsolutePath.EndsWith(".js")||u.AbsolutePath.EndsWith(".html")||u.AbsolutePath.EndsWith(".css")))return;
     var stream=await e.Response.GetContentAsync();
     if(stream==null)return;
     string rel=Regex.Replace(u.Host+u.AbsolutePath,@"[^A-Za-z0-9._/-]","_").Replace('/',Path.DirectorySeparatorChar);
     string path=Path.Combine(Program.DataDir,"portal-dump",rel);
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     using(var f=File.Create(path))await stream.CopyToAsync(f);
   }catch(Exception x){Log("dump: "+x.Message);}
 }

 static bool Scaling{get{return Program.Setting("scale")!="0";}}

 // The page area: the portal's shape, as large as fits and centred (black around it, like a TV picture),
 // zoomed so that the page sees its own size (1280x720 CSS pixels) however big the window is.
 internal void LayoutPage(){
   var c=ClientSize;
   if(c.Width<=0||c.Height<=0||WindowState==FormWindowState.Minimized)return;
   if(!Scaling){
     web.Bounds=new Rectangle(Point.Empty,c);
     if(Core!=null)web.ZoomFactor=1;
     return;
   }
   double ratio=(double)design.Width/design.Height;
   int w=c.Width,h=(int)Math.Round(w/ratio);
   if(h>c.Height){h=c.Height;w=(int)Math.Round(h*ratio);}
   var box=new Rectangle((c.Width-w)/2,(c.Height-h)/2,w,h);
   if(box!=web.Bounds){web.Bounds=box;zoomChecked=false;}
   if(Core==null)return;
   double zoom=w/(design.Width*(DeviceDpi/96.0))*zoomFix;
   zoom=Math.Max(0.25,Math.Min(5,zoom));
   if(Math.Abs(web.ZoomFactor-zoom)>0.0005)web.ZoomFactor=zoom;
 }

 // The portal page says what size it was made for and how wide it sees itself (shim.js).
 internal void PageViewport(int w,int h,double innerWidth){
   if(w>=320&&w<=3840){
     if(h<180||h>2160)h=(int)Math.Round(w*9/16.0);
     if(w!=design.Width||h!=design.Height){
       design=new Size(w,h);
       zoomFix=1;
       zoomChecked=false;
       Program.Save("viewport",w+"x"+h);
       Log("portal page size "+w+"x"+h);
       LayoutPage();
       return;
     }
     // Corrects the zoom once if the page isn't as wide as planned (an unusual display scale).
     if(Scaling&&!zoomChecked&&innerWidth>0){
       zoomChecked=true;
       double off=innerWidth/design.Width;
       if(Math.Abs(off-1)>0.01){
         zoomFix=Math.Max(0.5,Math.Min(2,zoomFix*off));
         Log("page zoom corrected by "+off.ToString("0.###",CultureInfo.InvariantCulture));
         LayoutPage();
       }
     }
   }
 }

 // The browser's media log: the decoder it picked (on the graphics card or not) and its own smoothness
 // figures (roughness, freezing), written to dinbox.log when they change.
 readonly Dictionary<string,string> mediaSeen=new Dictionary<string,string>();
 DateTime mediaSmoothLogged;
 async void WatchMedia(){
   try{
     var props=Core.GetDevToolsProtocolEventReceiver("Media.playerPropertiesChanged");
     props.DevToolsProtocolEventReceived+=(s,e)=>{
       try{
         var m=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(e.ParameterObjectAsJson);
         var list=m.ContainsKey("properties")?m["properties"] as IEnumerable:null;
         if(list==null)return;
         var parts=new List<string>();
         bool smoothness=false;
         foreach(var o in list){
           var p=o as IDictionary<string,object>;
           if(p==null||!p.ContainsKey("name"))continue;
           string name=Convert.ToString(p["name"]),value=p.ContainsKey("value")?Convert.ToString(p["value"],CultureInfo.InvariantCulture):"";
           if(!new[]{"kVideoDecoderName","kIsPlatformVideoDecoder","kAudioDecoderName","kRendererName","kResolution","kFramerate","kVideoPlaybackRoughness","kVideoPlaybackFreezing","kHardwareContextReset"}.Contains(name))continue;
           string old;
           if(mediaSeen.TryGetValue(name,out old)&&old==value)continue;
           mediaSeen[name]=value;
           if(name=="kVideoPlaybackRoughness"||name=="kVideoPlaybackFreezing")smoothness=true;
           parts.Add(name.Substring(1)+"="+value);
         }
         if(parts.Count==0)return;
         if(smoothness&&parts.Count<=2&&(DateTime.Now-mediaSmoothLogged).TotalSeconds<30)return;   // at most every 30 s
         if(smoothness)mediaSmoothLogged=DateTime.Now;
         Log("media: "+string.Join(", ",parts));
       }catch(Exception){}
     };
     var errors=Core.GetDevToolsProtocolEventReceiver("Media.playerErrorsRaised");
     errors.DevToolsProtocolEventReceived+=(s,e)=>Log("media error: "+(e.ParameterObjectAsJson.Length>400?e.ParameterObjectAsJson.Substring(0,400):e.ParameterObjectAsJson));
     await Core.CallDevToolsProtocolMethodAsync("Media.enable","{}");
   }catch(Exception e){Log("media log: "+e.Message);}
   // The graphics card(s) and the screen mode, from Windows (which decoder the browser uses comes in the media lines).
   await Task.Run(()=>{
     try{
       using(var q=new System.Management.ManagementObjectSearcher("SELECT Name, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
         foreach(System.Management.ManagementObject o in q.Get())
           using(o)Log("gpu: "+o["Name"]+", driver "+o["DriverVersion"]+(o["CurrentRefreshRate"]!=null?", screen "+o["CurrentHorizontalResolution"]+"x"+o["CurrentVerticalResolution"]+" at "+o["CurrentRefreshRate"]+" Hz":""));
     }catch(Exception e){Log("gpu info: "+e.Message);}
   });
   LogScreenModes();
 }

 // The refresh rates this screen offers at its current resolution (see DisplayRate).
 void LogScreenModes(){
   try{
     string device=Screen.FromControl(this).DeviceName;
     DisplayRate.DevMode now;
     if(!DisplayRate.Current(device,out now))return;
     var rates=DisplayRate.Modes(device).Select(m=>m.dmDisplayFrequency).Distinct().OrderBy(r=>r);
     Log("screen "+device+": "+now.dmPelsWidth+"x"+now.dmPelsHeight+" at "+now.dmDisplayFrequency+" Hz; offers "+string.Join(", ",rates)+" Hz");
     Log("screen modes: "+DisplayRate.Describe(device));
   }catch(Exception e){Log("screen modes: "+e.Message);}
 }

 // ---- the screen's refresh rate follows the film while Dinbox covers the screen (full screen or maximised)
 static bool MatchRate{get{return Program.Setting("matchrate")!="0";}}
 bool Covering{get{return fullscreen||WindowState==FormWindowState.Maximized;}}
 double filmFps;
 Timer idle;

 internal void FilmRate(double fps){
   filmFps=fps;
   if(idle!=null)idle.Stop();
   if(!MatchRate||!Covering||selfTest||fps<=0)return;
   string device=Screen.FromControl(this).DeviceName;
   Task.Run(()=>DisplayRate.Match(device,fps));
 }

 // Nothing playing: the screen goes back to normal after 20 s (not between two channels).
 internal void PlaybackIdle(){
   filmFps=0;
   AskUpdateWhenIdle();
   if(!DisplayRate.Changed)return;
   if(idle==null){
     idle=new Timer{Interval=20000};
     idle.Tick+=delegate{idle.Stop();if(filmFps==0)Task.Run(()=>DisplayRate.Restore());};
   }
   idle.Stop();
   idle.Start();
 }

 // After a change of window state: back to normal when Dinbox no longer covers the screen, the film's rate again when it does.
 void RateForWindow(){
   if(WindowState==FormWindowState.Minimized||!Covering){if(DisplayRate.Changed)Task.Run(()=>DisplayRate.Restore());}
   else if(filmFps>0&&MatchRate)FilmRate(filmFps);
 }

 // Closing while a film plays: like Back on the box first, so the portal leaves the player its own way and
 // saves where you were; Dinbox closes once playback has stopped and the portal had a moment to save (3 s at most).
 bool leaving;
 void OnClosing(object sender,FormClosingEventArgs e){
   if(leaving||selfTest||Core==null||Bridge==null||!Bridge.Playing)return;
   leaving=true;
   e.Cancel=true;
   Log("closing while playing: leaving the player first");
   Exec("__dinbox&&__dinbox.leave()");
   var wait=new Timer{Interval=200};
   int waited=0,stoppedAt=-1;
   wait.Tick+=delegate{
     waited+=200;
     if(stoppedAt<0&&!Bridge.Playing)stoppedAt=waited;
     if((stoppedAt>=0&&waited-stoppedAt>=1200)||waited>=3000){wait.Dispose();Close();}
   };
   wait.Start();
 }

 // The portal's calls to its server (/api): the call's name and the result only, never addresses, values or
 // answers, to see when it saves where you were in a film and why it might end a session.
 readonly Dictionary<string,DateTime> apiLogged=new Dictionary<string,DateTime>();
 async void OnApiResponse(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
   try{
     Uri u;
     if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out u)||!PortalHost(u.Host)||!u.AbsolutePath.StartsWith("/api"))return;
     string name=u.AbsolutePath;
     var q=System.Web.HttpUtility.ParseQueryString(u.Query);
     foreach(var k in new[]{"method","action","cmd","func"})if(q[k]!=null)name+=" "+k+"="+q[k];
     int status=e.Response.StatusCode;
     string error="";
     string type=e.Response.Headers.Contains("Content-Type")?e.Response.Headers.GetHeader("Content-Type"):"";
     if(type.Contains("json")){
       var stream=await e.Response.GetContentAsync();
       string text=null;
       if(stream!=null)using(var ms=new MemoryStream()){
         await stream.CopyToAsync(ms);
         if(ms.Length<262144)text=Encoding.UTF8.GetString(ms.ToArray());
       }
       if(text!=null){
         var m=Regex.Match(text,@"""error""\s*:\s*(\{[^}]*\}|""[^""]*""|\d+|true)");
         if(m.Success&&m.Groups[1].Value!="0"){
           var msg=Regex.Match(m.Groups[1].Value,@"""(message|msg|text|description)""\s*:\s*""([^""]{0,160})");
           var code=Regex.Match(m.Groups[1].Value,@"""code""\s*:\s*""?(\w+)");
           error=" error"+(code.Success?" "+code.Groups[1].Value:"")+(msg.Success?": "+msg.Groups[2].Value:(m.Groups[1].Value.StartsWith("\"")?": "+m.Groups[1].Value.Trim('"'):""));
         }
       }
     }
     if(status==403&&e.Response.Headers.Contains("cf-mitigated"))error+=" (Cloudflare's check: "+e.Response.Headers.GetHeader("cf-mitigated")+")";
     string line=e.Request.Method+" "+name+" "+status+error;
     DateTime last;
     if(error.Length==0&&status<400&&apiLogged.TryGetValue(line,out last)&&(DateTime.Now-last).TotalSeconds<60)return;   // the same routine call: once a minute
     apiLogged[line]=DateTime.Now;
     Log("api: "+line);
   }catch(Exception){}
 }

 // Cloudflare's 30 minutes ran out (see Clearance.cs): the page holds the portal's call until this is done.
 internal void RenewClearance(string asked){
   if(Clearance==null)return;
   Uri u,a;
   string url=null;
   if(selfTest&&Uri.TryCreate(asked??"",UriKind.Absolute,out a)&&(a.Scheme=="http"||a.Scheme=="https"))url=a.AbsoluteUri;   // the self-test's own check page
   else if(Uri.TryCreate(Core.Source??"",UriKind.Absolute,out u)&&PortalHost(u.Host))
     url=u.GetLeftPart(UriPartial.Authority)+(Program.Setting("clearancepath")??"/api/tvmiddleware/api/health/check/");   // answers without signing in
   if(url==null){ClearanceDone(false);return;}
   Clearance.Renew(url);
 }
 internal void ClearanceDone(bool ok){
   if(Bridge!=null)Bridge.Post(new Dictionary<string,object>{{"t","cleared"},{"ok",ok}});
   web.Focus();
 }

 // ---- updates (Updater.cs): 20 s after starting, then every 6 hours
 string updateReady,updateVersion;
 internal string UpdateVersion{get{return updateReady!=null?updateVersion:null;}}   // for the label under the user ID
 bool updateChecking;
 readonly System.Windows.Forms.Timer updateTimer=new System.Windows.Forms.Timer{Interval=20000};
 void StartUpdates(){
   if(selfTest)return;
   if(Program.Opt.Updated)Log("Dinbox updated to "+BuildInfo.AppVersion);
   Task.Run(async()=>{await Task.Delay(15000);Updater.CleanUp(null);});
   updateTimer.Tick+=delegate{
     updateTimer.Interval=6*3600*1000;
     if(Updater.Automatic&&updateReady==null)CheckForUpdate(false);
   };
   updateTimer.Start();
 }
 async void CheckForUpdate(bool manual){
   if(updateReady!=null){if(manual)AskUpdate();return;}
   if(updateChecking)return;
   updateChecking=true;
   Updater.Found found=null;
   Exception error=null;
   string feed=Updater.Feed;
   Updater.Downloading=(version,size)=>BeginInvoke(new Action(()=>{
     Log("update: Dinbox "+version+" found, downloading"+(size>0?" ("+size/1048576+" MB)":""));
     if(Bridge!=null)Bridge.Post(new Dictionary<string,object>{{"t","notice"},{"text","Dinbox "+version+" found: downloading the update in the background\u2026"},{"ms",8000}});
   }));
   try{found=await Task.Run(()=>Updater.Check(feed));}catch(Exception e){error=e;}
   updateChecking=false;
   if(error!=null){
     Log("update check failed: "+error.Message);
     if(manual)MessageBox.Show(this,"Dinbox couldn't check for updates.\n\n"+error.Message,"Dinbox update",MessageBoxButtons.OK,MessageBoxIcon.Warning);
     return;
   }
   if(found==null){
     Log("update check: "+BuildInfo.AppVersion+" is the newest");
     if(manual)MessageBox.Show(this,"You have the newest Dinbox for Windows ("+BuildInfo.AppVersion+").","Dinbox update",MessageBoxButtons.OK,MessageBoxIcon.Information);
     return;
   }
   updateReady=found.Path;
   updateVersion=found.Version;
   if(Bridge!=null)Bridge.SendPrefs();
   Log("update: Dinbox "+found.Version+" ("+found.Tag+") downloaded and checked");
   if(manual||Bridge==null||!Bridge.Playing)AskUpdate();
   else{
     // Live TV starts playing right away: a note over the picture now, the question once you stop watching.
     Log("update: something is playing; a note on screen, the question when playback stops (or it installs when Dinbox closes)");
     updateAskWhenIdle=true;
     if(Bridge!=null)Bridge.Post(new Dictionary<string,object>{{"t","notice"},{"text","Dinbox "+found.Version+" is ready. F12 \u2192 Update now, or it updates when you close Dinbox."},{"ms",15000}});
   }
 }
 bool updateAskWhenIdle;
 System.Windows.Forms.Timer updateIdleTimer;
 // Playback stopped: if it stays stopped for 4 s (not just a channel change), ask about the waiting update.
 void AskUpdateWhenIdle(){
   if(!updateAskWhenIdle||updateReady==null)return;
   if(updateIdleTimer==null){
     updateIdleTimer=new System.Windows.Forms.Timer{Interval=4000};
     updateIdleTimer.Tick+=delegate{
       updateIdleTimer.Stop();
       if(updateAskWhenIdle&&updateReady!=null&&Bridge!=null&&!Bridge.Playing){updateAskWhenIdle=false;AskUpdate();}
     };
   }
   updateIdleTimer.Stop();
   updateIdleTimer.Start();
 }
 void AskUpdate(){
   if(updateReady==null)return;
   var answer=MessageBox.Show(this,"Dinbox for Windows "+updateVersion+" is ready (you have "+BuildInfo.AppVersion+").\n\nUpdate now? Dinbox closes and opens again in a few seconds.\n\nIf you choose No, it updates when you close Dinbox.","Dinbox update",MessageBoxButtons.YesNo,MessageBoxIcon.Information);
   if(answer!=DialogResult.Yes){Log("update: later, when Dinbox closes");return;}
   if(Updater.Launch(updateReady,true)){updateReady=null;Close();}
 }

 // Form entries and passwords the browser might have kept from older versions (autofill is off since): once.
 async void ForgetAutofill(){
   if(Program.Setting("autofillcleared")=="1"||Core==null)return;
   try{
     await Core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.GeneralAutofill|CoreWebView2BrowsingDataKinds.PasswordAutosave);
     Program.Save("autofillcleared","1");
     Log("browser profile: saved form entries and passwords cleared");
   }catch(Exception e){Log("browser profile: couldn't clear saved form entries: "+e.Message);}
 }

 void Folded(bool minimized){
   if(Core==null||minimized==folded)return;
   folded=minimized;
   Exec("__dinbox&&__dinbox.fire('"+(minimized?"Device.onFoldApp":"Device.onUnfoldApp")+"')");
 }

 internal void Exec(string script){
   try{if(Core!=null)Core.ExecuteScriptAsync("try{"+script+"}catch(e){}");}catch(Exception){}
 }

 internal void SetFullscreen(bool on){
   if(on==fullscreen)return;
   if(on){
     savedBorder=FormBorderStyle;
     savedState=WindowState;
     savedBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
     FormBorderStyle=FormBorderStyle.None;
     WindowState=FormWindowState.Normal;
     Bounds=Screen.FromControl(this).Bounds;
   }else{
     FormBorderStyle=savedBorder==FormBorderStyle.None?FormBorderStyle.Sizable:savedBorder;
     Bounds=savedBounds.Width>0?savedBounds:new Rectangle(Bounds.X+80,Bounds.Y+80,1280,720);
     WindowState=savedState==FormWindowState.Minimized?FormWindowState.Normal:savedState;
   }
   fullscreen=on;
   if(Bridge!=null)Bridge.SendPrefs();
   web.Focus();
 }

 internal void ReloadPortal(){
   if(Bridge!=null)Bridge.StopVideo();
   Log("reloading the portal");
   if(Core!=null)Core.Navigate(portalUrl);
 }

 internal void HostCommand(string a){
   // The same key can arrive twice (from the page and from the window): once is enough.
   if(a==lastCommand&&unchecked(Environment.TickCount-lastCommandTick)<400)return;
   lastCommand=a;
   lastCommandTick=Environment.TickCount;
   switch(a){
     case "fullscreen": SetFullscreen(!fullscreen); break;
     case "menu": ShowMenu(); break;
     case "reload": ReloadPortal(); break;
     case "devtools": if(Program.Opt.Debug&&Core!=null)Core.OpenDevToolsWindow(); break;
   }
 }

 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
   // Keys that reach the window itself (before the page is open, or from the menu).
   if(keyData==Keys.F11){HostCommand("fullscreen");return true;}
   if(keyData==Keys.F12){HostCommand("menu");return true;}
   return base.ProcessCmdKey(ref msg,keyData);
 }

 internal void ShowMenu(){
   if(menu!=null)menu.Dispose();
   menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true,Font=new Font("Segoe UI",12)};
   Func<string,bool,Action,ToolStripMenuItem> item=(text,check,act)=>{
     var parts=text.Split('\t');
     var i=new ToolStripMenuItem(parts[0]){Checked=check};
     if(parts.Length>1)i.ShortcutKeyDisplayString=parts[1];
     i.Click+=delegate{act();};
     return i;
   };
   string player=Bridge!=null?Bridge.Player:"auto";
   var players=new ToolStripMenuItem("Player");
   players.DropDownItems.Add(item("Automatic: browser, VLC when needed",player=="auto",()=>Bridge.SetPlayer("auto")));
   players.DropDownItems.Add(item("Browser player only",player=="web",()=>Bridge.SetPlayer("web")));
   players.DropDownItems.Add(item("VLC only",player=="vlc",()=>Bridge.SetPlayer("vlc")));
   menu.Items.Add(item("Full screen\tF11",fullscreen,()=>SetFullscreen(!fullscreen)));
   menu.Items.Add(players);
   menu.Items.Add(item("Match the screen to the film (23/24/50 Hz)",MatchRate,()=>{
     Program.Save("matchrate",MatchRate?"0":"1");
     Log("match the screen to the film: "+(MatchRate?"on":"off"));
     if(MatchRate)RateForWindow();else Task.Run(()=>DisplayRate.Restore());
   }));
   bool highest=Program.Setting("quality")=="highest";
   menu.Items.Add(item("Always the highest video quality"+(LastSpeedBps>0?" (connection: "+(LastSpeedBps/1e6).ToString(LastSpeedBps<1e7?"0.0":"0",CultureInfo.InvariantCulture)+" Mbit/s)":""),highest,()=>{
     Program.Save("quality",highest?"auto":"highest");
     Log("video quality: "+(highest?"the best for the connection":"always the highest"));
     if(Bridge!=null)Bridge.SendPrefs();
   }));
   bool stats=Program.Setting("stats")=="1";
   menu.Items.Add(item("Stats on screen (quality, bitrate, speed, buffer)",stats,()=>{
     Program.Save("stats",stats?"0":"1");
     Log("stats on screen: "+(stats?"off":"on"));
     if(Bridge!=null)Bridge.SendPrefs();
   }));
   bool smoothMotion=Program.Setting("smoothmotion")!="0";
   menu.Items.Add(item("Smooth motion when the screen can't match the film",smoothMotion,()=>{
     Program.Save("smoothmotion",smoothMotion?"0":"1");
     Log("smooth motion: "+(smoothMotion?"off":"on"));
     if(Bridge!=null)Bridge.SendPrefs();
   }));
   menu.Items.Add(item("Reload Dinbox\tCtrl+R",false,ReloadPortal));
   menu.Items.Add(item(updateReady!=null?"Update to "+updateVersion+" now":"Check for updates",false,()=>CheckForUpdate(true)));
   menu.Items.Add(item("Update automatically",Updater.Automatic,()=>{
     Program.Save("autoupdate",Updater.Automatic?"0":"1");
     Log("update automatically: "+(Updater.Automatic?"on":"off"));
   }));
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(item("Open the log folder",false,()=>Native.Open(Program.DataDir)));
   menu.Items.Add(item("About Dinbox for Windows",false,About));
   menu.Items.Add(item("Exit\tAlt+F4",false,Close));
   menu.Closed+=delegate{web.Focus();};
   var size=menu.GetPreferredSize(Size.Empty);
   menu.Show(this,new Point(Math.Max(0,(ClientSize.Width-size.Width)/2),Math.Max(0,(ClientSize.Height-size.Height)/2)));
   if(menu.Items.Count>0)menu.Items[0].Select();
 }

 void About(){
   MessageBox.Show(this,"Dinbox for Windows "+BuildInfo.AppVersion+"\n\nThe Dinbox portal in a Windows window (Microsoft Edge WebView2), with VLC "+BuildInfo.VlcVersion+" for streams the browser can't play.\n\n"+
     "Portal: "+portalUrl+"\nDevice ID: "+Bridge.DeviceId+"\nSettings and log: "+Program.DataDir+"\n\nBuilt-in software by others and its licences: THIRD-PARTY-NOTICES.txt in that folder.\n\nhttps://github.com/tassadaru/Dinbox-Windows","About Dinbox for Windows",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }

 // ---- --selftest: tests\selftest.html drives the page; screenshots and the report go to the given folder.
 object selfTestReport;
 bool selfTestOk;

 void FinishSelfTest(string name,bool ok,string detail){
   var report=selfTestReport as IDictionary<string,object>;
   selfTestReport=null;
   if(report==null)report=new Dictionary<string,object>();
   if(name!=null){
     var results=new ArrayList();   // (the page's list may be a fixed-size array)
     var old=report.ContainsKey("results")?report["results"] as IEnumerable:null;
     if(old!=null)foreach(var r in old)results.Add(r);
     results.Add(new Dictionary<string,object>{{"name",name},{"ok",ok},{"detail",detail??""}});
     report["results"]=results;
     selfTestOk=selfTestOk&&ok;
   }
   report["ok"]=selfTestOk;
   File.WriteAllText(Path.Combine(Program.Opt.SelfTest,"report.json"),new JavaScriptSerializer().Serialize(report),Encoding.UTF8);
   ExitCode=selfTestOk?0:1;
   Log("self-test finished: "+(selfTestOk?"passed":"failed")+(name!=null?" ("+name+": "+(ok?"ok":"failed")+" "+detail+")":""));
   Close();
 }
 void StartSelfTestTimer(){
   var t=new Timer{Interval=240000};
   t.Tick+=delegate{
     t.Dispose();
     Log("self-test: timed out");
     File.WriteAllText(Path.Combine(Program.Opt.SelfTest,"report.json"),"{\"ok\":false,\"error\":\"timeout\"}");
     ExitCode=3;
     Close();
   };
   t.Start();
 }

 internal async void SelfTestMessage(Dictionary<string,object> m){
   if(!selfTest)return;
   object a;
   m.TryGetValue("a",out a);
   string dir=Program.Opt.SelfTest;
   Directory.CreateDirectory(dir);
   if((a as string)=="shot"){
     string name=Regex.Replace(Convert.ToString(m["name"]),@"[^A-Za-z0-9_-]","_");
     try{
       using(var f=File.Create(Path.Combine(dir,name+".png")))
         await Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
     }catch(Exception e){Log("self-test screenshot "+name+": "+e.Message);}
     Bridge.Post(new Dictionary<string,object>{{"t","selftest-shot"},{"name",name}});
   }else if((a as string)=="done"){
     object ok,report,challenge;
     m.TryGetValue("ok",out ok);
     m.TryGetValue("report",out report);
     m.TryGetValue("challenge",out challenge);
     selfTestReport=report;
     selfTestOk=ok is bool&&(bool)ok;
     if(challenge is string){   // last: a page sent with HTTP 403 must be left alone
       Log("self-test: opening the check page "+challenge);
       var t=new Timer{Interval=20000};
       t.Tick+=delegate{t.Dispose();if(selfTestReport!=null)FinishSelfTest("A server's check page is left alone",false,"no answer from the check page");};
       t.Start();
       Core.Navigate((string)challenge);
     }else FinishSelfTest(null,true,null);
   }else if((a as string)=="challenge"){
     object ok,detail;
     m.TryGetValue("ok",out ok);
     m.TryGetValue("detail",out detail);
     FinishSelfTest("A server's check page is left alone",ok is bool&&(bool)ok,Convert.ToString(detail));
   }else if((a as string)=="resize"){
     SetFullscreen(false);
     WindowState=FormWindowState.Normal;
     ClientSize=new Size(Convert.ToInt32(m["w"]),Convert.ToInt32(m["h"]));
     Bridge.Post(new Dictionary<string,object>{{"t","selftest-resized"},{"w",ClientSize.Width},{"h",ClientSize.Height},{"box",web.Width+"x"+web.Height}});
   }else if((a as string)=="fullscreen"){
     SetFullscreen(m.ContainsKey("on")&&m["on"] is bool&&(bool)m["on"]);
   }
 }
}
