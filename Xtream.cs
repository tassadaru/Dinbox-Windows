using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Row=System.Collections.Generic.Dictionary<string,object>;

partial class Player {
 readonly ComboBox groups=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,Visible=false};
 class XtreamError:Exception{public XtreamError(string text):base(text){}}
 static string Field(Row row,string key){
   object value;
   return row.TryGetValue(key,out value)?Convert.ToString(value):"";
 }
 static string Server(string address){
   Uri u;
   if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out u)||!Network(address.Trim())||
      u.UserInfo+u.Query+u.Fragment!=""||u.Host==""||u.Port==0)
     throw new XtreamError("Enter the provider’s server URL with http:// or https:// and the port if supplied.");
   string root=u.AbsoluteUri.TrimEnd('/');
   if(root.EndsWith("/player_api.php",StringComparison.OrdinalIgnoreCase))root=root.Substring(0,root.LastIndexOf('/'));
   return root;
 }
 static async Task<T> GetXtream<T>(string url){
   using(var response=await http.GetAsync(url)){
     if((int)response.StatusCode==401||(int)response.StatusCode==403)
       throw new XtreamError("Access denied. Check your Xtream account and server.");
     if(!response.IsSuccessStatusCode)throw new XtreamError("Server returned HTTP "+(int)response.StatusCode+". Check the exact server address and port.");
     var body=await response.Content.ReadAsStringAsync();
     return await Task.Run(()=>new JavaScriptSerializer{MaxJsonLength=33554432}.Deserialize<T>(body.TrimStart('\uFEFF')));
   }
 }
 static async Task<List<Channel>> Xtream(string address,string user,string password,string format){
   string root=Server(address);
   string api=root+"/player_api.php?username="+Escape(user)+"&password="+Escape(password);
   var data=await GetXtream<Row>(api);
   object info;
   if(data==null||!data.TryGetValue("user_info",out info)||!(info is Row))
     throw new XtreamError("No Xtream account information returned. Check the server URL.");
   var account=(Row)info;
   var auth=Field(account,"auth").ToLowerInvariant();
   if(auth!="1"&&auth!="true")throw new XtreamError("Sign-in failed. Check the Xtream username and password.");
   var state=Field(account,"status").ToLowerInvariant();
   if(state!=""&&state!="active")throw new XtreamError("The provider reports an inactive account.");
   object allowed;
   if(format=="auto"){
     var options=new List<string>();
     if(account.TryGetValue("allowed_output_formats",out allowed)&&allowed is System.Collections.IList)
       options.AddRange(((System.Collections.IList)allowed).Cast<object>().Select(x=>Convert.ToString(x).ToLowerInvariant()));
     format=options.Contains("m3u8")&&!options.Contains("ts")?"m3u8":"ts";
   }
   var names=new Dictionary<string,string>();
   try{
     foreach(var group in await GetXtream<List<Row>>(api+"&action=get_live_categories"))
       names[Field(group,"category_id")]=Field(group,"category_name");
   }catch(Exception){ /* Categories are optional on some servers. */ }
   var rows=await GetXtream<List<Row>>(api+"&action=get_live_streams");
   string prefix=root+"/live/"+Escape(user)+"/"+Escape(password)+"/";
   string accountKey=Hash(root+"|"+user);
   string archive=root+"/timeshift/"+Escape(user)+"/"+Escape(password)+"/";
   var result=new List<Channel>();
   foreach(var row in rows){
     string id=Field(row,"stream_id"),name=Field(row,"name"),group;
     if(id.Length==0||!id.All(c=>c>='0'&&c<='9'))continue;
     if(!names.TryGetValue(Field(row,"category_id"),out group)||string.IsNullOrWhiteSpace(group))group="Other";
     int days;if(Field(row,"tv_archive")!="1"||!int.TryParse(Field(row,"tv_archive_duration"),out days)||days<0||days>365)days=0;
     result.Add(new Channel{days=days,archive=archive,stream=id,guide=api+"&action=get_simple_data_table&stream_id="+id,key=accountKey+"."+id,icon=Field(row,"stream_icon"),name=string.IsNullOrWhiteSpace(name)?"Channel "+id:name,group=group,link=prefix+id+"."+format});
   }
   if(result.Count==0)throw new XtreamError("Signed in, but the account returned no live channels.");
   return result;
 }
 void SignIn(){
   using(var d=new Form{Text="Dinbox Native  •  Xtream Codes",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(500,530),BackColor=navy,ForeColor=Color.White,Font=Font,AutoScaleMode=AutoScaleMode.Dpi}){
     var fields=new List<TextBox>();
     int y=20;
     foreach(string label in new[]{"Server URL including port, e.g. https://tv.example:443","Xtream username","Xtream password"}){
       d.Controls.Add(new Label{Text=label,Left=22,Top=y,Width=455,Height=25});
       var field=new TextBox{Left=22,Top=y+27,Width=452,UseSystemPasswordChar=fields.Count==2,TabIndex=fields.Count};
       fields.Add(field);d.Controls.Add(field);y+=74;
     }
     var format=new ComboBox{Top=y+26,Left=22,Width=452,DropDownStyle=ComboBoxStyle.DropDownList,TabIndex=3};
     format.Items.AddRange(new object[]{"Automatic","MPEG-TS","HLS"});format.SelectedIndex=0;
     d.Controls.Add(new Label{Text="Live stream format",Top=y,Left=22,Width=400});d.Controls.Add(format);
     var note=new Label{Top=y+70,Left=22,Width=452,Height=90,ForeColor=Color.LightSteelBlue,Text="Use only the address supplied by DinBox. Xtream includes login details in request URLs, which the server can log. Saving login is optional and uses Windows account encryption."};
     d.Controls.Add(note);
     var remember=new CheckBox{Text="Save login and sign in automatically on this PC",Left=22,Top=407,Width=455,Height=52};
     d.Controls.Add(remember);
     var submit=ButtonFor("Sign in",154,()=>{});
     submit.BackColor=accent;submit.ForeColor=ink;submit.Location=new Point(320,470);submit.TabIndex=4;d.Controls.Add(submit);d.AcceptButton=submit;
     submit.Click+=async (s,e)=>{
       submit.Enabled=false;
       try{
         string root=Server(fields[0].Text),user=fields[1].Text.Trim(),pass=fields[2].Text;
         if(user==""||pass=="")throw new XtreamError("Enter both your Xtream username and password.");
         if(root.StartsWith("http://")&&MessageBox.Show(d,"HTTP sends your username and password without encryption. Ask DinBox for HTTPS if possible. Continue over HTTP?","Unencrypted connection",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
         foreach(var f in fields)f.Enabled=false;
         format.Enabled=false;note.Text="Signing in and loading live channels…";
         var list=await Xtream(root,user,pass,new[]{"auto","ts","m3u8"}[format.SelectedIndex]);
         if(d.IsDisposed||!d.Visible)return;
         SaveLogin(remember.Checked,root,user,pass,new[]{"auto","ts","m3u8"}[format.SelectedIndex]);SetList(list,null);d.DialogResult=DialogResult.OK;
       }catch(XtreamError ex){if(!d.IsDisposed)note.Text=ex.Message;}
       catch(Exception){if(!d.IsDisposed)note.Text="Could not load Xtream data. Check the address, port and connection.";}
       finally{if(!d.IsDisposed){submit.Enabled=format.Enabled=true;foreach(var f in fields)f.Enabled=true;}}
     };
     d.ShowDialog(this);
   }
 }
}

