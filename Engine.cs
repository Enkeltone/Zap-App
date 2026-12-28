using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using Microsoft.Win32;

partial class Zap {
 const string Key=@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\zapret", Strategy="zapret-discord-youtube";
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Zapretik");
 static string P(string file){return Path.Combine(root,file);}
 static string Read(string file){return File.Exists(P(file))?File.ReadAllText(P(file)):"";}
 static string Reg(string name){return (string)Registry.GetValue(Key,name,"");}
 static string Current {get{return Reg(Strategy)??"";}}
 static string Binary {get{return P(File.Exists(P("bin/winws2.exe"))?@"bin\winws2.exe":@"bin\winws.exe");}}
 static string[] Profiles {get{return Directory.GetFiles(root,"general*.bat").Select(Path.GetFileNameWithoutExtension).OrderBy(x=>Regex.Replace(x,@"\d+",m=>m.Value.PadLeft(4,'0'))).ToArray();}}
 static string VersionText {get{return Regex.Match(Read("service.bat"),@"LOCAL_VERSION=([\d.]+)").Groups[1].Value;}}
 const string Game="utils/game_filter.enabled",WS="utils/youtube_ws.enabled",Ip="lists/ipset-all.txt";
 static string Option(string file,string key,string fallback){
  var m=Regex.Match(Read(file),@"(?im)^"+key+"=([^\r\n]+)");
  return m.Success?m.Groups[1].Value.Trim():fallback;
 }
 static string Ports(string s){
  foreach(var item in s.Split(',')){
   if(!Regex.IsMatch(item,@"^[1-9]\d{0,4}(-[1-9]\d{0,4})?$"))throw new Exception("Укажите порты через запятую без пробелов.");
   var v=item.Split('-').Select(int.Parse).ToArray();
   if(v.First()>v.Last()||v.Last()>65535)throw new Exception("Допустимые порты от 1 до 65535.");
  }return s;
 }
 static string Args(string name){
  if(!Profiles.Contains(name))throw new Exception("Профиль отсутствует в сборке.");
  var lines=File.ReadAllLines(P(name+".bat"));
  string marker="\"%BIN%"+Path.GetFileName(Binary)+"\"";
  int i=Array.FindIndex(lines,l=>l.StartsWith("start ")&&l.Contains(marker));
  if(i<0)throw new Exception("Неизвестный формат "+name);
  string args=lines[i].Substring(lines[i].IndexOf(marker)+marker.Length).TrimEnd(' ','^');
  for(int j=i+1;j<lines.Length;j++){
   string l=lines[j].Trim().TrimEnd('^').Trim();
   if(l=="")continue;
   if(!l.StartsWith("--")&&l!="%YoutubeWSProfile%")throw new Exception("Неизвестная строка в "+name);
   args+=" "+l;
  }
  string mode=Option(Game,"mode","disabled");
  foreach(string proto in new[]{"TCP","UDP"})
   args=args.Replace("%GameFilter"+proto+"%",mode=="all"||mode==proto.ToLower()?Ports(Option(Game,proto,"1024-65535")):"12");
  if(args.Contains("%YoutubeWS")){
   string ws=Option(WS,"mode","ws-disorder"),options="",profile="";
   if(ws!="disabled"){
    var m=Regex.Match(Read("service.bat"),"(?m)^call :youtube_ws_mode "+Regex.Escape(ws)+" \"([^\"]+)\"(?: \"([^\"]+)\")?");
    if(!m.Success)throw new Exception("Неизвестный режим YouTube WS.");
    options=Regex.Match(Read("service.bat"),"(?m)^set \"YoutubeWSOptions=(--.+)\"").Groups[1].Value+" "+m.Groups[2].Value;
    profile=Regex.Match(Read("service.bat"),"(?m)^set \"YoutubeWSProfile=(--.+)\"").Groups[1].Value.Replace("%YoutubeWSActions%",m.Groups[1].Value);
    if(!options.StartsWith("--")||!profile.StartsWith("--"))throw new Exception("Ошибка параметров YouTube WS.");
   }
   args=args.Replace("%YoutubeWSOptions%",options).Replace("%YoutubeWSProfile%",profile);
  }
  bool v2=Binary.EndsWith("2.exe");
  args=args.Replace("%BIN%",v2?@".\":P(@"bin\")).Replace("%LISTS%",v2?@"..\lists\":P(@"lists\")).Replace("%LUA%",@"..\lua\");
  if(args.Contains("%")||!args.TrimStart().StartsWith("--wf-")||args.Length>30000)throw new Exception("Проверьте параметры "+name);
  return args.Trim().Replace("^!","!");
 }
 static bool Running {get{using(var s=new ServiceController("zapret"))return s.Status==ServiceControllerStatus.Running;}}
 static bool Boot {get{return Convert.ToInt32(Registry.GetValue(Key,"Start",3))==2;}}
 static void Verify(){
  if(!File.Exists(Binary)||!(Reg("ImagePath")??"").StartsWith("\""+Binary+"\"",StringComparison.OrdinalIgnoreCase))
   throw new Exception("Служба zapret не связана с "+root);
 }
 static void Power(bool on){
  using(var s=new ServiceController("zapret")){
   var target=on?ServiceControllerStatus.Running:ServiceControllerStatus.Stopped;
   if(s.Status==target)return;
   if(on)s.Start();else s.Stop();
   s.WaitForStatus(target,TimeSpan.FromSeconds(15));
   if(on){System.Threading.Thread.Sleep(700);if(!Running)throw new Exception("Служба завершилась после старта.");}
  }
 }
 static void Sc(string command){
  using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),command){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
   string log=p.StandardOutput.ReadToEnd();p.WaitForExit();
   if(p.ExitCode!=0)throw new Exception("Не удалось изменить службу. "+log);
  }
 }
 static void Configure(string path,string name,bool boot){
  Sc("config zapret start= "+(boot?"auto":"demand")+" binPath= \""+path.Replace("\"","\\\"")+"\"");
  if(Reg("ImagePath")!=path)throw new Exception("Не удалось записать путь службы.");
  Registry.SetValue(Key,Strategy,name);
 }
 static void Apply(string name,bool on,bool boot,Action edit=null,Action undo=null){
  Verify();
  string old=Reg("ImagePath"),before=Current;
  bool running=Running,oldBoot=Boot;
  Power(false);
  try{
   if(edit!=null)edit();
   Configure("\""+Binary+"\" "+Args(name),name,boot);
   Power(on);
  }catch(Exception ex){
   try{Power(false);if(undo!=null)undo();Configure(old,before,oldBoot);Power(running);}
   catch(Exception rollback){throw new Exception(ex.Message+" • Ошибка восстановления: "+rollback.Message);}
   throw;
  }
 }
}
