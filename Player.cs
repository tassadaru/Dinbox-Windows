using System;
using System.IO;
using System.Net.Http;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Text;

partial class Player : Form {
 const string lib="libvlc.dll";
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_new(int count,IntPtr args);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_media_player_new(IntPtr instance);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_media_new_location(IntPtr instance,byte[] uri);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_set_media(IntPtr p,IntPtr m);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_release(IntPtr m);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_set_hwnd(IntPtr p,IntPtr h);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_video_set_mouse_input(IntPtr p,int on);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_video_set_key_input(IntPtr p,int on);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int libvlc_media_player_play(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_pause(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_stop(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int libvlc_media_player_get_state(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern uint libvlc_media_player_has_vout(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern long libvlc_media_player_get_time(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int libvlc_audio_set_volume(IntPtr p,int n);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_release(IntPtr p);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_release(IntPtr instance);
 IntPtr instance,player;
 class Channel {
   public string name,link,id,group,guide,archive,icon,key,stream;public int days;
   public override string ToString(){return name;}
 }
 static HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(18),MaxResponseContentBufferSize=33554432};
 static string Escape(string s){return Uri.EscapeDataString(s);}
 class Service {
   public string root,client,auth;
   public async Task<Dictionary<string,object>> Call(string method,string query){
     string url=root+"/"+method+"/?client_id="+Escape(client)+query;
     if(auth!=null)url+="&authkey="+Escape(auth);
     var obj=new JavaScriptSerializer{MaxJsonLength=8388608}.Deserialize<Dictionary<string,object>>(await http.GetStringAsync(url));
     if(obj.ContainsKey("data") && obj["data"] is Dictionary<string,object>)return (Dictionary<string,object>)obj["data"];
     return obj;
   }
   public async Task<List<Channel>> Login(string key,string login,string password){
     var data=await Call("login","&api_key="+Escape(key)+"&abonement="+Escape(login)+"&password="+Escape(password));
     auth=Convert.ToString(data["authkey"]);
     if(string.IsNullOrWhiteSpace(auth))throw new Exception();
     var result=await Call("channel/list","&reject_multicast=1");
     var list=new List<Channel>();
     foreach(Dictionary<string,object> row in (System.Collections.IEnumerable)result["channels"]){
       object hidden;
       if(row.TryGetValue("is_hidden",out hidden) && (Convert.ToString(hidden)=="1" || string.Equals(Convert.ToString(hidden),"true",StringComparison.OrdinalIgnoreCase)))continue;
       list.Add(new Channel{name=Convert.ToString(row["name"]),id=Convert.ToString(row["id"])});
     }
     return list;
   }
 }
 static bool Network(string url){
   Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http");
 }
 static List<Channel> Parse(string data){
   var list=new List<Channel>();string name=null;
   foreach(string raw in data.Split('\n')){
     string line=raw.Trim();
     if(line.StartsWith("#EXTINF:"))name=line.Substring(line.LastIndexOf(',')+1).Trim();
     if(Network(line)){list.Add(new Channel{name=string.IsNullOrEmpty(name)?"Channel "+(list.Count+1):name,link=line});name=null;}
   }
   return list;
 }
 static Color navy=Color.FromArgb(16,26,43),ink=Color.FromArgb(7,14,26),accent=Color.Coral;
 Panel video=new Panel{Dock=DockStyle.Fill,BackColor=Color.Black};
 Panel side=new Panel{Dock=DockStyle.Left,Width=305,BackColor=navy,Padding=new Padding(16)};
 FlowLayoutPanel bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=58,Padding=new Padding(6),BackColor=navy};
 ListBox channels=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None,BackColor=navy,ForeColor=Color.White,HorizontalScrollbar=true};
 TextBox search=new TextBox{Dock=DockStyle.Top,BackColor=ink,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
 Label status=new Label{Dock=DockStyle.Top,Height=48,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(15,0,0,0),AutoEllipsis=true};
 Label welcome=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.LightSteelBlue,Text="Choose Xtream Codes to sign in to live TV.\n\nYou can also open a playlist, stream or video."};
 TrackBar volume=new TrackBar{Maximum=100,Value=70,TickStyle=TickStyle.None,Width=126,Margin=new Padding(6,10,0,0)};
 List<Channel> items=new List<Channel>();
 Service service;
 bool full;
 int generation;
 FormWindowState previous;
 Button ButtonFor(string name,int width,Action click){
   var b=new Button{Text=name,Width=width,Height=36,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(37,54,78),ForeColor=Color.White,UseVisualStyleBackColor=false};
   b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>click();return b;
 }
 void SetList(List<Channel> list,Service source){
   if(list.Count==0)throw new Exception();
   Stop();favOnly.Checked=false;items=list;service=source;
   groups.Items.Clear();groups.Items.Add("All channels");
   groups.Items.AddRange(list.Select(c=>c.group).Where(g=>g!=null).Distinct().OrderBy(g=>g).ToArray());
   groups.Visible=groups.Items.Count>1;groups.SelectedIndex=0;search.Clear();Filter();
   welcome.Text="Select a channel and press Enter";status.Text=list.Count+" available";
 }
 void Filter(){
   channels.BeginUpdate();channels.Items.Clear();
   foreach(var c in items)if((!favOnly.Checked||stars.Contains(c.key))&&(groups.SelectedIndex<=0||c.group==(string)groups.SelectedItem)&&c.name.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0)channels.Items.Add(c);
   if(channels.Items.Count>0)channels.SelectedIndex=0;
   channels.EndUpdate();
 }
 void Stop(){
   generation++;LoadLogo(null);libvlc_media_player_stop(player);welcome.Visible=true;status.Text="Ready";
 }
 void Play(){PlayChannel(channels.SelectedItem as Channel);}
 async void PlayChannel(Channel c){
   if(c==null)return;
   Stop();int current=generation;
   try{
     status.Text="Opening   "+c.name;string link=c.link;
     if(c.id!=null){
       var response=await service.Call("channel/url","&redirect=0&cid="+Escape(c.id));
       if(current!=generation)return;
       link=Convert.ToString(response["uri"]);if(!Network(link))throw new Exception();
     }
     var m=libvlc_media_new_location(instance,Encoding.UTF8.GetBytes(link+"\0"));
     if(m==IntPtr.Zero)throw new Exception();
     libvlc_media_player_set_media(player,m);libvlc_media_release(m);
     welcome.Hide();
     if(libvlc_media_player_play(player)!=0)throw new Exception();
     libvlc_audio_set_volume(player,volume.Value);
     status.Text=c.name;LoadLogo(c);
   }catch{if(current==generation)status.Text="Unable to open this channel. Check access and connection.";}
 }
 void Open(){
   using(var d=new OpenFileDialog{Filter="Playlist or video|*.m3u;*.m3u8;*.mp4;*.mkv;*.avi;*.ts;*.webm"}){
     if(d.ShowDialog()!=DialogResult.OK)return;
     try{
       string file=d.FileName;
       if(Path.GetExtension(file).ToLower().StartsWith(".m3u")){
         if(new FileInfo(file).Length>8388608)throw new Exception();
         string data=File.ReadAllText(file);
         if(!data.Contains("#EXT-X-")){SetList(Parse(data),null);return;}
       }
       SetList(new List<Channel>{new Channel{name=Path.GetFileName(file),link=new Uri(file).AbsoluteUri}},null);Play();
     }catch{status.Text="Choose a video or M3U playlist containing HTTP(S) streams.";}
   }
 }
 void Connect(bool api){
   using(var d=new Form{Text=api?"Provider API • Experimental":"Open a stream",Font=Font,BackColor=navy,ForeColor=Color.White,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(510,api?516:222)}){
     var fields=new List<TextBox>();int y=84;
     d.Controls.Add(new Label{Left=20,Top=14,Width=468,Height=70,Text=api?"Only use an HTTPS API address confirmed by your provider. Your login and key go to that server in the request URL and may appear in its logs.":"Enter a direct HTTP or HTTPS video address. For a channel list, open a local M3U file instead."});
     foreach(string label in api?new[]{"Smarty API base URL","Client ID","API key","Subscriber number","Password"}:new[]{"Stream URL"}){
       d.Controls.Add(new Label{Left=20,Top=y,Width=460,Height=24,Text=label});
       var box=new TextBox{Left=20,Top=y+25,Width=464,UseSystemPasswordChar=label=="API key"||label=="Password"||!api};
       d.Controls.Add(box);fields.Add(box);y+=72;
     }
     var submit=ButtonFor(api?"Connect":"Play",135,()=>{if(fields.All(b=>b.Text.Trim()!=""))d.DialogResult=DialogResult.OK;});
     submit.Location=new Point(348,y);d.Controls.Add(submit);d.AcceptButton=submit;
     if(d.ShowDialog()!=DialogResult.OK)return;
     var v=fields.Select(b=>b.Text).ToArray();
     if(!api){
       if(!Network(v[0])){status.Text="Enter an HTTP or HTTPS address.";return;}
       SetList(new List<Channel>{new Channel{name="Network stream",link=v[0]}},null);Play();return;
     }
     Uri u;
     if(!Uri.TryCreate(v[0],UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo+u.Query+u.Fragment!=""){status.Text="Use the provider’s HTTPS API base URL.";return;}
     Login(v);
   }
 }
 async void Login(string[] v){
   int current=++generation;status.Text="Connecting to provider…";
   try{
     var source=new Service{root=v[0].TrimEnd('/'),client=v[1]};
     var list=await source.Login(v[2],v[3],v[4]);
     if(current==generation)SetList(list,source);
   }catch{if(current==generation)status.Text="Connection failed. Check provider API access and account details.";}
 }
 void More(){
   var menu=new ContextMenuStrip();
   menu.Items.Add("Open playlist or video",null,(s,e)=>Open());
   menu.Items.Add("Open stream",null,(s,e)=>Connect(false));
   menu.Items.Add("Smarty API",null,(s,e)=>Connect(true));
   menu.Items.Add("Sign out and forget login",null,(s,e)=>{
     SaveLogin(false);Stop();items.Clear();service=null;groups.Items.Clear();groups.Hide();Filter();
     libvlc_media_player_set_media(player,IntPtr.Zero);
     welcome.Text="Choose Xtream Codes to sign in.";status.Text="Signed out";
   });
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("Try Dinbox TV (Android)",null,(s,e)=>{
     Program.Save("mode",null);
     try{System.Diagnostics.Process.Start(Application.ExecutablePath,"--tv");Close();}
     catch{status.Text="Could not start Dinbox TV.";}
   });
   menu.Closed+=(s,e)=>BeginInvoke(new Action(()=>menu.Dispose()));
   menu.Show(Cursor.Position);
 }
 void Full(){
   full=!full;side.Visible=bar.Visible=status.Visible=!full;
   if(full){previous=WindowState;WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;WindowState=FormWindowState.Maximized;}
   else{FormBorderStyle=FormBorderStyle.Sizable;WindowState=previous;}
 }
 Player(){
   Text="Dinbox Live   /   Windows";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   Font=new Font("Segoe UI",11);StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1140,690);MinimumSize=new Size(960,630);
   BackColor=ink;ForeColor=Color.White;KeyPreview=true;
   Controls.Add(video);Controls.Add(status);Controls.Add(bar);Controls.Add(side);video.Controls.Add(welcome);
   side.Controls.Add(channels);
   side.Controls.Add(new Label{Text="",Dock=DockStyle.Top,Height=16});
   LiveControls();side.Controls.Add(search);side.Controls.Add(groups);groups.SelectedIndexChanged+=(s,e)=>Filter();
   side.Controls.Add(new Label{Text="Search channels",Dock=DockStyle.Top,Height=44,TextAlign=ContentAlignment.MiddleLeft});
   foreach(var b in new[]{ButtonFor("More options",220,More),ButtonFor("★   Toggle favourite",220,ToggleStar),ButtonFor("Programme guide",220,Guide),ButtonFor("Xtream Codes",220,SignIn)}){
     if(b.Text=="Xtream Codes"){b.BackColor=accent;b.ForeColor=ink;} b.Dock=DockStyle.Top;side.Controls.Add(b);
     side.Controls.Add(new Label{Dock=DockStyle.Top,Height=6});
   }
   side.Controls.Add(new Label{Text="DINBOX   /   LIVE",Font=new Font("Segoe UI",16,FontStyle.Bold),ForeColor=accent,Dock=DockStyle.Top,Height=62,TextAlign=ContentAlignment.MiddleLeft});
   bar.Controls.Add(ButtonFor("Play",70,Play));bar.Controls.Add(ButtonFor("Pause / resume",138,()=>libvlc_media_player_pause(player)));
   bar.Controls.Add(ButtonFor("Stop",68,Stop));bar.Controls.Add(volume);bar.Controls.Add(ButtonFor("Full screen",115,Full));
   search.TextChanged+=(s,e)=>Filter();channels.DoubleClick+=(s,e)=>Play();
   video.DoubleClick+=(s,e)=>Full();volume.ValueChanged+=(s,e)=>libvlc_audio_set_volume(player,volume.Value);
   KeyDown+=(s,e)=>{
     if(e.KeyCode==Keys.F11||full&&e.KeyCode==Keys.Escape)Full();
     else if(e.KeyCode==Keys.Enter&&(channels.Focused||search.Focused))Play();
     else if(e.KeyCode==Keys.Space&&!search.Focused)libvlc_media_player_pause(player);
     else return;e.SuppressKeyPress=true;
   };
   string dir=Embedded.VlcFolder();
   if(LoadLibraryEx(Path.Combine(dir,lib),IntPtr.Zero,0x1100)==IntPtr.Zero)throw new Exception("VLC runtime unavailable.");
   instance=libvlc_new(0,IntPtr.Zero);if(instance==IntPtr.Zero)throw new Exception();
   player=libvlc_media_player_new(instance);if(player==IntPtr.Zero)throw new Exception();
   libvlc_media_player_set_hwnd(player,video.Handle);libvlc_video_set_mouse_input(player,0);libvlc_video_set_key_input(player,0);
   status.Text="Windows player";
   var timer=new Timer{Interval=600};timer.Tick+=(s,e)=>{
     if(!welcome.Visible && libvlc_media_player_get_state(player)==7){Stop();status.Text="Playback failed. Check the stream address or format.";}
   };timer.Start();
   FormClosing+=(s,e)=>{timer.Dispose();Stop();libvlc_media_player_release(player);libvlc_release(instance);};
 }
 // Called by Program (Program.cs) for Dinbox Live; note is shown in the status bar, e.g. after a fallback.
 internal static int Run(string[] args,string note){
   bool simulate=args.Length==2&&args[0]=="--test-provider";
   bool xc=args.Length==2&&args[0]=="--test-xtream";
   bool test=xc||simulate||args.Length==2&&args[0]=="--test";
   try{
     var p=new Player();if(args.Length==1&&args[0]=="--xtream")p.Shown+=(s,e)=>p.SignIn();int result=test?1:0;
     if(note!=null)p.Shown+=(s,e)=>p.status.Text=note;
     if(!test&&args.Length==0)p.Shown+=(s,e)=>p.RestoreLogin();
     if(test)p.Shown+=async (s,e)=>{
       try{
         if(xc){
           if(new Uri(args[1]).Host!="127.0.0.1")return;
           try{await Xtream(args[1],"invalid","fake","auto");return;}catch(XtreamError ex){if(!ex.Message.StartsWith("Sign-in failed"))return;}
           var live=await Xtream(args[1]+"/player_api.php","demo","abc+123","auto");
           if(live.Count!=2||live[0].group!="News")return;
           if(ReadLogin(Seal(new[]{"demo","sample"}))[1]!="sample")return;
           var schedule=Schedule(await GetXtream<Dictionary<string,object>>(live[0].guide),live[0]);
           if(schedule.Count!=2||schedule[0].title!="Test title"||!schedule[0].replay||schedule[1].replay||!Replay(live[0],schedule[0]).link.EndsWith("/30/2025-01-01:08-00/7.ts"))return;
           p.SetList(live,null);
           p.stars.Add(live[0].key);p.favOnly.Checked=true;if(p.channels.Items.Count!=1)return;
           p.favOnly.Checked=false;p.groups.SelectedItem="News";
           if(p.channels.Items.Count!=1)return;
         }else if(simulate){
           var endpoint=new Uri(args[1]);
           if(endpoint.Scheme!="http"||endpoint.Host!="127.0.0.1")return;
           var source=new Service{root=endpoint.GetLeftPart(UriPartial.Authority),client="42"};
           var list=await source.Login("sample","123","test +&?");
           if(list.Count!=2 || list[0].id!="7")return;
           p.SetList(list,source);
         }else p.SetList(Parse("#EXTM3U\n#EXTINF:-1,Video test\n"+args[1]+"\n#EXTINF:-1,Other\nhttps://example.invalid/test"),null);
         p.search.Text="video";if(p.channels.Items.Count!=1)return;
         p.Play();
         for(int i=0;i<60;i++){
           await Task.Delay(200);
           if(libvlc_media_player_has_vout(p.player)>0&&libvlc_media_player_get_time(p.player)>500){
             p.Full();p.Full();result=0;break;
           }
         }
       }catch{result=3;}finally{p.Close();}
     };
     Application.Run(p);return result;
   }catch(Exception e){if(!test)MessageBox.Show("The VLC player in "+Embedded.VlcFolder()+" could not start. "+e.Message,"Dinbox Live");return 2;}
 }
}
