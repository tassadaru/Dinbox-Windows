using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

// Matches the screen's refresh rate to the film, like a TV box's "match frame rate": a 23.976 fps film on a
// 60 Hz screen has to show its frames alternately for 2 and 3 refreshes (judder); at 23.976 Hz every frame gets
// exactly one, and 25 fps TV gets exactly two at 50 Hz. The change is temporary (CDS_FULLSCREEN): Dinbox puts the
// screen back when playback ends, when it leaves full screen and when it closes.
static class DisplayRate {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 internal struct DevMode {
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string dmDeviceName;
   public short dmSpecVersion,dmDriverVersion,dmSize,dmDriverExtra;
   public int dmFields,dmPositionX,dmPositionY,dmDisplayOrientation,dmDisplayFixedOutput;
   public short dmColor,dmDuplex,dmYResolution,dmTTOption,dmCollate;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string dmFormName;
   public short dmLogPixels;
   public int dmBitsPerPel,dmPelsWidth,dmPelsHeight,dmDisplayFlags,dmDisplayFrequency,dmICMMethod,dmICMIntent,dmMediaType,dmDitherType,dmReserved1,dmReserved2,dmPanningWidth,dmPanningHeight;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string device,int mode,ref DevMode devMode);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device,ref DevMode mode,IntPtr hwnd,int flags,IntPtr param);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int ResetDisplaySettings(string device,IntPtr mode,IntPtr hwnd,int flags,IntPtr param);
 const int CurrentSettings=-1,CdsFullscreen=0x4,Interlaced=0x2;
 const int DmBitsPerPel=0x40000,DmPelsWidth=0x80000,DmPelsHeight=0x100000,DmDisplayFrequency=0x400000;

 static readonly object sync=new object();
 static string changedDevice;   // the screen Dinbox switched, until it's put back
 static string lastStay;

 static void Log(string s){Program.Log(s);}
 static DevMode New(){return new DevMode{dmSize=(short)Marshal.SizeOf(typeof(DevMode))};}

 internal static bool Current(string device,out DevMode mode){
   mode=New();
   return EnumDisplaySettings(device,CurrentSettings,ref mode);
 }

 // Every mode the screen lists.
 internal static List<DevMode> AllModes(string device){
   var list=new List<DevMode>();
   for(int i=0;;i++){
     var m=New();
     if(!EnumDisplaySettings(device,i,ref m))break;
     list.Add(m);
   }
   return list;
 }

 // The progressive modes at the current resolution, one per refresh rate: the current colour depth when the
 // screen lists that rate with it, else the deepest one it does.
 internal static List<DevMode> Modes(string device){
   DevMode now;
   if(!Current(device,out now))return new List<DevMode>();
   return AllModes(device)
     .Where(m=>m.dmPelsWidth==now.dmPelsWidth&&m.dmPelsHeight==now.dmPelsHeight&&(m.dmDisplayFlags&Interlaced)==0&&m.dmDisplayFrequency>1)
     .GroupBy(m=>m.dmDisplayFrequency)
     .Select(g=>g.OrderByDescending(m=>m.dmBitsPerPel==now.dmBitsPerPel).ThenByDescending(m=>m.dmBitsPerPel).First())
     .OrderBy(m=>m.dmDisplayFrequency).ToList();
 }

 // For the log: the current mode and everything the screen lists, by resolution.
 internal static string Describe(string device){
   DevMode now;
   if(!Current(device,out now))return device+": no current mode";
   var groups=AllModes(device)
     .GroupBy(m=>m.dmPelsWidth+"x"+m.dmPelsHeight)
     .OrderByDescending(g=>g.First().dmPelsWidth*g.First().dmPelsHeight)
     .Select(g=>g.Key+" "+string.Join("/",g.Select(m=>m.dmDisplayFrequency+((m.dmDisplayFlags&Interlaced)!=0?"i":"")+(m.dmBitsPerPel!=32?"("+m.dmBitsPerPel+"bit)":"")).Distinct()))
     .Take(6);
   return device+" now "+now.dmPelsWidth+"x"+now.dmPelsHeight+" "+now.dmDisplayFrequency+" Hz "+now.dmBitsPerPel+"-bit"+((now.dmDisplayFlags&Interlaced)!=0?" interlaced":"")+"; lists "+string.Join("; ",groups);
 }

 // Windows names 23.976, 29.97, 59.94 Hz... as 23, 29, 59.
 static double Actual(int hz){
   return new[]{23,29,47,59,71,95,119,143,239}.Contains(hz)?(hz+1)*1000.0/1001:hz;
 }

 // How far a refresh rate is from showing every frame of the film for the same number of refreshes.
 static double Mismatch(double hz,double fps){
   int k=(int)Math.Round(hz/fps);
   return k<1?1:Math.Abs(hz/(k*fps)-1);
 }

 // The rate to use for a film, from the rates the screen offers: the one that shows every frame for the same
 // number of refreshes (exactly, or within 0.1 %), the higher one on a tie; 0 when it isn't clearly better than now.
 internal static int Choose(IEnumerable<int> rates,int current,double fps){
   const double good=0.0015;
   if(fps<10||fps>121)return 0;
   double currentErr=Mismatch(Actual(current),fps);
   int best=0;
   double bestErr=1;
   foreach(int r in rates.Distinct()){
     double err=Mismatch(Actual(r),fps);
     if(err>=good)continue;
     if(best==0||err<bestErr-1e-6||(Math.Abs(err-bestErr)<1e-6&&r>best)){best=r;bestErr=err;}
   }
   if(best==0||best==current||bestErr>currentErr-0.0005)return 0;
   return best;
 }

 // Switches the screen for this film if a better rate exists. Runs off the UI thread: the screen goes dark
 // for a moment while it changes.
 internal static void Match(string device,double fps){
   lock(sync){
     try{
       DevMode now;
       if(!Current(device,out now))return;
       var modes=Modes(device);
       int target=Choose(modes.Select(m=>m.dmDisplayFrequency),now.dmDisplayFrequency,fps);
       string offered=string.Join(", ",modes.Select(m=>m.dmDisplayFrequency).Distinct().OrderBy(r=>r));
       if(target==0){
         string key=device+"|"+now.dmDisplayFrequency+"|"+Math.Round(fps,1);
         if(key!=lastStay){lastStay=key;Log("film "+fps.ToString("0.###",CultureInfo.InvariantCulture)+" fps: screen stays at "+now.dmDisplayFrequency+" Hz (offers "+offered+" Hz at this resolution); "+Describe(device));}
         return;
       }
       var mode=modes.First(m=>m.dmDisplayFrequency==target);
       mode.dmFields=DmBitsPerPel|DmPelsWidth|DmPelsHeight|DmDisplayFrequency;
       int result=ChangeDisplaySettingsEx(device,ref mode,IntPtr.Zero,CdsFullscreen,IntPtr.Zero);
       if(result==0){
         if(changedDevice==null)changedDevice=device;
         Log("film "+fps.ToString("0.###",CultureInfo.InvariantCulture)+" fps: screen "+now.dmDisplayFrequency+" Hz -> "+target+" Hz");
       }else Log("film "+fps.ToString("0.###",CultureInfo.InvariantCulture)+" fps: switching to "+target+" Hz failed ("+result+")");
     }catch(Exception e){Log("refresh rate: "+e.Message);}
   }
 }

 // Puts the screen back to its normal mode (the one saved in Windows).
 internal static void Restore(){
   lock(sync){
     if(changedDevice==null)return;
     try{
       int result=ResetDisplaySettings(changedDevice,IntPtr.Zero,IntPtr.Zero,0,IntPtr.Zero);
       DevMode now;
       Log("screen back to its normal mode"+(Current(changedDevice,out now)?" ("+now.dmDisplayFrequency+" Hz)":"")+(result!=0?", result "+result:""));
     }catch(Exception e){Log("refresh rate restore: "+e.Message);}
     changedDevice=null;
   }
 }
 internal static bool Changed{get{return changedDevice!=null;}}

 // --selftest: the choice for some typical screens.
 internal static string SelfCheck(){
   var cases=new[]{
     new object[]{new[]{23,24,50,59,60},60,24000/1001.0,23},   // a TV: film
     new object[]{new[]{23,24,50,59,60},60,25.0,50},             // a TV: European channels
     new object[]{new[]{23,24,50,59,60},60,30000/1001.0,59},     // 29.97 fps: exactly 2 refreshes at 59.94
     new object[]{new[]{60},60,24000/1001.0,0},                  // nothing better
     new object[]{new[]{60,120,144},60,24000/1001.0,144},        // a PC monitor: 6 refreshes per frame
     new object[]{new[]{50,60},50,25.0,0},                       // already right
     new object[]{new[]{23,24,50,59,60},23,24000/1001.0,0},      // already switched
   };
   var failed=new List<string>();
   foreach(var c in cases){
     int got=Choose((int[])c[0],(int)c[1],(double)c[2]);
     if(got!=(int)c[3])failed.Add(string.Join("/",(int[])c[0])+" Hz at "+c[1]+", "+((double)c[2]).ToString("0.###",CultureInfo.InvariantCulture)+" fps: got "+got+", expected "+c[3]);
   }
   return failed.Count==0?"passed":"failed: "+string.Join("; ",failed);
 }
}
