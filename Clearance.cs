// Dinbox for Windows: passes Cloudflare's check again in the background.
//
// The portal sits behind Cloudflare, which clears a browser for 30 minutes after its check ("Verify you are
// human", which passes by itself in a few seconds). When the 30 minutes run out, Cloudflare answers the
// portal's calls to its server with HTTP 403 and its check page, and the portal shows "The authorization key
// has expired and needs to be refreshed" and stops saving where you are in a film.
// The page (shim.js) holds such a call and asks for this: a second browser view of the same profile, kept behind
// the portal, opens a harmless address of the portal's server; Cloudflare checks that view and clears the
// profile again (both views share its cookies), and the page sends its call again. The portal never sees the
// 403. If Cloudflare wants a click, the view comes to the front until the check passes.
using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

sealed class Clearance:IDisposable{
 readonly MainForm form;
 readonly CoreWebView2Environment env;
 readonly Timer timer=new Timer{Interval=500};
 WebView2 view;
 bool busy,shown;
 DateTime started;
 int renewals;

 internal Clearance(MainForm form,CoreWebView2Environment env){
   this.form=form;
   this.env=env;
   timer.Tick+=delegate{Tick();};
 }

 internal bool Busy{get{return busy;}}

 internal async void Renew(string url){
   if(busy)return;
   busy=true;
   shown=false;
   started=DateTime.UtcNow;
   renewals++;
   Program.Log("Cloudflare's clearance ran out: checking again in the background ("+Program.SafeUrl(url)+")");
   try{
     if(view==null){
       view=new WebView2{DefaultBackgroundColor=Color.Black};
       form.Controls.Add(view);
       view.SendToBack();   // behind the portal, but not hidden: a hidden view's scripts are slowed down
       view.Bounds=new Rectangle(0,0,Math.Max(400,form.ClientSize.Width/2),Math.Max(300,form.ClientSize.Height/2));
       await view.EnsureCoreWebView2Async(env);
       var s=view.CoreWebView2.Settings;
       s.AreDevToolsEnabled=Program.Opt.Debug;
       s.AreDefaultContextMenusEnabled=false;
       s.IsStatusBarEnabled=false;
       s.AreHostObjectsAllowed=false;
       s.IsWebMessageEnabled=false;
       s.IsGeneralAutofillEnabled=false;
       s.IsPasswordAutosaveEnabled=false;
       s.IsZoomControlEnabled=false;
       view.CoreWebView2.NavigationCompleted+=OnCompleted;
       view.CoreWebView2.NewWindowRequested+=(o,e)=>{e.Handled=true;};
       view.CoreWebView2.IsMuted=true;
     }
     timer.Start();
     view.CoreWebView2.Navigate(url);
   }catch(Exception e){
     Program.Log("Cloudflare check: "+e.Message);
     Done(false);
   }
 }

 void OnCompleted(object sender,CoreWebView2NavigationCompletedEventArgs e){
   if(!busy)return;
   string at=view.CoreWebView2.Source??"";
   bool cloudflare=at.Contains("/cdn-cgi/");
   Program.Log("Cloudflare check: HTTP "+e.HttpStatusCode+(cloudflare?" (Cloudflare's page)":e.HttpStatusCode>=400?" (the check page; it passes by itself)":""));
   if(e.HttpStatusCode>=200&&e.HttpStatusCode<400&&!cloudflare)Done(true);
 }

 void Tick(){
   if(!busy){timer.Stop();return;}
   double s=(DateTime.UtcNow-started).TotalSeconds;
   if(!shown&&s>=10)Show();
   else if(shown)Place();
   if(s>=120)Done(false);
 }

 // Cloudflare wants a click ("Verify you are human"): its page in front of the portal until it passes.
 void Show(){
   shown=true;
   Program.Log("Cloudflare's check didn't pass by itself: showing it");
   Place();
   view.BringToFront();
   view.Focus();
 }
 void Place(){
   var c=form.ClientSize;
   int w=Math.Min(c.Width,Math.Max(480,c.Width/2)),h=Math.Min(c.Height,Math.Max(420,c.Height*2/3));
   var b=new Rectangle((c.Width-w)/2,(c.Height-h)/2,w,h);
   if(view.Bounds!=b)view.Bounds=b;
 }

 void Done(bool ok){
   if(!busy)return;
   busy=false;
   timer.Stop();
   Program.Log(ok?"Cloudflare cleared Dinbox again after "+(int)(DateTime.UtcNow-started).TotalSeconds+" s":"Cloudflare's check didn't pass within 2 minutes");
   if(view!=null){
     view.SendToBack();
     try{view.CoreWebView2.Navigate("about:blank");}catch(Exception){}
   }
   form.ClearanceDone(ok);
 }

 public void Dispose(){
   timer.Dispose();
   if(view!=null)view.Dispose();
 }
}
