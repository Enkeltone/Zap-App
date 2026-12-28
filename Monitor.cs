using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Security.Principal;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Zap {
 const string Prefs=@"HKEY_CURRENT_USER\Software\ZapApp";
 static string Identity {get{return WindowsIdentity.GetCurrent().User.Value;}}
 static string WakeName {get{return @"Local\ZapApp.Open."+Identity;}}
 static bool Login {get{return Registry.GetValue(RunKey,"Zap App",null)!=null;}}
 static bool Watch {get{return Convert.ToInt32(Registry.GetValue(Prefs,"Hourly",1)??1)!=0;}}
 Forms.NotifyIcon tray;
 System.Drawing.Icon appIcon;
 DispatcherTimer hourly,visibleTimer,graphTimer;
 CancellationTokenSource pending;
 bool exitNow,repairing,watching;
 DateTime pausedUntil;
 string monitorInfo="Проверка ещё не выполнялась";
 System.Windows.Controls.TextBlock monitorLabel;
 EventWaitHandle wake;
 RegisteredWaitHandle incomingOpen;
 bool VisiblePage {get{return w.IsVisible&&w.WindowState!=WindowState.Minimized;}}
 void SyncActivity(){
  if(visibleTimer==null)return;
  if(VisiblePage)visibleTimer.Start();else visibleTimer.Stop();
  if(VisiblePage&&page==0&&graph!=null){
   if(!graphTimer.IsEnabled){graphTimer.Start();Sample();}
  }else{
   graphTimer.Stop();last=null;traffic.Clear();
  }
 }
 void OpenWindow(){
  if(exitNow)return;
  if(!w.IsVisible){
   if(!busy&&page!=2)Show(page);
   w.Show();
  }
  if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
  w.Activate();SyncActivity();
 }
 void ExitApp(){
  if(busy||repairing){if(cancel.IsVisible)stop.Cancel();return;}
  exitNow=true;CancelMonitor();w.Close();
 }
 void CancelMonitor(){if(pending!=null)pending.Cancel();}
 void MonitorStatus(string text){
  monitorInfo=DateTime.Now.ToString("HH:mm")+"   "+text;
  if(monitorLabel!=null)monitorLabel.Text=monitorInfo;
  if(tray!=null)tray.Text="Zap App · "+text.Substring(0,Math.Min(50,text.Length));
 }
 void PrepareTray(bool silent){
  appIcon=System.Drawing.Icon.ExtractAssociatedIcon(exe);
  var context=new Forms.ContextMenuStrip();
  context.Items.Add("Открыть Zap App",null,(o,e)=>OpenWindow());
  var pause=context.Items.Add("Пауза на 2 часа");
  pause.Click+=(o,e)=>{
   if(repairing)return;
   bool resume=pausedUntil>DateTime.UtcNow;
   pausedUntil=resume?DateTime.MinValue:DateTime.UtcNow.AddHours(2);
   CancelMonitor();
   MonitorStatus(resume?"Проверки включены":"Пауза до "+pausedUntil.ToLocalTime().ToString("HH:mm"));
  };
  var quit=context.Items.Add("Выход",null,(o,e)=>ExitApp());
  context.Opening+=(o,e)=>{
   pause.Text=pausedUntil>DateTime.UtcNow?"Возобновить проверки":"Пауза на 2 часа";
   pause.Enabled=Watch&&!repairing;quit.Enabled=!busy&&!repairing;
  };
  tray=new Forms.NotifyIcon{Icon=appIcon,Text="Zap App",ContextMenuStrip=context,Visible=true};
  tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left)OpenWindow();};
  wake=new EventWaitHandle(false,EventResetMode.AutoReset,WakeName);
  incomingOpen=ThreadPool.RegisterWaitForSingleObject(wake,(o,t)=>w.Dispatcher.BeginInvoke(new Action(OpenWindow)),null,Timeout.Infinite,false);
  w.IsVisibleChanged+=(o,e)=>SyncActivity();
  w.StateChanged+=(o,e)=>SyncActivity();
  w.Closing+=(o,e)=>{
   if(exitNow)return;
   e.Cancel=true;
   w.Hide();
  };
  w.Closed+=(o,e)=>{
   exitNow=true;CancelMonitor();
   incomingOpen.Unregister(null);wake.Dispose();
   hourly.Stop();visibleTimer.Stop();graphTimer.Stop();
   tray.Visible=false;tray.Dispose();tray=null;context.Dispose();appIcon.Dispose();
  };
  visibleTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  visibleTimer.Tick+=(o,e)=>{
   if(!busy&&!repairing&&Ready()){
    bool was=active;Status();
    if(was!=active||(live!=null&&Current!=live.Name)){live=null;if(page==0)Show(0);}
   }
  };
  StartTraffic();
  hourly=new DispatcherTimer{Interval=silent?TimeSpan.FromSeconds(30):TimeSpan.FromHours(1)};
  hourly.Tick+=(o,e)=>{hourly.Interval=TimeSpan.FromHours(1);MonitorTick();};
  hourly.Start();
 }
 // A failure must affect the same primary host twice. Auxiliary hosts alone never trigger changes.
 static int Failures(Result r){return (r.Times[0]<0?1:0)|(r.Times[1]<0?2:0);}
 static async Task<bool> Internet(){
  var tests=await Task.WhenAll(Probe("www.microsoft.com"),Probe("github.com"));
  return tests.Any(t=>t>=0);
 }
 static async Task<int> ConfirmFailure(Func<Task<Result>> check,Func<Task<bool>> internet,Func<Task> wait){
  int first=Failures(await check());
  if(first==0)return 0;
  await wait();
  int failed=first&Failures(await check());
  if(failed==0)return 0;
  return await internet()?failed:-1;
 }
 async void MonitorTick(){
  if(!Watch||watching||busy||repairing||exitNow||DateTime.UtcNow<pausedUntil)return;
  watching=true;
  var run=pending=new CancellationTokenSource();
  try{
   if(!Ready()||!Running){MonitorStatus("Служба выключена");return;}
   string name=Current,command=Reg("ImagePath");
   if(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()){MonitorStatus("Сеть недоступна");return;}
   Result latestCheck=null;
   int failure=await ConfirmFailure(async ()=>{
    run.Token.ThrowIfCancellationRequested();
    return latestCheck=await Task.Run(()=>Measure(name));
   },Internet,()=>Task.Delay(TimeSpan.FromSeconds(15),run.Token));
   if(run.IsCancellationRequested||busy||!Running||Reg("ImagePath")!=command)return;
   live=latestCheck;
   if(VisiblePage&&page==0)Show(0);
   if(failure==0){MonitorStatus("Связь проверена");return;}
   if(failure<0){MonitorStatus("Интернет не подтверждён");return;}
   if(!RecoveryEnabled){MonitorStatus("Проблема связи · профиль сохранён");return;}
   if(CallInProgress()){MonitorStatus("Идёт разговор · смена отложена");return;}
   repairing=true;
   body.IsEnabled=menu.IsEnabled=top.IsEnabled=false;
   MonitorStatus("Проверяем резервные профили");
   int code=await Task.Run(()=>RunRecovery());
   live=null;
   MonitorStatus(code==0?"Связь восстановлена":code==2?"Смена профиля не требуется":"Профиль не изменён · проверьте связь");
   if(VisiblePage&&page!=2)Show(page);
  }catch(OperationCanceledException){}
  catch(Exception){if(!exitNow)MonitorStatus("Проверка не завершена");}
  finally{
   if(repairing){body.IsEnabled=menu.IsEnabled=top.IsEnabled=true;repairing=false;}
   pending=null;run.Dispose();watching=false;
  }
 }
}
