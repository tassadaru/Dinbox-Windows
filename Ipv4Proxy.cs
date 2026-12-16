// Dinbox for Windows: everything goes out over IPv4.
//
// Over IPv6, Dinbox sometimes runs into trouble (for one, the portal's site protection ties its clearance to
// the address it saw, and a browser that switches between IPv6 and IPv4 looks like a new visitor). So the
// browser (the portal, Cloudflare's check, the player's own requests), the stream relay and the updater all go
// through this small proxy on 127.0.0.1: it looks names up for IPv4 addresses only and connects over IPv4.
// HTTPS passes through it encrypted (CONNECT), as through any proxy. VLC gets --ipv4.
// settings.txt: ipv4only=0 turns it off.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

sealed class Ipv4Proxy:IDisposable{
 readonly TcpListener listener;
 internal readonly int Port;
 volatile bool stopped;
 readonly HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,DateTime> failedAt=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
 static readonly byte[] BadGateway=Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
 static readonly byte[] BadRequest=Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

 internal static bool Wanted{get{return Program.Setting("ipv4only")=="1";}}   // TEST BUILD: off unless ipv4only=1
 internal string Address{get{return "127.0.0.1:"+Port;}}

 internal Ipv4Proxy(){
   listener=new TcpListener(IPAddress.Loopback,0);
   listener.Start(512);
   Port=((IPEndPoint)listener.LocalEndpoint).Port;
   AcceptLoop();
 }

 async void AcceptLoop(){
   while(!stopped){
     TcpClient c=null;
     try{c=await listener.AcceptTcpClientAsync();}
     catch(Exception){if(stopped)return;}
     if(c!=null)Serve(c);
     else await Task.Delay(50);   // (C# 5: no await inside catch)
   }
 }

 // The request's head (up to the empty line) and whatever came after it in the same read.
 static async Task<Tuple<string,byte[]>> ReadHead(NetworkStream s){
   var buf=new byte[65536];
   int n=0;
   while(n<buf.Length){
     int r=await s.ReadAsync(buf,n,buf.Length-n);
     if(r<=0)return null;
     n+=r;
     for(int i=Math.Max(0,n-r-3);i+3<n;i++)
       if(buf[i]=='\r'&&buf[i+1]=='\n'&&buf[i+2]=='\r'&&buf[i+3]=='\n'){
         string head=Encoding.ASCII.GetString(buf,0,i+4);
         var rest=new byte[n-i-4];
         Array.Copy(buf,i+4,rest,0,rest.Length);
         return Tuple.Create(head,rest);
       }
   }
   return null;   // a head of 64 KB: not a request we serve
 }

 // A connection over IPv4 to host:port (the first IPv4 address that answers).
 async Task<TcpClient> Connect(string host,int port){
   IPAddress literal;
   IPAddress[] addresses;
   if(IPAddress.TryParse(host.Trim('[',']'),out literal))addresses=new[]{literal};
   else addresses=await Dns.GetHostAddressesAsync(host);
   var v4=addresses.Where(a=>a.AddressFamily==AddressFamily.InterNetwork).ToArray();
   if(v4.Length==0)throw new SocketException((int)SocketError.HostNotFound);
   Exception last=null;
   foreach(var ip in v4){
     var c=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
     try{
       var t=c.ConnectAsync(ip,port);
       if(await Task.WhenAny(t,Task.Delay(10000))!=t)throw new TimeoutException("no answer in 10 s");
       await t;
       string key=host+":"+port;
       bool first;
       lock(seen)first=seen.Add(key);
       if(first)Program.Log("IPv4: "+key+" via "+ip);
       return c;
     }catch(Exception e){last=e;c.Close();}
   }
   throw last??new SocketException((int)SocketError.HostUnreachable);
 }

