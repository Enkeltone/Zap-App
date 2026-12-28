using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Zap {
 const string Digest="sha256:d684dd566ff286a4c4fc5615e06455058859f01e98142e2853468a9509ac3d70";
 static string bundle{get{return Path.Combine(Path.GetDirectoryName(exe),"Flowseal-2.0.0.zip");}}
 static string managed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Zap App","Zapret");
 static string ServiceFolder(string cmd){
  var m=Regex.Match(cmd??"", "^\"([^\"]+)\\\\bin\\\\winws2?\\.exe\"(?:\\s|$)",RegexOptions.IgnoreCase);
  return m.Success?m.Groups[1].Value:null;
 }
 static bool Ready(){
  try{return !String.IsNullOrEmpty(root)&&String.Equals(root,ServiceFolder(Reg("ImagePath")),StringComparison.OrdinalIgnoreCase)
   &&File.Exists(Binary)&&VersionText!=""&&Profiles.Contains(Current)&&Directory.Exists(P("lists"))&&Directory.Exists(P("utils"));}
  catch{return false;}
 }
 static void ValidateFolder(){
  if(!Path.IsPathRooted(root)||root.StartsWith(@"\\")||root.Contains("%")||root.Length<4||
   !File.Exists(Binary)||!File.Exists(P("bin/WinDivert.dll"))||VersionText==""||!Directory.Exists(P("utils"))||
   !File.Exists(P(Ip))||!Profiles.Contains("general")||exe.StartsWith(root+@"\",StringComparison.OrdinalIgnoreCase))
   throw new Exception("Укажите отдельную локальную папку Zapret с service.bat, general.bat, bin, lists и utils. ZapApp.exe должен лежать вне неё.");
  foreach(var n in Profiles)Args(n);
 }
 static void InitLists(){
  foreach(string name in new[]{"list-general-user","list-exclude-user","ipset-exclude-user"}){
   string file=P("lists/"+name+".txt");
   if(!File.Exists(file))File.WriteAllText(file,name.StartsWith("ipset")?"203.0.113.113/32\r\n":"domain.example.abc\r\n");
  }
 }
 static void SetLogin(bool on){
  if(on)Registry.SetValue(RunKey,"Zap App","\""+exe+"\" --auto");
  else using(var key=Registry.CurrentUser.OpenSubKey(RunKey.Substring(18),true))if(key!=null)key.DeleteValue("Zap App",false);
 }
 static void Unpack(string zip,string dest){
  if(Directory.Exists(dest))throw new Exception("Папка уже существует. Нажмите «Выбрать папку» и укажите "+dest);
  string stage=dest+".tmp-"+Guid.NewGuid().ToString("N");
  try{
   Extract(zip,stage,Digest);
   Directory.Move(Path.Combine(stage,"zapret-discord-youtube-2.0.0"),dest);
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 static void ConnectFolder(string path){
  string oldRoot=root,old=Reg("ImagePath"),name=Current;
  bool exists=!String.IsNullOrEmpty(old);
  if(exists&&ServiceFolder(old)==null)throw new Exception("Другая служба с именем zapret. Её настройки оставлены без изменений.");
  bool wasOn=exists&&Running, boot=exists&&Boot,created=false,changed=false;
  try{
   root=path;
   ValidateFolder();
   InitLists();
   string profile=Profiles.Contains(name)?name:"general";
   string command="\""+Binary+"\" "+Args(profile);
   if(exists){Power(false);changed=true;}
   else{
    Sc("create zapret start= demand binPath= \""+command.Replace("\"","\\\"")+"\"");
    created=true;
   }
   Configure(command,profile,boot);
   if(wasOn)Power(true);
   Verify();
  }catch{
   root=oldRoot;
   if(created){Power(false);Sc("delete zapret");}
   if(changed){Power(false);Configure(old,name,boot);Power(wasOn);}
   throw;
  }
 }
 void Pick(bool bundled){
  if(!Access(bundled?"bundle":"pick"))return;
  string path=managed;
  if(!bundled){
   using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Папка Zapret, содержащая service.bat",ShowNewFolderButton=false,SelectedPath=Directory.Exists(root)?root:""}){
    if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    path=Path.GetFullPath(dialog.SelectedPath).TrimEnd('\\');
   }
  }
  if(Ready()&&String.Equals(path,root,StringComparison.OrdinalIgnoreCase)){note.Text="Эта папка уже подключена.";return;}
  bool first=String.IsNullOrEmpty(Reg("ImagePath"));
  if(!Ask((first?"Создать службу Windows zapret":"Переключить службу zapret на другую папку")+
    "?\n\n"+path+"\n\nИспользуйте только доверенные файлы. Служба работает с системными правами."+
    (first?"\nЗатем начнётся проверка и подключение лучшего профиля.":"\nВозможен краткий перерыв связи.")))return;
  bool login=first&&Ask("Запускать Zap App в трее при входе в Windows и проверять связь каждый час? Разрешить автоматическое восстановление можно отдельно в настройках.");
  Work(()=>{
   if(bundled&&!Directory.Exists(path)){
    if(File.Exists(bundle))Unpack(bundle,path);
    else{
     Directory.CreateDirectory(Path.GetDirectoryName(managed));
     string archive=managed+"-"+Guid.NewGuid().ToString("N")+".zip";
     try{
      using(var client=Client())client.DownloadFile("https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.0.0/zapret-discord-youtube-2.0.0.zip",archive);
      Unpack(archive,path);
     }finally{if(File.Exists(archive))File.Delete(archive);}
    }
   }
   ConnectFolder(path);
   ClearScores();
   if(login){SetLogin(true);Configure(Reg("ImagePath"),Current,true);}
   return "Папка подключена.";
  },"Подключаем папку…",false,()=>{Refresh();if(first)Test(true,true);else Show(0);});
 }
 void Welcome(){
  menu.Children.Clear();body.Children.Clear();top.Visibility=Visibility.Collapsed;
  Get<TextBlock>("heading").Text="Настройка Zap App";
  Get<TextBlock>("version").Text="Zap App";
  Get<TextBlock>("connection").Text="Выберите сборку";
  Add(Card(Stack(Text("Подключите Zapret",23,white,true),Gap(Text("Установите сборку Flowseal или укажите свою папку. Windows запросит права администратора.",14,"#D8D9DD"),0,12)),24,ink));
  var caption=Directory.Exists(managed)?"Подключить установленную сборку":File.Exists(bundle)?"Установить Zapret 2.0.0":"Скачать с GitHub и установить Zapret 2.0.0";
  Add(Card(Stack(Text("Flowseal  ·  Zapret",16,ink,true),Gap(Text(managed,13,muted),0,6),Gap(Btn(caption,()=>Pick(true),true),0,16))));
  Add(Card(Stack(Text("У меня уже есть Zapret",16,ink,true),Gap(Text("Выберите папку, в которой находится service.bat.",13,muted),0,6),Gap(Btn("Выбрать папку",()=>Pick(false)),0,16))));
 }
}
