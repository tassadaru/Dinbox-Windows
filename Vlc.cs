using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Web.WebView2.Core;

// VLC, for the streams the browser can't play and for users who choose it. libVLC decodes each picture into
// memory shared with the page (a WebView2 shared buffer); shim.js draws it on a <canvas> under the portal,
// so the portal's menus stay on top of the video just like on the Android box.
sealed class Vlc : IDisposable {
 const string lib="libvlc.dll";
 const CallingConvention C=CallingConvention.Cdecl;
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_new(int argc,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPStr)] string[] argv);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_release(IntPtr instance);
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_errmsg();
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_media_new_location(IntPtr instance,byte[] mrl);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_add_option(IntPtr media,byte[] option);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_release(IntPtr media);
 [DllImport(lib,CallingConvention=C)] static extern uint libvlc_media_tracks_get(IntPtr media,out IntPtr tracks);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_tracks_release(IntPtr tracks,uint count);
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_media_player_new(IntPtr instance);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_player_release(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_player_set_media(IntPtr player,IntPtr media);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_media_player_play(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_player_stop(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_player_set_pause(IntPtr player,int pause);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_media_player_get_state(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern long libvlc_media_player_get_time(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_media_player_set_time(IntPtr player,long ms);
 [DllImport(lib,CallingConvention=C)] static extern long libvlc_media_player_get_length(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_audio_set_volume(IntPtr player,int volume);
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_audio_get_track_description(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_audio_get_track(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_audio_set_track(IntPtr player,int id);
 [DllImport(lib,CallingConvention=C)] static extern IntPtr libvlc_video_get_spu_description(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_video_get_spu(IntPtr player);
 [DllImport(lib,CallingConvention=C)] static extern int libvlc_video_set_spu(IntPtr player,int id);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_track_description_list_release(IntPtr list);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_video_set_callbacks(IntPtr player,LockCb lockCb,UnlockCb unlockCb,DisplayCb displayCb,IntPtr opaque);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_video_set_format_callbacks(IntPtr player,FormatCb setup,CleanupCb cleanup);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_log_set(IntPtr instance,LogCb cb,IntPtr data);
 [DllImport(lib,CallingConvention=C)] static extern void libvlc_log_get_context(IntPtr ctx,out IntPtr module,out IntPtr file,out uint line);

 [UnmanagedFunctionPointer(C)] delegate IntPtr LockCb(IntPtr opaque,IntPtr planes);
 [UnmanagedFunctionPointer(C)] delegate void UnlockCb(IntPtr opaque,IntPtr picture,IntPtr planes);
 [UnmanagedFunctionPointer(C)] delegate void DisplayCb(IntPtr opaque,IntPtr picture);
 [UnmanagedFunctionPointer(C)] delegate uint FormatCb(ref IntPtr opaque,IntPtr chroma,ref uint width,ref uint height,IntPtr pitches,IntPtr lines);
 [UnmanagedFunctionPointer(C)] delegate void CleanupCb(IntPtr opaque);
 [UnmanagedFunctionPointer(C)] delegate void LogCb(IntPtr data,int level,IntPtr ctx,IntPtr fmt,IntPtr args);

 // libVLC states
 const int Playing=3,Stopped=5,Ended=6,Error=7;
 const int Slots=3;

 class Frames {internal CoreWebView2SharedBuffer Shared;internal IntPtr Ptr;internal int Bytes,Id;}

 readonly MainForm ui;
 readonly CoreWebView2Environment env;
 readonly Action<string,int,Dictionary<string,object>> events;
 readonly IntPtr instance,player;
 readonly LockCb lockCb;readonly UnlockCb unlockCb;readonly DisplayCb displayCb;readonly FormatCb formatCb;readonly CleanupCb cleanupCb;readonly LogCb logCb;   // kept alive for libVLC
 readonly HashSet<string> vlcSaid=new HashSet<string>();
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=250};
 readonly object sync=new object();
 readonly List<Frames> retired=new List<Frames>();
 readonly int maxW,maxH;
 IntPtr media,scratch;
 int scratchBytes,formatId,nextSlot,gen,loadTick,startTick,volume,ticks,tracksReported,posting;
 double shape;
 long pendingFrame;
 Frames current;
 bool active,started,ended,volumeSet;
 volatile bool firstFrame;

 static void Log(string s){Program.Log(s);}

 internal Vlc(MainForm ui,CoreWebView2Environment env,string folder,Action<string,int,Dictionary<string,object>> events){
   this.ui=ui;
   this.env=env;
   this.events=events;
   string path=Path.Combine(folder,lib);
   if(!File.Exists(path))throw new FileNotFoundException("libvlc.dll isn't in "+folder);
   if(LoadLibraryEx(path,IntPtr.Zero,0x1100)==IntPtr.Zero)throw new Exception("libvlc.dll didn't load (Windows error "+Marshal.GetLastWin32Error()+")");
   // Decoding on the graphics card when it can (Direct3D 11, else DXVA2), the picture copied back for the page.
   var args=new[]{"--ignore-config","--no-video-title-show","--no-snapshot-preview","--no-stats","--no-osd","--no-sub-autodetect-file","--avcodec-hw=any"};
   if(Ipv4Proxy.Wanted)args=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(args,new[]{"--ipv4"}));   // over IPv4 only, like the rest (Ipv4Proxy.cs)
   instance=libvlc_new(args.Length,args);
   if(instance==IntPtr.Zero){Program.Log("VLC refused its options ("+string.Join(" ",args)+"): starting it with none");instance=libvlc_new(0,null);}
   if(instance==IntPtr.Zero)throw new Exception("libVLC didn't start");
   logCb=OnVlcLog;
   libvlc_log_set(instance,logCb,IntPtr.Zero);
   player=libvlc_media_player_new(instance);
   lockCb=OnLock;unlockCb=OnUnlock;displayCb=OnDisplay;formatCb=OnFormat;cleanupCb=OnCleanup;
   libvlc_video_set_format_callbacks(player,formatCb,cleanupCb);
   libvlc_video_set_callbacks(player,lockCb,unlockCb,displayCb,IntPtr.Zero);
   int h;
   maxH=int.TryParse(Program.Setting("vlc.maxheight"),out h)&&h>=144?h:1080;
   maxW=maxH*16/9;
   timer.Tick+=Poll;
   Log("VLC ready from "+folder);
 }

 static byte[] Utf8(string s){return Encoding.UTF8.GetBytes((s??"")+"\0");}
 static string Utf8(IntPtr p){
   if(p==IntPtr.Zero)return null;
   int n=0;
   while(Marshal.ReadByte(p,n)!=0)n++;
   var b=new byte[n];
   Marshal.Copy(p,b,0,n);
   return Encoding.UTF8.GetString(b);
 }

 void Event(string e,params object[] pairs){
   var more=new Dictionary<string,object>();
   for(int i=0;i+1<pairs.Length;i+=2)more[(string)pairs[i]]=pairs[i+1];
   events(e,gen,more);
 }

 internal void Load(string url,int gen,int volume,string userAgent){
   Stop();
   this.gen=gen;
   this.volume=volume;
   loadTick=Environment.TickCount;
   started=ended=volumeSet=false;
   firstFrame=false;
   ticks=tracksReported=0;
   shape=0;
   reportedFps=0;
   media=libvlc_media_new_location(instance,Utf8(url));
   if(media==IntPtr.Zero){Event("error","msg","VLC can't open this address");return;}
   foreach(var o in new[]{":network-caching=1500",":http-reconnect",":http-user-agent="+userAgent})
     libvlc_media_add_option(media,Utf8(o));
   libvlc_media_player_set_media(player,media);
   libvlc_audio_set_volume(player,volume);
   if(libvlc_media_player_play(player)!=0){Event("error","msg","VLC couldn't play: "+(Utf8(libvlc_errmsg())??"unknown error"));return;}
   active=true;
   timer.Start();
   Log("VLC: playing "+Program.SafeUrl(url));
 }

 internal void Stop(){
   timer.Stop();
   bool was=active||media!=IntPtr.Zero;
   active=false;
   if(was)libvlc_media_player_stop(player);   // returns once VLC has let go of the pictures
   if(media!=IntPtr.Zero){libvlc_media_release(media);media=IntPtr.Zero;}
   lock(sync){
     if(current!=null){retired.Add(current);current=null;}
     formatId++;
   }
   DisposeRetired();
 }

 void DisposeRetired(){
   List<Frames> old;
   lock(sync){old=new List<Frames>(retired);retired.Clear();}
   foreach(var f in old)try{f.Shared.Dispose();}catch(Exception){}
 }

 void Fail(string message){
   Log("VLC: "+message);
   Event("error","msg",message);
   Stop();
 }

 void Poll(object sender,EventArgs e){
   if(!active)return;
   int state=libvlc_media_player_get_state(player);
   long length=Math.Max(0,libvlc_media_player_get_length(player));
   int age=Environment.TickCount-loadTick;
   if(!volumeSet&&state==Playing){libvlc_audio_set_volume(player,volume);volumeSet=true;}   // VLC 3 forgets it until audio starts
   if(shape==0||ticks%8==0)ReportShape();
   if(!started){
     if(firstFrame||(state==Playing&&age>4000)){   // a picture, or sound only (radio)
       started=true;
       startTick=Environment.TickCount;
       Log("VLC: started after "+age+" ms"+(firstFrame?"":" (no picture yet)"));
       Event("start","len",length);
     }else if(state==Error||state==Ended||(state==Stopped&&age>1000))Fail("VLC couldn't play this stream"+Reason());
     else if(age>25000)Fail("VLC: nothing after 25 s"+Reason());
     return;
   }
   if(state==Ended){if(!ended){ended=true;Log("VLC: ended");Event("end");}return;}
   if(state==Error){Fail("VLC lost the stream"+Reason());return;}
   if(++ticks%2==0)Event("pos","ms",Math.Max(0,libvlc_media_player_get_time(player)),"len",length);
   int since=Environment.TickCount-startTick;
   if((tracksReported==0&&since>1500)||(tracksReported==1&&since>6000)){tracksReported++;ReportTracks();}
 }

 double reportedFps;
 void ReportShape(){
   uint w,h;
   double sar,fps;
   try{if(!TrackShape(out w,out h,out sar,out fps))return;}catch(Exception){return;}
   if(fps>0&&Math.Abs(fps-reportedFps)>0.01){
     reportedFps=fps;
     Log("VLC: film frame rate "+fps.ToString("0.###",CultureInfo.InvariantCulture)+" fps");
     ui.FilmRate(fps);
   }
   if(sar<0.25||sar>4)sar=1;
   double dar=w*sar/h;
   if(shape>0&&Math.Abs(dar/shape-1)<0.01)return;
   shape=dar;
   Log("VLC: video "+w+"x"+h+", pixel shape "+sar.ToString("0.###",CultureInfo.InvariantCulture)+", shown at "+dar.ToString("0.###",CultureInfo.InvariantCulture)+":1");
   Event("shape","dar",dar);
 }

 static string Reason(){string m=Utf8(libvlc_errmsg());return string.IsNullOrEmpty(m)?"":" ("+m+")";}

 internal void Pause(bool on){if(active){libvlc_media_player_set_pause(player,on?1:0);Event("paused","on",on);}}
 internal void Seek(long ms){if(active)libvlc_media_player_set_time(player,Math.Max(0,ms));}
 internal void SetVolume(int v){volume=v;if(active)libvlc_audio_set_volume(player,v);}
 internal void SetAudio(int id){if(active)libvlc_audio_set_track(player,id);}
 internal void SetSubs(int id){if(active)libvlc_video_set_spu(player,id);}

 internal void ReportTracks(){
   if(!active)return;
   var audio=Tracks(libvlc_audio_get_track_description(player));
   var subs=Tracks(libvlc_video_get_spu_description(player));
   Event("tracks","audio",audio,"audioSel",libvlc_audio_get_track(player),"subs",subs,"subsSel",libvlc_video_get_spu(player));
 }

 static List<Dictionary<string,object>> Tracks(IntPtr list){
   var result=new List<Dictionary<string,object>>();
   for(IntPtr p=list;p!=IntPtr.Zero;p=Marshal.ReadIntPtr(p,2*IntPtr.Size)){   // {int i_id; char *psz_name; next}
     int id=Marshal.ReadInt32(p,0);
     if(id>=0)result.Add(new Dictionary<string,object>{{"id",id},{"name",Utf8(Marshal.ReadIntPtr(p,IntPtr.Size))??("Track "+id)}});
   }
   if(list!=IntPtr.Zero)libvlc_track_description_list_release(list);
   return result;
 }

 // ---- VLC's own log: only what it says about decoding (hardware or not) and errors, each line once.
 void OnVlcLog(IntPtr data,int level,IntPtr ctx,IntPtr fmt,IntPtr args){
   try{
     if(level<2||fmt==IntPtr.Zero)return;   // notices, warnings and errors only
     string template=Utf8(fmt);
     bool decoding=template.IndexOf("hardware",StringComparison.OrdinalIgnoreCase)>=0||template.IndexOf("decoder",StringComparison.OrdinalIgnoreCase)>=0;
     if(!decoding&&level<4)return;
     IntPtr module,file;
     uint line;
     libvlc_log_get_context(ctx,out module,out file,out line);
     string text=(Utf8(module)??"vlc")+": "+Format(template,args);
     lock(vlcSaid){if(vlcSaid.Count>200||!vlcSaid.Add(text))return;}
     Log("VLC says "+text);
   }catch(Exception){}
 }

 // printf-style formatting of a VLC message from its va_list (on 64-bit Windows, a list of 8-byte slots).
 static string Format(string template,IntPtr args){
   var sb=new StringBuilder();
   int slot=0;
   for(int i=0;i<template.Length;i++){
     char c=template[i];
     if(c!='%'){sb.Append(c);continue;}
     if(i+1<template.Length&&template[i+1]=='%'){sb.Append('%');i++;continue;}
     int j=i+1;
     while(j<template.Length&&"-+ #0".IndexOf(template[j])>=0)j++;
     while(j<template.Length&&(char.IsDigit(template[j])||template[j]=='*'||template[j]=='.')){if(template[j]=='*')slot++;j++;}
     while(j<template.Length&&"hlLqjztI0123456789".IndexOf(template[j])>=0)j++;   // sizes, including I64
     if(j>=template.Length)break;
     char conv=template[j];
     IntPtr a=Marshal.ReadIntPtr(args,8*slot++);
     switch(conv){
       case 's':{   // honours a precision such as %4.4s (codec names, not NUL-terminated)
         var pm=System.Text.RegularExpressions.Regex.Match(template.Substring(i,j-i),@"\.(\d+)");
         int max=pm.Success?int.Parse(pm.Groups[1].Value):256;
         if(a==IntPtr.Zero){sb.Append("(null)");break;}
         var bytes=new List<byte>();
         for(int k=0;k<max;k++){byte b=Marshal.ReadByte(a,k);if(b==0)break;bytes.Add(b);}
         sb.Append(Encoding.UTF8.GetString(bytes.ToArray()));
         break;
       }
       case 'd': case 'i': sb.Append(template.Substring(i,j-i).IndexOf('l')>=0||template.Substring(i,j-i).IndexOf("I64")>=0||template.Substring(i,j-i).IndexOf('z')>=0||template.Substring(i,j-i).IndexOf('j')>=0?a.ToInt64().ToString():((int)a.ToInt64()).ToString()); break;
       case 'u': case 'x': case 'X': case 'o': case 'c': case 'p':
         sb.Append(conv=='c'?((char)(a.ToInt64()&0xff)).ToString():conv=='x'||conv=='X'||conv=='p'?"0x"+a.ToInt64().ToString("x"):((ulong)a.ToInt64()).ToString());
         break;
       case 'f': case 'g': case 'e': case 'F': case 'G': case 'E':
         sb.Append(BitConverter.Int64BitsToDouble(a.ToInt64()).ToString("0.###",CultureInfo.InvariantCulture)); break;
       default: sb.Append('?'); break;
     }
     i=j;
   }
   return sb.ToString();
 }

 // ---- picture callbacks (VLC's threads)

 // The video's visible size and sample aspect ratio from VLC's track list (known shortly after the first picture).
 // VLC's picture buffer can include the decoder's padding (1280x736 for 1280x720 H.264) and SD channels have
 // non-square pixels (720x576 shown as 16:9), so the page draws the canvas with this shape.
 bool TrackShape(out uint width,out uint height,out double sar,out double fps){
   width=height=0;
   sar=1;
   fps=0;
   IntPtr m=media,tracks;
   if(m==IntPtr.Zero)return false;
   uint n=libvlc_media_tracks_get(m,out tracks);
   try{
     for(int i=0;i<n;i++){
       IntPtr t=Marshal.ReadIntPtr(tracks,i*IntPtr.Size);
       if(Marshal.ReadInt32(t,12)!=1)continue;   // i_type: video
       IntPtr v=Marshal.ReadIntPtr(t,24);        // libvlc_video_track_t {i_height, i_width, i_sar_num, i_sar_den, ...}
       height=(uint)Marshal.ReadInt32(v,0);
       width=(uint)Marshal.ReadInt32(v,4);
       uint num=(uint)Marshal.ReadInt32(v,8),den=(uint)Marshal.ReadInt32(v,12);
       if(num>0&&den>0)sar=(double)num/den;
       uint rateNum=(uint)Marshal.ReadInt32(v,16),rateDen=(uint)Marshal.ReadInt32(v,20);   // i_frame_rate_num/den
       if(rateNum>0&&rateDen>0)fps=(double)rateNum/rateDen;
       return width>0&&height>0;
     }
   }finally{if(n>0)libvlc_media_tracks_release(tracks,n);}
   return false;
 }

 uint OnFormat(ref IntPtr opaque,IntPtr chroma,ref uint width,ref uint height,IntPtr pitches,IntPtr lines){
   try{
     uint w=width,h=height;
     double dar=h>0?(double)w/h:16.0/9;   // the buffer's own shape; the page shows it with the video's real shape
     int outH=(int)Math.Min(h,(uint)maxH),outW=(int)Math.Round(outH*dar);
     if(outW>maxW){outW=maxW;outH=(int)Math.Round(outW/dar);}
     outW=Math.Max(2,outW&~1);
     outH=Math.Max(2,outH&~1);
     Marshal.Copy(Encoding.ASCII.GetBytes("RGBA"),0,chroma,4);
     width=(uint)outW;
     height=(uint)outH;
     Marshal.WriteInt32(pitches,outW*4);
     Marshal.WriteInt32(lines,outH);
     int id,bytes=outW*outH*4;
     lock(sync){
       id=++formatId;
       if(scratchBytes<bytes){
         if(scratch!=IntPtr.Zero)Marshal.FreeHGlobal(scratch);
         scratch=Marshal.AllocHGlobal(bytes);
         scratchBytes=bytes;
       }
       if(current!=null){retired.Add(current);current=null;}
       nextSlot=0;
     }
     Log("VLC: picture "+w+"x"+h+(outW!=w||outH!=h?", scaled to "+outW+"x"+outH:""));
     ui.BeginInvoke(new Action(()=>CreateFrames(id,outW,outH)));
     return 1;
   }catch(Exception e){Log("VLC format: "+e);return 0;}
 }

 void OnCleanup(IntPtr opaque){
   lock(sync){
     if(current!=null){retired.Add(current);current=null;}
     formatId++;
   }
 }

 // UI thread: memory for the pictures, shared with the page.
 void CreateFrames(int id,int w,int h){
   if(id!=formatId||ui.Core==null)return;
   DisposeRetired();
   try{
     int bytes=w*h*4;
     var shared=env.CreateSharedBuffer((ulong)bytes*Slots);
     var f=new Frames{Shared=shared,Ptr=shared.Buffer,Bytes=bytes,Id=id};
     ui.Core.PostSharedBufferToScript(shared,CoreWebView2SharedBufferAccess.ReadOnly,
       "{\"kind\":\"vlc-frames\",\"w\":"+w+",\"h\":"+h+",\"slots\":"+Slots+",\"id\":"+id+"}");
     lock(sync){
       if(id==formatId&&current==null)current=f;
       else retired.Add(f);
     }
   }catch(Exception e){Log("VLC: couldn't share pictures with the page: "+e.Message);}
 }

 IntPtr OnLock(IntPtr opaque,IntPtr planes){
   IntPtr target;
   long picture=0;
   lock(sync){
     var f=current;
     if(f!=null&&f.Id==formatId){
       int slot=nextSlot;
       nextSlot=(nextSlot+1)%Slots;
       target=IntPtr.Add(f.Ptr,slot*f.Bytes);
       picture=((long)f.Id<<8)+slot+1;
     }else target=scratch;   // before the shared memory is ready: decoded, not shown
   }
   Marshal.WriteIntPtr(planes,target);
   return new IntPtr(picture);
 }

 void OnUnlock(IntPtr opaque,IntPtr picture,IntPtr planes){}

 void OnDisplay(IntPtr opaque,IntPtr picture){
   firstFrame=true;
   long v=picture.ToInt64();
   if((v&0xff)==0)return;
   Interlocked.Exchange(ref pendingFrame,v);
   if(Interlocked.Exchange(ref posting,1)==0){
     try{ui.BeginInvoke(new Action(PostFrame));}
     catch(Exception){posting=0;}
   }
 }

 void PostFrame(){
   Interlocked.Exchange(ref posting,0);
   long v=Interlocked.Read(ref pendingFrame);
   if(!active||ui.Core==null)return;
   try{ui.Core.PostWebMessageAsJson("{\"t\":\"vf\",\"id\":"+(v>>8)+",\"s\":"+((v&0xff)-1)+"}");}catch(Exception){}
 }

 public void Dispose(){
   try{
     Stop();
     timer.Dispose();
     libvlc_media_player_release(player);
     libvlc_release(instance);
     if(scratch!=IntPtr.Zero){Marshal.FreeHGlobal(scratch);scratch=IntPtr.Zero;}
   }catch(Exception e){Log("VLC shutdown: "+e.Message);}
 }
}
