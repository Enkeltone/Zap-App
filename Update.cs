using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

partial class Zap {
 public class Release {public string tag_name{get;set;} public Asset[] assets{get;set;}}
 public class Asset {public string browser_download_url{get;set;} public string digest{get;set;}}
 static WebClient Client(){
  var c=new WebClient();
  c.Headers["User-Agent"]="ZapApp/1.0";
  return c;
 }
 static Release Latest(){
  using(var c=Client())return new JavaScriptSerializer().Deserialize<Release>(c.DownloadString("https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest"));
 }
 static void Extract(string archive,string dest,string digest){
  using(var sha=SHA256.Create())
  using(var f=File.OpenRead(archive)){
   string hash=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
   if(digest!="sha256:"+hash)throw new Exception("Не совпала контрольная сумма архива.");
  }
  ZipFile.ExtractToDirectory(archive,dest);
 }
 static string Prepare(string dir,string version){
  string next=Path.GetDirectoryName(Directory.GetFiles(dir,"service.bat",SearchOption.AllDirectories).Single());
  foreach(var file in new[]{"lists/list-general-user.txt","lists/list-exclude-user.txt","lists/ipset-exclude-user.txt",Game,WS,"utils/check_updates.enabled","utils/targets.txt","bin/ACTIVE_GAME_UDP.bin","bin/ACTIVE_DISCORD_UDP.bin"})
   if(File.Exists(P(file)))File.Copy(P(file),Path.Combine(next,file),true);
  var ip=Read(Ip);
  if(ip.Trim()==""||ip.Contains("203.0.113.113/32"))File.WriteAllText(Path.Combine(next,Ip),ip);
  else {
   string backup=Path.Combine(next,Ip+".backup");
   if(File.Exists(backup))File.Copy(backup,Path.Combine(next,Ip),true);
  }
  string original=root;
  try{
   root=next;
   if(VersionText!=version||!File.Exists(Binary)||!Profiles.Contains(Current))throw new Exception("Сборка несовместима с активным профилем.");
   foreach(string name in Profiles)Args(name);
  }finally{root=original;}
  return next;
 }
 static string Install(Release r){
  var a=r.assets.Single(x=>x.browser_download_url.EndsWith(".zip"));
  if(!a.browser_download_url.StartsWith("https://github.com/Flowseal/zapret-discord-youtube/releases/download/")||a.digest==null)throw new Exception("Нет проверяемого ZIP-файла.");
  string stage=root+".update-"+Guid.NewGuid().ToString("N");
  string archive=stage+".zip";
  string saved=root+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
  try{
   using(var c=Client())c.DownloadFile(a.browser_download_url,archive);
   Extract(archive,stage,a.digest);
   string next=Prepare(stage,r.tag_name.TrimStart('v'));
   bool moved=false,swapped=false;
   Apply(Current,Running,Boot,()=>{
    Directory.Move(root,saved);moved=true;
    Directory.Move(next,root);swapped=true;
   },()=>{
    if(swapped)Directory.Move(root,next);
    if(moved)Directory.Move(saved,root);
   });
   return saved;
  }finally{
   if(File.Exists(archive))File.Delete(archive);
   if(Directory.Exists(stage))Directory.Delete(stage,true);
  }
 }
}