 async void Serve(TcpClient client){
   TcpClient server=null;
   string target="?";
   try{
     client.NoDelay=true;
     var cs=client.GetStream();
     var got=await ReadHead(cs);
     if(got==null)return;
     string head=got.Item1;
     var lines=head.Split(new[]{"\r\n"},StringSplitOptions.None);
     var first=lines[0].Split(' ');
     if(first.Length<3){await cs.WriteAsync(BadRequest,0,BadRequest.Length);return;}
     string method=first[0],version=first[2];
     if(method.Equals("CONNECT",StringComparison.OrdinalIgnoreCase)){
       // host:port (or [IPv6]:port, which has no IPv4 way)
       target=first[1];
       int colon=target.LastIndexOf(':');
       int port;
       if(colon<=0||!int.TryParse(target.Substring(colon+1),out port)){await cs.WriteAsync(BadRequest,0,BadRequest.Length);return;}
       server=await Connect(target.Substring(0,colon),port);
       var ok=Encoding.ASCII.GetBytes(version+" 200 Connection Established\r\n\r\n");
       await cs.WriteAsync(ok,0,ok.Length);
       var ss=server.GetStream();
       if(got.Item2.Length>0)await ss.WriteAsync(got.Item2,0,got.Item2.Length);
       await Pipe(client,server);
       return;
     }
     // Plain HTTP, absolute address: one request per connection, sent on as the server expects it.
     Uri u;
     if(!Uri.TryCreate(first[1],UriKind.Absolute,out u)||u.Scheme!="http"){await cs.WriteAsync(BadRequest,0,BadRequest.Length);return;}
     target=u.Host+":"+u.Port;
     server=await Connect(u.Host,u.Port);
     var sb=new StringBuilder();
     sb.Append(method).Append(' ').Append(u.PathAndQuery).Append(' ').Append(version).Append("\r\n");
     bool host=false;
     foreach(var line in lines.Skip(1)){
       if(line.Length==0)continue;
       string name=line.Split(':')[0].Trim();
       if(name.Equals("Proxy-Connection",StringComparison.OrdinalIgnoreCase)||name.Equals("Proxy-Authorization",StringComparison.OrdinalIgnoreCase)||
          name.Equals("Connection",StringComparison.OrdinalIgnoreCase)||name.Equals("Keep-Alive",StringComparison.OrdinalIgnoreCase))continue;
       if(name.Equals("Host",StringComparison.OrdinalIgnoreCase))host=true;
       sb.Append(line).Append("\r\n");
     }
     if(!host)sb.Append("Host: ").Append(u.IsDefaultPort?u.Host:u.Host+":"+u.Port).Append("\r\n");
     sb.Append("Connection: close\r\n\r\n");
     var bytes=Encoding.ASCII.GetBytes(sb.ToString());
     var st=server.GetStream();
     await st.WriteAsync(bytes,0,bytes.Length);
     if(got.Item2.Length>0)await st.WriteAsync(got.Item2,0,got.Item2.Length);
     await Pipe(client,server);
   }catch(Exception e){
     Failed(target,e);
     try{if(server==null&&client.Connected)client.GetStream().Write(BadGateway,0,BadGateway.Length);}catch(Exception){}
   }finally{
     try{client.Close();}catch(Exception){}
     if(server!=null)try{server.Close();}catch(Exception){}
   }
 }

 // Both ways until both sides are done (or one side has been quiet 60 s after the other finished).
 static async Task Pipe(TcpClient a,TcpClient b){
   var up=Copy(a,b);
   var down=Copy(b,a);
   var firstDone=await Task.WhenAny(up,down);
   var other=firstDone==up?down:up;
   await Task.WhenAny(other,Task.Delay(60000));
 }
 static async Task Copy(TcpClient from,TcpClient to){
   var buf=new byte[65536];
   try{
     var src=from.GetStream();
     var dst=to.GetStream();
     int n;
     while((n=await src.ReadAsync(buf,0,buf.Length))>0)await dst.WriteAsync(buf,0,n);
   }catch(Exception){}
   try{to.Client.Shutdown(SocketShutdown.Send);}catch(Exception){}
 }

 void Failed(string target,Exception e){
   if(stopped)return;
   lock(failedAt){
     DateTime t;
     if(failedAt.TryGetValue(target,out t)&&DateTime.UtcNow-t<TimeSpan.FromMinutes(1))return;
     failedAt[target]=DateTime.UtcNow;
   }
   var se=e as SocketException;
   Program.Log("IPv4: "+target+": "+(se!=null&&se.SocketErrorCode==SocketError.HostNotFound?"no IPv4 address":e.Message));
 }

 public void Dispose(){
   stopped=true;
   try{listener.Stop();}catch(Exception){}
 }
}
