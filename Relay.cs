using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// A small HTTP relay on 127.0.0.1 for the browser player. The provider's video servers don't send the headers
// a browser needs before a page may read video from another site (CORS); the Android app never needed them.
// hls.js and mpegts.js fetch through this relay instead, which adds them. HLS playlists are rewritten so that
// every address in them goes through the relay too. Only Dinbox's page knows the relay's random key.
sealed class Relay : IDisposable {
 readonly TcpListener listener;
 readonly string key,userAgent;
 internal readonly string Base;   // http://127.0.0.1:<port>/<key>/
 volatile bool stopped;
 readonly HashSet<string> logged=new HashSet<string>();

 static void Log(string s){Program.Log(s);}

 internal Relay(string userAgent){
   this.userAgent=userAgent;
   var b=new byte[12];
   using(var r=RandomNumberGenerator.Create())r.GetBytes(b);
   key=B64(b);
   ServicePointManager.DefaultConnectionLimit=Math.Max(ServicePointManager.DefaultConnectionLimit,128);
   ServicePointManager.Expect100Continue=false;
   int workers,io;
   ThreadPool.GetMinThreads(out workers,out io);
   ThreadPool.SetMinThreads(Math.Max(workers,32),Math.Max(io,32));
   listener=new TcpListener(IPAddress.Loopback,0);
   listener.Start(64);
   Base="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/"+key+"/";
   var loop=Task.Run(()=>Accept());
   Log("stream relay on 127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port);
 }

 internal static string B64(byte[] b){return Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');}
 static byte[] FromB64(string s){
   s=s.Replace('-','+').Replace('_','/');
   return Convert.FromBase64String(s+new string('=',(4-s.Length%4)%4));
 }

 // The relay's address for a stream address; the name at the end is only there to make logs readable.
 internal string Address(string url){
   string name=Regex.Replace(url.Split('#')[0].Split('?')[0],@".*/","");
   name=Regex.Replace(name,@"[^A-Za-z0-9._-]","");
   if(name.Length>40)name=name.Substring(name.Length-40);
   return Base+B64(Encoding.UTF8.GetBytes(url))+"/"+(name.Length>0?name:"stream");
 }

 async Task Accept(){
   while(!stopped){
     TcpClient client;
     try{client=await listener.AcceptTcpClientAsync();}
     catch(Exception){if(stopped)return;continue;}
     var work=Task.Run(()=>Serve(client));
   }
 }

 void Serve(TcpClient client){
   using(client){
     try{
       client.NoDelay=true;
       var net=client.GetStream();
       net.ReadTimeout=15000;
       string method,target;
       Dictionary<string,string> headers;
       if(!ReadRequest(net,out method,out target,out headers))return;
       if(method=="OPTIONS"){Head(net,204,"No Content",null,0,null);return;}
       if(method!="GET"&&method!="HEAD"){Simple(net,405,"Method Not Allowed");return;}
       string prefix="/"+key+"/";
       if(!target.StartsWith(prefix)){Simple(net,404,"Not Found");return;}
       string rest=target.Substring(prefix.Length);
       int end=rest.IndexOfAny(new[]{'/','?'});
       string url;
       try{url=Encoding.UTF8.GetString(FromB64(end>=0?rest.Substring(0,end):rest));}
       catch(Exception){Simple(net,400,"Bad Request");return;}
       if(!url.StartsWith("http://",StringComparison.OrdinalIgnoreCase)&&!url.StartsWith("https://",StringComparison.OrdinalIgnoreCase)){Simple(net,400,"Bad Request");return;}
       Fetch(net,method,url,headers);
     }catch(IOException){}         // the player went away
     catch(ObjectDisposedException){}
     catch(Exception e){Log("relay: "+e.Message);}
   }
 }

 static bool ReadRequest(Stream s,out string method,out string target,out Dictionary<string,string> headers){
   method=target=null;
   headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   var buf=new List<byte>(1024);
   while(buf.Count<32768){
     int b=s.ReadByte();
     if(b<0)return false;
     buf.Add((byte)b);
     int n=buf.Count;
     if(n>=4&&buf[n-4]=='\r'&&buf[n-3]=='\n'&&buf[n-2]=='\r'&&buf[n-1]=='\n')break;
   }
   var lines=Encoding.ASCII.GetString(buf.ToArray()).Split(new[]{"\r\n"},StringSplitOptions.None);
   var first=lines[0].Split(' ');
   if(first.Length<2)return false;
   method=first[0].ToUpperInvariant();
   target=first[1];
   for(int i=1;i<lines.Length;i++){
     int c=lines[i].IndexOf(':');
     if(c>0)headers[lines[i].Substring(0,c).Trim()]=lines[i].Substring(c+1).Trim();
   }
   return true;
 }

 static void Head(Stream s,int status,string reason,string type,long length,List<string> extra){
   var sb=new StringBuilder();
   sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(string.IsNullOrEmpty(reason)?"OK":reason).Append("\r\n");
   sb.Append("Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, HEAD, OPTIONS\r\nAccess-Control-Allow-Headers: *\r\n");
   sb.Append("Access-Control-Expose-Headers: *\r\nAccess-Control-Allow-Private-Network: true\r\nAccess-Control-Max-Age: 600\r\n");
   sb.Append("Cache-Control: no-store\r\nConnection: close\r\n");
   if(type!=null)sb.Append("Content-Type: ").Append(type).Append("\r\n");
   if(length>=0)sb.Append("Content-Length: ").Append(length).Append("\r\n");
   if(extra!=null)foreach(var h in extra)sb.Append(h).Append("\r\n");
   sb.Append("\r\n");
   var b=Encoding.ASCII.GetBytes(sb.ToString());
   s.Write(b,0,b.Length);
 }
 static void Simple(Stream s,int status,string reason){
   var body=Encoding.ASCII.GetBytes(reason);
   Head(s,status,reason,"text/plain",body.Length,null);
   s.Write(body,0,body.Length);
 }

 void Fetch(Stream client,string method,string url,Dictionary<string,string> inHeaders,bool whole=false){
   HttpWebResponse resp=null;
   var started=DateTime.UtcNow;
   long sent=0;
   try{
     // Redirects are followed here, so that each hop goes out over IPv4 (Direct).
     Uri logical=new Uri(url);
     // A whole piece of video (not a playlist) comes over several connections at once (see Parallel).
     bool split=!whole&&method=="GET"&&!inHeaders.ContainsKey("Range")&&Regex.IsMatch(logical.AbsolutePath,@"\.(ts|m4s|mp4|m4v|aac|m4a|mp3|cmfv|cmfa|bin)$",RegexOptions.IgnoreCase);
     if(split){
       FetchAhead(url,inHeaders);
       Piece ready=Ready(url);
       if(ready!=null){
         Head(client,200,"OK",ready.Type,ready.Data.Length,new List<string>{"Accept-Ranges: bytes"});
         client.Write(ready.Data,0,ready.Data.Length);
         lock(logged)if(logged.Add("ahead"))Log("relay: the next pieces are fetched ahead while one plays ("+Short(url)+" came from memory)");
         return;
       }
     }
     for(int hop=0;;hop++){
     var req=Direct(logical);
     req.Method=method;
     // The same identity the browser itself sends (the provider sees one device, not two).
     string ua,referer,language;
     req.UserAgent=inHeaders.TryGetValue("User-Agent",out ua)?ua:userAgent;
     if(inHeaders.TryGetValue("Referer",out referer)&&referer.StartsWith("https://")&&!referer.Contains("127.0.0.1"))req.Referer=referer;
     if(inHeaders.TryGetValue("Accept-Language",out language))req.Headers["Accept-Language"]=language;
     req.AllowAutoRedirect=false;
     req.Timeout=20000;
     req.ReadWriteTimeout=30000;
     req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
     string range;
     if(split){req.AddRange(0,Chunk-1);req.AutomaticDecompression=DecompressionMethods.None;}
     if(inHeaders.TryGetValue("Range",out range)){
       var m=Regex.Match(range,@"^bytes=(\d+)-(\d*)$");
       if(m.Success){
         if(m.Groups[2].Value.Length>0)req.AddRange(long.Parse(m.Groups[1].Value),long.Parse(m.Groups[2].Value));
         else req.AddRange(long.Parse(m.Groups[1].Value));
       }
     }
     try{resp=(HttpWebResponse)req.GetResponse();}
     catch(WebException e){
       resp=e.Response as HttpWebResponse;
       if(resp==null){Log("relay: "+Short(url)+": "+e.Message);Simple(client,502,"Bad Gateway");return;}
     }
     int code=(int)resp.StatusCode;
     string location=resp.Headers["Location"];
     if((code==301||code==302||code==303||code==307||code==308)&&!string.IsNullOrEmpty(location)&&hop<10){
       resp.Close();resp=null;
       logical=new Uri(logical,location);
       if(code==303)method="GET";
       continue;
     }
     break;
     }
     var finalUri=Logical(resp.ResponseUri);
     int status=(int)resp.StatusCode;
     string type=resp.ContentType;
     bool playlist=status==200&&method=="GET"&&((type??"").IndexOf("mpegurl",StringComparison.OrdinalIgnoreCase)>=0||Regex.IsMatch(finalUri.AbsolutePath,@"\.m3u8?$",RegexOptions.IgnoreCase));
     if(playlist){
       string text;
       using(var s=resp.GetResponseStream())
       using(var r=new StreamReader(s,Encoding.UTF8))
         text=r.ReadToEnd();
       if(text.TrimStart('﻿',' ','\r','\n','\t').StartsWith("#EXTM3U"))text=Rewrite(text,finalUri);
       lock(logged)if(logged.Add(Short(finalUri.AbsoluteUri)))Log("relay: playlist "+Short(finalUri.AbsoluteUri));
       var body=Encoding.UTF8.GetBytes(text);
       Head(client,status,resp.StatusDescription,"application/vnd.apple.mpegurl",body.Length,null);
       client.Write(body,0,body.Length);
       return;
     }
     long total=split&&status==206?TotalOf(resp.Headers["Content-Range"]):-1;
     if(split&&status==206&&total<=0){   // a part of unknown size: asked again in one go
       resp.Close();resp=null;
       Fetch(client,method,url,inHeaders,true);
       return;
     }
     if(split&&status==206&&!playlist){
       int conns=Parallel(client,resp,finalUri,inHeaders,type,total,ref sent);
       double t=(DateTime.UtcNow-started).TotalSeconds;
       if(sent>1048576&&t>0.5&&sent*8/t<8e6)Log("relay: slow: "+sent/1048576+" MB in "+t.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s ("+(sent*8/t/1e6).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" Mbit/s, "+conns+" connections) from "+Short(url));
       Adapt(finalUri,sent,t);
       lock(logged)if(logged.Add("parallel"))Log("relay: video pieces come over several connections at once ("+Short(url)+": "+total/1024+" KB over "+conns+")");
       return;
     }
     if(status>=400)Log("relay: "+Short(url)+": HTTP "+status);
     var extra=new List<string>();
     foreach(var h in new[]{"Content-Range","Accept-Ranges"}){
       string v=resp.Headers[h];
       if(!string.IsNullOrEmpty(v))extra.Add(h+": "+v);
     }
     long length=string.IsNullOrEmpty(resp.ContentEncoding)?resp.ContentLength:-1;   // unknown length (live): until the end
     Head(client,status,resp.StatusDescription,type,length,extra);
     if(method=="HEAD")return;
     using(var s=resp.GetResponseStream()){
       var buf=new byte[65536];
       int n;
       while(!stopped&&(n=s.Read(buf,0,buf.Length))>0){client.Write(buf,0,n);sent+=n;}
     }
     // A slow piece of video (over 1 MB at under 8 Mbit/s) goes in the log: the picture may run out.
     double secs=(DateTime.UtcNow-started).TotalSeconds;
     if(sent>1048576&&secs>0.5&&sent*8/secs<8e6)Log("relay: slow: "+sent/1048576+" MB in "+secs.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s ("+(sent*8/secs/1e6).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" Mbit/s) from "+Short(url));
   }finally{if(resp!=null)resp.Close();}
 }

 // ---- a piece of video over several connections at once
 // Through a VPN or a long way (100 ms), one connection may carry only a few Mbit/s however fast the line is,
 // less than a channel needs. A piece is asked in 256 KB parts, up to 12 at a time, and handed to the player in
 // order as they arrive. (A server that ignores ranges answers 200 to the first ask: then it comes in one go.)
 // A part that fails is asked again, up to 3 times.
 const long Chunk=131072;   // 128 KB: small parts, so even an HD piece (2 MB) splits into 16
 const int MinStreams=4,MaxStreams=32,StartStreams=8,Ahead=2;
 // How many connections at once: adapted per server from how fast the last pieces came (a piece should come in
 // at most half its playing time; much faster than that, fewer connections are enough).
 readonly Dictionary<string,int> streamsOf=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 int StreamsFor(Uri u){lock(streamsOf){int n;return streamsOf.TryGetValue(u.Host,out n)?n:StartStreams;}}
 void Adapt(Uri u,long bytes,double seconds){
   if(bytes<=0||seconds<=0)return;
   Report(u,bytes,seconds);
   Seg seg;
   lock(segs)segs.TryGetValue(Short(u.AbsoluteUri),out seg);
   if(seg==null||seg.Duration<=0)return;
   double ratio=seg.Duration/seconds;   // how many times faster than it plays
   lock(streamsOf){
     int n;
     if(!streamsOf.TryGetValue(u.Host,out n))n=StartStreams;
     // a slow patch: climb fast (+8 when a piece took most of its playing time, +4 under half); a fast one: let go
     // slowly (-1, only when pieces come over 10 times faster than they play, never under 4)
     int m=ratio<1.25?Math.Min(MaxStreams,n+8):ratio<2?Math.Min(MaxStreams,n+4):ratio>10?Math.Max(MinStreams,n-1):n;
     if(m!=n){streamsOf[u.Host]=m;Log("relay: "+u.Host+": "+m+" connections at once (a "+seg.Duration.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+" s piece came in "+seconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s)");}
   }
 }
 // the network's real speed, for the page (the quality choice and the F12 menu)
 internal Action<long,int> Speed;   // bits per second, and how many connections at once to that server
 void Report(Uri u,long bytes,double seconds){var cb=Speed;if(cb!=null&&bytes>150000)try{cb((long)(bytes*8/seconds),StreamsFor(u));}catch(Exception){}}
 static long TotalOf(string contentRange){
   var m=Regex.Match(contentRange??"",@"/(\d+)\s*$");
   long t;
   return m.Success&&long.TryParse(m.Groups[1].Value,out t)?t:-1;
 }
 int Parallel(Stream client,HttpWebResponse first,Uri where,Dictionary<string,string> inHeaders,string type,long total,ref long sent){
   Head(client,200,"OK",type,total,new List<string>{"Accept-Ranges: bytes"});
   using(var s=first.GetResponseStream()){
     var buf=new byte[65536];
     int n;
     while(!stopped&&(n=s.Read(buf,0,buf.Length))>0){client.Write(buf,0,n);sent+=n;}
   }
   var parts=new List<long>();
   for(long at=sent;at<total;at+=Chunk)parts.Add(at);
   var running=new Queue<Task<byte[]>>();
   int next=0,used=1;
   int streams=StreamsFor(where);
   while(next<parts.Count&&running.Count<streams){running.Enqueue(Part(where,inHeaders,parts[next],Math.Min(total,parts[next]+Chunk)-1));next++;used++;}
   while(running.Count>0&&!stopped){
     byte[] data;
     try{data=running.Dequeue().Result;}   // in order; the others keep coming meanwhile
     catch(AggregateException e){throw e.InnerException??e;}
     client.Write(data,0,data.Length);
     sent+=data.Length;
     if(next<parts.Count){running.Enqueue(Part(where,inHeaders,parts[next],Math.Min(total,parts[next]+Chunk)-1));next++;}
   }
   return Math.Min(used,streams);
 }
 Task<byte[]> Part(Uri where,Dictionary<string,string> inHeaders,long from,long to){
   return Task.Run(()=>{
     Exception last=null;
     for(int attempt=0;attempt<3&&!stopped;attempt++){
       try{
         var req=Direct(where);
         string ua;
         req.UserAgent=inHeaders.TryGetValue("User-Agent",out ua)?ua:userAgent;
         req.Timeout=20000;
         req.ReadWriteTimeout=30000;
         req.AddRange(from,to);
         using(var resp=(HttpWebResponse)req.GetResponse())
         using(var s=resp.GetResponseStream())
         using(var ms=new MemoryStream((int)(to-from+1))){
           s.CopyTo(ms);
           if((int)resp.StatusCode!=206||ms.Length!=to-from+1)throw new IOException("part "+from+"-"+to+": HTTP "+(int)resp.StatusCode+", "+ms.Length+" bytes");
           return ms.ToArray();
         }
       }catch(Exception e){last=e;}
     }
     throw new IOException("relay: a part of "+Short(where.AbsoluteUri)+" failed: "+(last!=null?last.Message:"stopped"));
   });
 }

 // ---- fetching ahead
 // While a piece plays, the next ones (2) already download, over several connections, and wait in memory: the
 // network never idles between pieces. Only for channels with a single quality: with several, the player picks
 // the quality from how fast pieces come, and pieces from memory would mislead it.
 sealed class Piece{internal byte[] Data;internal string Type;}
 readonly Dictionary<string,Task<Piece>> ahead=new Dictionary<string,Task<Piece>>();
 readonly Queue<string> aheadOrder=new Queue<string>();
 void FetchAhead(string url,Dictionary<string,string> inHeaders){
   Seg seg;
   lock(segs)segs.TryGetValue(Short(url),out seg);
   if(seg==null||seg.Several||seg.Next==null)return;
   var hdr=new Dictionary<string,string>(inHeaders,StringComparer.OrdinalIgnoreCase);
   lock(ahead){
     foreach(var n in seg.Next){
       if(ahead.ContainsKey(n))continue;
       string next=n;
       ahead[next]=Task.Run(()=>Whole(next,hdr));
       aheadOrder.Enqueue(next);
       while(aheadOrder.Count>8){string old=aheadOrder.Dequeue();ahead.Remove(old);}
     }
   }
 }
 // a piece fetched ahead (waiting for it if it's still on its way); null when there is none or it failed
 Piece Ready(string url){
   Task<Piece> t;
   lock(ahead){if(!ahead.TryGetValue(Short(url),out t))return null;ahead.Remove(Short(url));}
   try{return t.Result;}catch(Exception){return null;}
 }
 // a whole piece into memory: the first part, then the rest over several connections
 Piece Whole(string url,Dictionary<string,string> inHeaders){
   var started=DateTime.UtcNow;
   Uri where=new Uri(url);
   string type=null;
   byte[] first;
   long total;
   for(int hop=0;;hop++){
     var req=Direct(where);
     string ua;
     req.UserAgent=inHeaders.TryGetValue("User-Agent",out ua)?ua:userAgent;
     req.Timeout=20000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;
     req.AddRange(0,Chunk-1);
     using(var resp=(HttpWebResponse)req.GetResponse()){
       int code=(int)resp.StatusCode;
       string loc=resp.Headers["Location"];
       if((code==301||code==302||code==307||code==308)&&!string.IsNullOrEmpty(loc)&&hop<5){where=new Uri(where,loc);continue;}
       if(code!=200&&code!=206)throw new IOException("HTTP "+code);
       type=resp.ContentType;
       using(var s=resp.GetResponseStream())using(var ms=new MemoryStream()){s.CopyTo(ms);first=ms.ToArray();}
       total=code==206?TotalOf(resp.Headers["Content-Range"]):first.Length;
       if(code==200||total<=first.Length)return new Piece{Data=first,Type=type};
       where=Logical(resp.ResponseUri);
       break;
     }
   }
   var data=new byte[total];
   Array.Copy(first,data,first.Length);
   var parts=new List<Task<byte[]>>();
   var starts=new List<long>();
   int streams=StreamsFor(where);
   for(long at=first.Length;at<total;at+=Chunk){starts.Add(at);}
   int nextIdx=0;
   var running=new Queue<Tuple<long,Task<byte[]>>>();
   while(nextIdx<starts.Count&&running.Count<streams){long a=starts[nextIdx++];running.Enqueue(Tuple.Create(a,Part(where,inHeaders,a,Math.Min(total,a+Chunk)-1)));}
   while(running.Count>0&&!stopped){
     var r=running.Dequeue();
     byte[] got;
     try{got=r.Item2.Result;}catch(AggregateException e){throw e.InnerException??e;}
     Array.Copy(got,0,data,r.Item1,got.Length);
     if(nextIdx<starts.Count){long a=starts[nextIdx++];running.Enqueue(Tuple.Create(a,Part(where,inHeaders,a,Math.Min(total,a+Chunk)-1)));}
   }
   Adapt(where,total,(DateTime.UtcNow-started).TotalSeconds);
   return new Piece{Data=data,Type=type};
 }

 // ---- over IPv4 without the proxy (Ipv4Proxy.cs), so connections to the stream server are kept and reused:
 // a plain-HTTP address is asked of its IPv4 address directly, with its own name in the Host header.
 // (HTTPS keeps the proxy: its certificate needs the name.)
 static readonly Dictionary<string,Tuple<IPAddress,DateTime>> v4=new Dictionary<string,Tuple<IPAddress,DateTime>>(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,string> nameOf=new Dictionary<string,string>();   // "ip:port" -> "name:port", for ResponseUri
 static HttpWebRequest Direct(Uri u){
   IPAddress literal;
   if(!Ipv4Proxy.Wanted||u.Scheme!="http"||IPAddress.TryParse(u.Host.Trim('[',']'),out literal)||u.IsLoopback)return (HttpWebRequest)WebRequest.Create(u);
   IPAddress ip=null;
   lock(v4){Tuple<IPAddress,DateTime> c;if(v4.TryGetValue(u.Host,out c)&&c.Item2>DateTime.UtcNow)ip=c.Item1;}
   if(ip==null){
     ip=Dns.GetHostAddresses(u.Host).FirstOrDefault(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork);
     if(ip==null)throw new WebException("no IPv4 address for "+u.Host,WebExceptionStatus.NameResolutionFailure);
     lock(v4)v4[u.Host]=Tuple.Create(ip,DateTime.UtcNow.AddMinutes(5));
   }
   var b=new UriBuilder(u){Host=ip.ToString()};
   lock(nameOf)nameOf[ip+":"+u.Port]=u.Host;
   var req=(HttpWebRequest)WebRequest.Create(b.Uri);
   req.Host=u.IsDefaultPort?u.Host:u.Host+":"+u.Port;
   req.Proxy=null;
   return req;
 }
 static Uri Logical(Uri u){
   string name;
   lock(nameOf)if(!nameOf.TryGetValue(u.Host+":"+u.Port,out name))return u;
   return new UriBuilder(u){Host=name}.Uri;
 }

 // Address for logs: no query (it can hold the stream's access token).
 static string Short(string url){int q=url.IndexOf('?');return q>=0?url.Substring(0,q):url;}

 // Every address in an HLS playlist (lines and URI="..." attributes) goes through the relay.
 string Rewrite(string text,Uri baseUri){
   var sb=new StringBuilder(text.Length+1024);
   bool master=text.Contains("#EXT-X-STREAM-INF"),variantNext=false;
   double dur=0;
   var variants=new List<string>();
   var pieces=new List<Tuple<string,double>>();
   foreach(var raw in text.Split('\n')){
     string line=raw.TrimEnd('\r'),t=line.Trim();
     if(t.Length==0){sb.Append('\n');continue;}
     if(t[0]=='#'){
       sb.Append(Regex.Replace(line,"URI=\"([^\"]*)\"",m=>"URI=\""+Resolve(baseUri,m.Groups[1].Value)+"\"",RegexOptions.IgnoreCase));
       var inf=Regex.Match(t,@"^#EXTINF:\s*([\d.]+)");
       if(inf.Success)double.TryParse(inf.Groups[1].Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out dur);
       if(t.StartsWith("#EXT-X-STREAM-INF",StringComparison.OrdinalIgnoreCase))variantNext=true;
     }else{
       string abs=Absolute(baseUri,t);
       if(abs!=null){
         if(master&&variantNext)variants.Add(Short(abs));
         else if(!master)pieces.Add(Tuple.Create(Short(abs),dur));
       }
       variantNext=false;dur=0;
       sb.Append(Resolve(baseUri,t));
     }
     sb.Append('\n');
   }
   lock(segs){
     foreach(var v in variants)qualitiesOf[v]=variants.Count;
     int q;
     bool several=qualitiesOf.TryGetValue(Short(baseUri.AbsoluteUri),out q)&&q>1;
     for(int i=0;i<pieces.Count;i++)
       segs[pieces[i].Item1]=new Seg{Duration=pieces[i].Item2,Several=several,Next=pieces.Skip(i+1).Take(Ahead).Select(x=>x.Item1).ToArray()};
     if(segs.Count>2000)segs.Clear();
   }
   return sb.ToString();
 }
 // ---- the pieces of a playlist: how long each lasts and which come after it (for fetching ahead)
 sealed class Seg{internal double Duration;internal bool Several;internal string[] Next;}
 readonly Dictionary<string,Seg> segs=new Dictionary<string,Seg>();
 readonly Dictionary<string,int> qualitiesOf=new Dictionary<string,int>();   // a media playlist -> how many qualities its channel has
 static string Absolute(Uri baseUri,string reference){
   if(Regex.IsMatch(reference,"^https?://",RegexOptions.IgnoreCase))return reference;
   Uri u;
   return Uri.TryCreate(baseUri,reference,out u)&&(u.Scheme=="http"||u.Scheme=="https")?u.AbsoluteUri:null;
 }

 string Resolve(Uri baseUri,string reference){
   string abs;
   if(Regex.IsMatch(reference,"^https?://",RegexOptions.IgnoreCase))abs=reference;   // kept as written (signed addresses)
   else{
     Uri u;
     if(!Uri.TryCreate(baseUri,reference,out u))return reference;
     abs=u.AbsoluteUri;
   }
   if(!abs.StartsWith("http://",StringComparison.OrdinalIgnoreCase)&&!abs.StartsWith("https://",StringComparison.OrdinalIgnoreCase))return reference;   // data:, skd:...
   return Address(abs);
 }

 public void Dispose(){
   stopped=true;
   try{listener.Stop();}catch(Exception){}
 }
}
