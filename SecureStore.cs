// Dinbox for Windows: what the portal saves on the "box" (its SettingsSet: the account and password when the
// portal keeps them, and its preferences), encrypted on disk.
//
// portal-settings.dat is encrypted with Windows' data protection (DPAPI) for the Windows user who runs Dinbox:
// it can't be read from a copy of the folder, on another PC or by another Windows user, only by Dinbox (or
// another program) running as that user. An older plain portal-settings.json is moved into it once, then
// overwritten and deleted.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

static class SecureStore{
 static readonly byte[] Magic=Encoding.ASCII.GetBytes("DINBOX-DPAPI-1\n");
 static readonly byte[] Entropy=Encoding.UTF8.GetBytes("Dinbox for Windows/portal settings/v1");
 internal static string FilePath{get{return Path.Combine(Program.DataDir,"portal-settings.dat");}}
 static string LegacyPath{get{return Path.Combine(Program.DataDir,"portal-settings.json");}}

 internal static byte[] Protect(byte[] plain){
   var blob=ProtectedData.Protect(plain,Entropy,DataProtectionScope.CurrentUser);
   return Magic.Concat(blob).ToArray();
 }
 internal static byte[] Unprotect(byte[] data){
   if(data.Length<Magic.Length||!data.Take(Magic.Length).SequenceEqual(Magic))throw new InvalidDataException("not a Dinbox encrypted file");
   return ProtectedData.Unprotect(data.Skip(Magic.Length).ToArray(),Entropy,DataProtectionScope.CurrentUser);
 }

 internal static Dictionary<string,string> Load(JavaScriptSerializer json){
   Dictionary<string,string> store=null;
   string file=FilePath,legacy=LegacyPath;
   if(File.Exists(file)){
     try{store=json.Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(file))));}
     catch(Exception e){Program.Log("portal settings: portal-settings.dat can't be decrypted ("+e.GetType().Name+"; made by another Windows user or PC?): the portal starts fresh");}
   }
   // a plain file from an older Dinbox (or one written since by an older Dinbox): moved in, then wiped
   if(File.Exists(legacy)&&(store==null||File.GetLastWriteTimeUtc(legacy)>File.GetLastWriteTimeUtc(file))){
     try{
       var old=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(legacy,Encoding.UTF8));
       if(old!=null){
         store=old;
         Save(store,json);
         Program.Log("portal settings: the plain portal-settings.json moved into the encrypted portal-settings.dat ("+store.Count+" keys)");
       }
     }catch(Exception e){Program.Log("portal settings: portal-settings.json unreadable: "+e.Message);}
     Wipe(legacy);
   }
   if(store==null)store=new Dictionary<string,string>();
   Program.Log("portal settings: "+store.Count+" keys, encrypted for this Windows user");
   return store;
 }

 internal static void Save(Dictionary<string,string> store,JavaScriptSerializer json){
   string file=FilePath,tmp=file+".tmp";
   File.WriteAllBytes(tmp,Protect(Encoding.UTF8.GetBytes(json.Serialize(store))));
   if(!File.Exists(file)){File.Move(tmp,file);return;}
   try{File.Replace(tmp,file,null);}
   catch(IOException){File.Delete(file);File.Move(tmp,file);}   // a disk without File.Replace (FAT, some network drives)
 }

 // Overwritten with zeros before it is deleted (as far as the disk allows: an SSD may keep old blocks).
 internal static void Wipe(string path){
   try{
     if(!File.Exists(path))return;
     long n=new FileInfo(path).Length;
     using(var f=new FileStream(path,FileMode.Open,FileAccess.Write,FileShare.None)){
       var zeros=new byte[8192];
       for(long done=0;done<n;done+=zeros.Length)f.Write(zeros,0,(int)Math.Min(zeros.Length,n-done));
       f.Flush(true);
     }
     File.Delete(path);
   }catch(Exception e){Program.Log("portal settings: couldn't wipe "+Path.GetFileName(path)+": "+e.Message);}
 }
}
