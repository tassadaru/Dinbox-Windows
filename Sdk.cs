using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Xml.Linq;

// Finds Google's Android emulator on this PC, or downloads the parts Dinbox TV needs straight from
// Google's own SDK repository (dl.google.com), the same lists Android Studio's SDK Manager reads.
// Nothing from the Android SDK is shipped inside Dinbox.exe: Google's terms don't allow that.

class SdkPart {
 public string Id,Title,Url,Checksum,Folder;
 public long Size,Revision;
 public List<string> Licences=new List<string>();
}

static class Sdk {
 const string Repo="https://dl.google.com/android/repository/";
 const string Images=Repo+"sys-img/google_apis_playstore/";
 internal static readonly string Private=Path.Combine(Tv.Root,"sdk");

 static string AdbIn(string root){return Path.Combine(root,@"platform-tools\adb.exe");}
 static string EmulatorIn(string root){return Path.Combine(root,@"emulator\emulator.exe");}
 static string ImageIn(string root){return Path.Combine(root,Tv.ImageDir,"system.img");}

 internal static bool Complete(string root){
   try{return !string.IsNullOrEmpty(root)&&Tv.Ascii(root)&&File.Exists(AdbIn(root))&&File.Exists(EmulatorIn(root))&&File.Exists(ImageIn(root));}
   catch(Exception){return false;}
 }

 // Dinbox's own copy first, then an Android Studio SDK that already has everything.
 internal static string Find(){
   var roots=new List<string>{Private};
   foreach(var name in new[]{"ANDROID_SDK_ROOT","ANDROID_HOME"}){
     var value=Environment.GetEnvironmentVariable(name);
     if(!string.IsNullOrEmpty(value))roots.Add(value);
   }
   roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Android\Sdk"));
   foreach(var root in roots)if(Complete(root))return root;
   return null;
 }

 // What Dinbox's own SDK folder still lacks, with Google's current download for each part.
 internal static List<SdkPart> Missing(string root,out Dictionary<string,string> licences){
   licences=new Dictionary<string,string>();
   var parts=new List<SdkPart>();
   bool adb=File.Exists(AdbIn(root)),emulator=File.Exists(EmulatorIn(root));
   if(!adb||!emulator){
     var repo=Load(Repo+"repository2-3.xml");
     if(!adb)parts.Add(Pick(repo,"platform-tools",Repo,true,"platform-tools",licences));
     if(!emulator)parts.Add(Pick(repo,"emulator",Repo,true,"emulator",licences));
   }
   if(!File.Exists(ImageIn(root)))parts.Add(Pick(Load(Images+"sys-img2-3.xml"),Tv.ImageId,Images,false,Tv.ImageDir,licences));
   return parts;
 }

 static HttpClient Client(TimeSpan timeout){
   var client=new HttpClient{Timeout=timeout};
   client.DefaultRequestHeaders.UserAgent.ParseAdd("Dinbox-Windows/"+BuildInfo.AppVersion);
   return client;
 }

 static XDocument Load(string url){
   using(var client=Client(TimeSpan.FromSeconds(60)))
     return XDocument.Parse(client.GetStringAsync(url).GetAwaiter().GetResult());
 }

 static XElement Child(XElement e,string name){return e==null?null:e.Elements().FirstOrDefault(x=>x.Name.LocalName==name);}
 static IEnumerable<XElement> Children(XElement e,string name){return e==null?Enumerable.Empty<XElement>():e.Elements().Where(x=>x.Name.LocalName==name);}
 static string Text(XElement e,string name){var c=Child(e,name);return c==null?null:c.Value.Trim();}

 static long Revision(XElement r){
   long value=0;
   foreach(var part in new[]{"major","minor","micro"}){
     int n;int.TryParse(Text(r,part),out n);
     value=value*100000+n;
   }
   return value;
 }

