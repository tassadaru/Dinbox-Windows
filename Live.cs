using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Row=System.Collections.Generic.Dictionary<string,object>;

partial class Player {
 static string dataDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DinboxLive");
 static string loginFile=Path.Combine(dataDir,"account.bin"),starsFile=Path.Combine(dataDir,"stars.txt");
 static string Hash(string s){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));}
 static byte[] Seal(string[] fields){return ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(fields)),null,DataProtectionScope.CurrentUser);}
 static string[] ReadLogin(byte[] data){return new JavaScriptSerializer().Deserialize<string[]>(Encoding.UTF8.GetString(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser)));}
 void SaveLogin(bool save,params string[] values){
   try{
     if(save){Directory.CreateDirectory(dataDir);File.WriteAllBytes(loginFile,Seal(values));}
     else if(File.Exists(loginFile))File.Delete(loginFile);
   }catch{MessageBox.Show("Could not update the saved account. Check the DinboxLive folder in Local AppData.");}
 }
 async void RestoreLogin(){
   if(!File.Exists(loginFile))return;
   int n=++generation;status.Text="Signing in…";
   try{
     var v=ReadLogin(File.ReadAllBytes(loginFile));
     var list=await Xtream(v[0],v[1],v[2],v[3]);
     if(generation==n)SetList(list,null);
   }catch{if(generation==n)status.Text="Automatic sign-in failed. Choose Xtream Codes to reconnect.";}
 }
 HashSet<string> stars=new HashSet<string>();
 CheckBox favOnly=new CheckBox{Text="Favourites only",Dock=DockStyle.Top,Height=36};
 PictureBox logo=new PictureBox{Dock=DockStyle.Right,Width=78,SizeMode=PictureBoxSizeMode.Zoom,Padding=new Padding(4)};
 int logoVersion;
 async void LoadLogo(Channel c){
   int n=++logoVersion;
   var old=logo.Image;logo.Image=null;if(old!=null)old.Dispose();
   Uri u;
   if(c==null||!Network(c.icon)||!Uri.TryCreate(c.icon,UriKind.Absolute,out u)||u.UserInfo!=""||u.Host!=new Uri(c.link).Host||u.Scheme!=new Uri(c.link).Scheme)return;
   try{
     using(var response=await http.GetAsync(u,System.Net.Http.HttpCompletionOption.ResponseHeadersRead)){
       response.EnsureSuccessStatusCode();
       await response.Content.LoadIntoBufferAsync(1048576);
       if(n!=logoVersion||IsDisposed)return;
       using(var stream=await response.Content.ReadAsStreamAsync())
       using(var img=Image.FromStream(stream))logo.Image=new Bitmap(img,68,42);
     }
   }catch{}
 }
 void ToggleStar(){
   var c=channels.SelectedItem as Channel;if(c==null||c.key==null)return;
   if(!stars.Remove(c.key))stars.Add(c.key);
   try{Directory.CreateDirectory(dataDir);File.WriteAllLines(starsFile,stars);}
   catch{status.Text="Could not save favourites.";}
   if(favOnly.Checked)Filter();else channels.Refresh();
 }
 void LiveControls(){
   try{if(File.Exists(starsFile))stars.UnionWith(File.ReadAllLines(starsFile));}catch{}
   side.Controls.Add(favOnly);favOnly.CheckedChanged+=(s,e)=>Filter();
   channels.DrawMode=DrawMode.OwnerDrawFixed;channels.ItemHeight=36;
   channels.DrawItem+=(s,e)=>{
     if(e.Index<0||e.Index>=channels.Items.Count)return;
     var c=(Channel)channels.Items[e.Index];var r=e.Bounds;
     using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(40,65,95):navy))e.Graphics.FillRectangle(brush,r);
     if(stars.Contains(c.key))TextRenderer.DrawText(e.Graphics,"★",Font,new Point(r.Left+2,r.Top+7),accent);
     TextRenderer.DrawText(e.Graphics,c.name,Font,new Rectangle(r.Left+26,r.Top,r.Width-28,r.Height),Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   };
   status.Controls.Add(logo);status.Padding=new Padding(14,0,86,0);
 }
 class ShowItem {
   public DateTime from,to;
   public string title,stamp;
   public bool replay;
   public override string ToString(){return from.ToString("ddd dd MMM   HH:mm")+"     "+(replay?"↺  ":"")+title;}
 }
 static DateTime DateOf(Row r,string field){
   long epoch;
   if(long.TryParse(Field(r,field+"_timestamp"),out epoch)&&epoch>0&&epoch<253402300799)
     return DateTimeOffset.FromUnixTimeSeconds(epoch).LocalDateTime;
   DateTime t;return DateTime.TryParse(Field(r,field),out t)?t:DateTime.MinValue;
 }
 static string ReadTitle(string s){
   try{string title=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(s));if(title.Length>0&&!title.Any(char.IsControl))return title;}catch{}
   return s;
 }
 static List<ShowItem> Schedule(Row data,Channel c){
   var result=new List<ShowItem>();object rows;
   if(!data.TryGetValue("epg_listings",out rows)||!(rows is System.Collections.IList))return result;
   foreach(Row r in (System.Collections.IList)rows){
     DateTime start=DateOf(r,"start"),end=DateOf(r,"end"),server;
     if(start==DateTime.MinValue||end<=start)continue;
     if(!DateTime.TryParse(Field(r,"start"),out server))server=start;
     bool archive=Field(r,"has_archive")=="1"||(!r.ContainsKey("has_archive")&&c.days>0&&start>DateTime.Now.AddDays(-c.days));
     result.Add(new ShowItem{from=start,to=end,title=ReadTitle(Field(r,"title")),stamp=server.ToString("yyyy-MM-dd:HH-mm",System.Globalization.CultureInfo.InvariantCulture),replay=archive&&end<=DateTime.Now});
   }
   return result.OrderBy(x=>x.from).ToList();
 }
 static Channel Replay(Channel c,ShowItem show){
   if(!show.replay)throw new InvalidOperationException();
   return new Channel{name="Replay   •   "+show.title,link=c.archive+Math.Ceiling((show.to-show.from).TotalMinutes)+"/"+show.stamp+"/"+c.stream+".ts",icon=c.icon};
 }
 async void Guide(){
   var c=channels.SelectedItem as Channel;
   if(c==null||c.guide==null){status.Text="Select an Xtream channel to view its guide.";return;}
   int n=generation;status.Text="Loading guide for "+c.name+"…";
   try{
     var shows=Schedule(await GetXtream<Row>(c.guide),c);
     if(n!=generation)return;
     if(shows.Count==0){status.Text="No programme times supplied for "+c.name;return;}
     status.Text="Guide   •   "+c.name;
     using(var d=new Form{Text=c.name+"   /   Programme guide",StartPosition=FormStartPosition.CenterParent,BackColor=navy,ForeColor=Color.White,Font=Font,ClientSize=new Size(750,500)}){
       var list=new ListBox{Dock=DockStyle.Fill,BackColor=ink,ForeColor=Color.White,IntegralHeight=false,HorizontalScrollbar=true,BorderStyle=BorderStyle.None};
       var watch=ButtonFor("Watch catch-up",200,()=>d.DialogResult=DialogResult.OK);
       watch.Dock=DockStyle.Bottom;watch.Height=48;
       list.SelectedIndexChanged+=(s,e)=>{watch.Enabled=list.SelectedItem!=null&&((ShowItem)list.SelectedItem).replay;watch.Text=watch.Enabled?"Watch catch-up":"Catch-up unavailable for this programme";};
       list.Items.AddRange(shows.ToArray());int i=shows.FindIndex(x=>x.to>DateTime.Now);list.SelectedIndex=i<0?shows.Count-1:i;
       d.Controls.Add(list);d.Controls.Add(watch);
       d.Controls.Add(new Label{Text="   Local time     /     ↺   Available for catch-up",Dock=DockStyle.Top,Height=54,TextAlign=ContentAlignment.MiddleLeft,ForeColor=accent});
       if(d.ShowDialog(this)==DialogResult.OK)PlayChannel(Replay(c,(ShowItem)list.SelectedItem));
     }
   }catch{if(n==generation)status.Text="Guide unavailable for this channel.";}
 }
}

