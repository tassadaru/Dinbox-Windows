using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

// Dinbox's memory every 15 seconds in memory.csv (in the DinboxWindows folder), to see whether anything keeps
// growing while a channel or film plays: Dinbox.exe itself (VLC runs inside it), each WebView2 process by kind,
// the portal page's JavaScript heap and DOM, and what the player is doing.
sealed class MemoryLog : IDisposable {
 internal static readonly string FilePath=Path.Combine(Program.DataDir,"memory.csv");
 const string Header="time,dinbox_private_mb,dinbox_workingset_mb,dinbox_dotnet_mb,dinbox_handles,dinbox_threads,"+
   "browser_mb,renderers_mb,renderers,gpu_mb,other_mb,webview2_total_mb,page_js_mb,page_dom_nodes,page_listeners,"+
   "player,position_s,buffered_s,buffered_ahead_s,vlc_frames,video_fps,screen_hz,decoded_frames,dropped_frames,late_frames,frame_holds,uneven_frames,smooth_motion";
 const double MB=1024*1024;
 readonly MainForm form;
 readonly CoreWebView2Environment env;
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=3000};   // first row soon, then every 15 s
 readonly JavaScriptSerializer json=new JavaScriptSerializer();
 Dictionary<string,object> player;   // the page's last answer
 bool busy;

 internal MemoryLog(MainForm form,CoreWebView2Environment env){
   this.form=form;
   this.env=env;
   timer.Tick+=delegate{timer.Interval=15000;Sample();};
   timer.Start();
 }

 internal void PlayerState(Dictionary<string,object> m){player=m;}

 static string F(double v){return v.ToString("0.0",CultureInfo.InvariantCulture);}
 static double ProcessMb(int pid){
   try{using(var p=Process.GetProcessById(pid))return p.PrivateMemorySize64/MB;}
   catch(Exception){return 0;}
 }
 string P(string key){
   object v;
   var m=player;
   if(m==null||!m.TryGetValue(key,out v)||v==null)return "";
   return Convert.ToString(v,CultureInfo.InvariantCulture).Replace(",",";");
 }

 async void Sample(){
   if(busy)return;
   busy=true;
   try{
     double priv,ws,dotnet;
     int handles,threads;
     using(var me=Process.GetCurrentProcess()){
       priv=me.PrivateMemorySize64/MB;
       ws=me.WorkingSet64/MB;
       handles=me.HandleCount;
       threads=me.Threads.Count;
     }
     dotnet=GC.GetTotalMemory(false)/MB;
     double browser=0,renderers=0,gpu=0,other=0;
     int renderCount=0;
     try{
       foreach(var info in env.GetProcessInfos()){
         double mb=ProcessMb(info.ProcessId);
         if(info.Kind==CoreWebView2ProcessKind.Browser)browser+=mb;
         else if(info.Kind==CoreWebView2ProcessKind.Renderer){renderers+=mb;renderCount++;}
         else if(info.Kind==CoreWebView2ProcessKind.Gpu)gpu+=mb;
         else other+=mb;
       }
     }catch(Exception){}
     string js="",nodes="",listeners="";
     // Only on the portal's own page (the one shim.js runs in), never on a site's check page.
     if(form.Core!=null&&form.Bridge!=null&&form.Bridge.PageReady){
       try{
         var heap=json.Deserialize<Dictionary<string,object>>(await form.Core.CallDevToolsProtocolMethodAsync("Runtime.getHeapUsage","{}"));
         js=F(Convert.ToDouble(heap["usedSize"],CultureInfo.InvariantCulture)/MB);
       }catch(Exception){}
       try{
         var dom=json.Deserialize<Dictionary<string,object>>(await form.Core.CallDevToolsProtocolMethodAsync("Memory.getDOMCounters","{}"));
         nodes=Convert.ToString(dom["nodes"],CultureInfo.InvariantCulture);
         listeners=Convert.ToString(dom["jsEventListeners"],CultureInfo.InvariantCulture);
       }catch(Exception){}
     }
     string row=string.Join(",",new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),F(priv),F(ws),F(dotnet),handles.ToString(),threads.ToString(),
       F(browser),F(renderers),renderCount.ToString(),F(gpu),F(other),F(browser+renderers+gpu+other),js,nodes,listeners,
       P("engine"),P("pos"),P("buf"),P("ahead"),P("frames"),P("fps"),P("hz"),P("decoded"),P("dropped"),P("late"),P("holds"),P("uneven"),P("smooth")});
     Write(row);
     player=null;
     if(form.Bridge!=null)form.Bridge.Post(new Dictionary<string,object>{{"t","memory"}});   // for the next row
   }catch(Exception e){Program.Log("memory log: "+e.Message);}
   finally{busy=false;}
 }

 static void Write(string row){
   try{
     var info=new FileInfo(FilePath);
     bool newColumns=false;
     if(info.Exists)using(var r=new StreamReader(FilePath))newColumns=r.ReadLine()!=Header;   // written by an older Dinbox
     if(info.Exists&&(info.Length>1024*1024||newColumns)){
       File.Copy(FilePath,Path.Combine(Program.DataDir,"memory.old.csv"),true);
       File.Delete(FilePath);
       info.Refresh();
     }
     File.AppendAllText(FilePath,(info.Exists?"":Header+"\r\n")+row+"\r\n",new UTF8Encoding(false));
   }catch(Exception){}
 }

 public void Dispose(){timer.Dispose();}
}