 // Newest stable package with this path and a Windows x64 (or any-OS) archive.
 static SdkPart Pick(XDocument doc,string id,string baseUrl,bool windowsOnly,string folder,Dictionary<string,string> licences){
   var channels=new Dictionary<string,string>();
   foreach(var e in doc.Descendants()){
     var key=e.Attribute("id");
     if(key==null)continue;
     if(e.Name.LocalName=="channel")channels[key.Value]=e.Value.Trim();
     else if(e.Name.LocalName=="license"&&!licences.ContainsKey(key.Value))licences[key.Value]=e.Value.Trim();
   }
   SdkPart best=null;
   foreach(var p in doc.Descendants().Where(x=>x.Name.LocalName=="remotePackage"&&(string)x.Attribute("path")==id)){
     if((string)p.Attribute("obsolete")=="true")continue;
     var channel=Child(p,"channelRef");
     string channelName;
     if(channel!=null&&channels.TryGetValue((string)channel.Attribute("ref")??"",out channelName)&&channelName!="stable")continue;
     long revision=Revision(Child(p,"revision"));
     if(best!=null&&revision<=best.Revision)continue;
     foreach(var a in Children(Child(p,"archives"),"archive")){
       string os=Text(a,"host-os"),arch=Text(a,"host-arch");
       if(windowsOnly?(os!="windows"):(os!=null&&os!="windows"))continue;
       if(arch!=null&&arch!="x64")continue;
       var complete=Child(a,"complete");
       string url=Text(complete,"url"),checksum=Text(complete,"checksum");
       long size;
       if(url==null||checksum==null||!long.TryParse(Text(complete,"size"),out size))continue;
       if(!url.StartsWith("https://",StringComparison.OrdinalIgnoreCase))url=baseUrl+url;
       if(!url.StartsWith("https://dl.google.com/",StringComparison.OrdinalIgnoreCase))continue;
       checksum=checksum.ToLowerInvariant();
       if(checksum.Length!=40&&checksum.Length!=64)continue;
       var part=new SdkPart{Id=id,Title=Text(p,"display-name")??id,Url=url,Checksum=checksum,Size=size,Revision=revision,Folder=folder};
       var licence=Child(p,"uses-license");
       if(licence!=null&&licence.Attribute("ref")!=null)part.Licences.Add(licence.Attribute("ref").Value);
       best=part;
       break;
     }
   }
   if(best==null)throw new InvalidDataException("Google's download list has no "+id+" for Windows x64.");
   return best;
 }

 // Downloads into <root>\.downloads, resuming a partial file, and checks Google's checksum.
 // progress(done,total) reports bytes; progress(-1,total) means the checksum is being checked.
 internal static string Download(SdkPart part,string root,Action<long,long> progress,CancellationToken token){
   string dir=Path.Combine(root,".downloads");
   Directory.CreateDirectory(dir);
   string file=Path.Combine(dir,part.Url.Substring(part.Url.LastIndexOf('/')+1));
   string temp=file+".part";
   if(File.Exists(file)){
     progress(-1,part.Size);
     if(Matches(file,part))return file;
     File.Delete(file);
   }
   long have=File.Exists(temp)?new FileInfo(temp).Length:0;
   if(have>part.Size){File.Delete(temp);have=0;}
   if(have<part.Size){
     try{
       using(var client=Client(Timeout.InfiniteTimeSpan))
       using(var request=new HttpRequestMessage(HttpMethod.Get,part.Url)){
         if(have>0)request.Headers.Range=new RangeHeaderValue(have,null);
         using(var response=client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).GetAwaiter().GetResult()){
           if(have>0&&response.StatusCode!=HttpStatusCode.PartialContent)have=0;
           response.EnsureSuccessStatusCode();
           using(token.Register(response.Dispose))
           using(var input=response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
           using(var output=new FileStream(temp,have>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,1<<16)){
             var buffer=new byte[1<<16];
             long done=have;int n;var shown=DateTime.MinValue;
             progress(done,part.Size);
             while((n=input.Read(buffer,0,buffer.Length))>0){
               output.Write(buffer,0,n);
               done+=n;
               if(done>part.Size)throw new InvalidDataException("The download of "+part.Title+" is larger than Google's list says.");
               if((DateTime.UtcNow-shown).TotalMilliseconds>300){progress(done,part.Size);shown=DateTime.UtcNow;}
             }
           }
         }
       }
     }catch(Exception){
       if(token.IsCancellationRequested)throw new OperationCanceledException(token);
       throw;
     }
     token.ThrowIfCancellationRequested();
   }
   if(new FileInfo(temp).Length!=part.Size)throw new IOException("The download of "+part.Title+" stopped early.");
   progress(-1,part.Size);
   if(!Matches(temp,part)){
     File.Delete(temp);
     throw new InvalidDataException("The download of "+part.Title+" is damaged (it doesn't match Google's checksum).");
   }
   File.Move(temp,file);
   return file;
 }

 static bool Matches(string file,SdkPart part){
   using(HashAlgorithm hash=part.Checksum.Length==64?(HashAlgorithm)SHA256.Create():SHA1.Create())
   using(var f=File.OpenRead(file))
     return BitConverter.ToString(hash.ComputeHash(f)).Replace("-","").ToLowerInvariant()==part.Checksum;
 }

 // Each zip holds one top folder (platform-tools, emulator, x86_64); it becomes <root>\<part.Folder>.
 internal static void Unpack(SdkPart part,string zip,string root){
   string temp=Path.Combine(root,".unpack");
   if(Directory.Exists(temp))Directory.Delete(temp,true);
   ZipFile.ExtractToDirectory(zip,temp);
   string top=temp;
   if(Directory.GetFiles(temp).Length==0&&Directory.GetDirectories(temp).Length==1)top=Directory.GetDirectories(temp)[0];
   string target=Path.Combine(root,part.Folder);
   if(Directory.Exists(target))Directory.Delete(target,true);
   Directory.CreateDirectory(Path.GetDirectoryName(target));
   Directory.Move(top,target);
   if(Directory.Exists(temp))Directory.Delete(temp,true);
   File.Delete(zip);
 }
}
