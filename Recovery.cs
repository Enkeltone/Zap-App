using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Security.Principal;

partial class Zap {
 static string TaskName {get{return "Zap App Recovery "+Identity;}}
 static string AppDir {get{return Path.GetDirectoryName(managed);}}
 static string Worker {get{return Path.Combine(AppDir,"ZapRecovery.exe");}}
 static string ProtectedCopy {get{return Path.Combine(AppDir,"Profiles-"+Identity);}}
 static bool ProtectedFolder {get{return String.Equals(root,managed,StringComparison.OrdinalIgnoreCase)||String.Equals(root,ProtectedCopy,StringComparison.OrdinalIgnoreCase);}}
 static bool RecoveryEnabled {get{return ProtectedFolder&&File.Exists(Worker)&&Convert.ToInt32(Registry.GetValue(Prefs,"Recovery",0))==1;}}
 // Read only the Windows in-use flag, never audio.
 static bool CallInProgress(){
  try{
   using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone")){
    if(k==null)return false;
    return MicBusy(k,2);
   }
  }catch{return true;}
 }
 static bool MicBusy(RegistryKey k,int depth){
  if(Convert.ToInt64(k.GetValue("LastUsedTimeStart",0))>0&&Convert.ToInt64(k.GetValue("LastUsedTimeStop",-1))==0)return true;
  if(depth>0)foreach(string name in k.GetSubKeyNames())
   using(var sub=k.OpenSubKey(name))if(sub!=null&&MicBusy(sub,depth-1))return true;
  return false;
 }
 static dynamic Scheduler(){
  dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
  service.Connect();return service;
 }
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("Для восстановления нужна обычная папка без ссылок.");
 }
 static void CopyApproved(string dest){
  if(Directory.Exists(dest))throw new Exception("Копия уже есть. Выберите её в настройках: "+dest);
  string source=root;
  Plain(source);
  string stage=dest+"-"+Guid.NewGuid().ToString("N");
  Directory.CreateDirectory(stage);
  try{
   foreach(string dir in new[]{"","bin","lists","utils","lua"}){
    var from=Path.Combine(source,dir);
    if(!Directory.Exists(from))continue;
    Plain(from);
    var target=Directory.CreateDirectory(Path.Combine(stage,dir));
    foreach(string file in Directory.GetFiles(from)){
     var name=Path.GetFileName(file);
     if(dir==""&&!name.EndsWith(".bat",StringComparison.OrdinalIgnoreCase))continue;
     Plain(file);
     File.Copy(file,Path.Combine(target.FullName,name));
    }
   }
   Directory.Move(stage,dest);
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 static void EnableRecovery(bool enable){
  if(!admin)throw new Exception("Требуются права администратора.");
  dynamic service=Scheduler(),folder=service.GetFolder(@"\");
  if(!enable){
   try{folder.DeleteTask(TaskName,0);}catch(FileNotFoundException){}
   Registry.SetValue(Prefs,"Recovery",0);return;
  }
  Verify();ValidateFolder();
  Directory.CreateDirectory(AppDir);Plain(AppDir);
  bool migrate=!ProtectedFolder;
  Plain(root);
  if(File.Exists(Worker))Plain(Worker);
  File.Copy(exe,Worker,true);
  dynamic job=service.NewTask(0);
  job.RegistrationInfo.Description="Zap App. Проверка и восстановление профиля Zapret только по запросу приложения.";
  job.Principal.UserId=Identity;
  job.Principal.LogonType=3;
  job.Principal.RunLevel=1;
  job.Settings.AllowDemandStart=true;
  job.Settings.DisallowStartIfOnBatteries=false;
  job.Settings.StopIfGoingOnBatteries=false;
  job.Settings.MultipleInstances=2;
  job.Settings.ExecutionTimeLimit="PT0S";
  dynamic action=job.Actions.Create(0);
  action.Path=Worker;action.Arguments="--repair";action.WorkingDirectory=AppDir;
  folder.RegisterTaskDefinition(TaskName,job,6,Identity,null,3,null);
  if(migrate){
   try{
    CopyApproved(ProtectedCopy);
    ConnectFolder(ProtectedCopy);
   }catch{folder.DeleteTask(TaskName,0);throw;}
  }
  Registry.SetValue(Prefs,"Recovery",1);
 }
 static int RunRecovery(){
  dynamic job=Scheduler().GetFolder(@"\").GetTask(TaskName);
  dynamic run=job.Run(null);
  for(int i=0;i<600;i++){
   Thread.Sleep(500);
   if(job.State!=4&&job.State!=2)return (int)job.LastTaskResult;
  }
  return 1;
 }
 static int Repair(){
  if(!admin||!String.Equals(exe,Worker,StringComparison.OrdinalIgnoreCase))return 1;
  root=ServiceFolder(Reg("ImagePath"));
  if(!Ready()||!RecoveryEnabled||!Watch||!Running||CallInProgress())return 2;
  Plain(AppDir);Plain(root);Plain(P("bin"));Plain(P("lists"));Plain(P("utils"));
  if(Directory.Exists(P("lua")))Plain(P("lua"));
  var previous=Current;
  var command=Reg("ImagePath");
  // Reconfirm in the worker as well. It never takes a path or a command from the tray.
  var failed=ConfirmFailure(()=>Task.Run(()=>Measure(previous)),Internet,()=>Task.Delay(15000)).GetAwaiter().GetResult();
  if(failed<=0||!Watch||!Running||CallInProgress()||Reg("ImagePath")!=command)return 2;
  string chosen=null;
  Scan((i,n,r)=>{if(r!=null&&Usable(r))chosen=n;},CancellationToken.None,
   ()=>chosen!=null||CallInProgress()||!Watch,previous);
  if(chosen==null||CallInProgress()||!Watch||!Running||Reg("ImagePath")!=command)return 1;
  if(Usable(Measure(previous)))return 2;
  bool boot=Boot;
  Apply(chosen,true,boot);
  if(Usable(Measure(chosen))&&Running)return 0;
  Apply(previous,true,boot);
  return 1;
 }
 void RecoveryClick(){
  if(!Access("recovery"))return;
  bool enable=Convert.ToInt32(Registry.GetValue(Prefs,"Recovery",0))==0;
  string copy=ProtectedFolder?"":"\nСборка будет скопирована в Program Files. Служба переключится на копию с коротким перерывом связи. Исходная папка останется на месте.";
  if(!Ask(enable?"Разрешить автоматическую смену профиля после подтверждённого сбоя? В планировщике Windows появится задание Zap App Recovery с правами администратора только для восстановления по запросу приложения."+copy:"Удалить задание автоматического восстановления? Проверки останутся включены."))return;
  Work(()=>{EnableRecovery(enable);return enable?"Автовосстановление настроено.":"Автовосстановление отключено.";},"Настраиваем восстановление…");
 }
}
