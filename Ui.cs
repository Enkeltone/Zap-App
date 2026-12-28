using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class Zap {
 static string exe=Assembly.GetExecutingAssembly().Location;
 static bool admin=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
 static string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZapApp");
 static string cache=Path.Combine(data,"results.json");
 static readonly string[] tabs={"Обзор","Профили","Настройки","Обновления"};
 const string ink="#202125",muted="#71727B",white="#FFFFFF",soft="#EFEFF2",green="#167357";
 Window w;
 T Get<T>(string n) where T:FrameworkElement{return (T)w.FindName(n);}
 StackPanel body,menu;
 Button top,cancel;
 TextBlock note;
 ProgressBar progress;
 int page;
 bool busy,active;
 CancellationTokenSource stop;
 List<Result> scores=new List<Result>();
 Result live;
 Release latest;
 string updates="Проверяем версию…";
 string date="";
 static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static TextBlock Text(string s,double size=14,string color=ink,bool bold=false){
  return new TextBlock{Text=s,FontSize=size,Foreground=Color(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 }
 static TextBlock Icon(string s,double size=17,string color=ink){
  var t=Text(s,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
 }
 static StackPanel Stack(params UIElement[] children){
  var p=new StackPanel();foreach(var e in children)p.Children.Add(e);return p;
 }
 static StackPanel Line(params UIElement[] children){
  var p=Stack(children);p.Orientation=Orientation.Horizontal;return p;
 }
 static T Gap<T>(T e,double x=0,double y=0) where T:FrameworkElement{e.Margin=new Thickness(x,y,0,0);return e;}
 static DockPanel Pair(UIElement left,FrameworkElement right){
  var p=new DockPanel();DockPanel.SetDock(right,Dock.Right);right.VerticalAlignment=VerticalAlignment.Center;
  p.Children.Add(right);p.Children.Add(left);return p;
 }
 static Border Card(UIElement e,int pad=18,string bg=white){
  return new Border{Background=Color(bg),BorderThickness=new Thickness(1),BorderBrush=Color(bg==white?"#E6E6E9":bg),CornerRadius=new CornerRadius(16),Padding=new Thickness(pad),Child=e,Margin=new Thickness(0,0,0,12)};
 }
 static Button Btn(object title,Action click,bool dark=false){
  var b=new Button{Content=title,Background=Color(dark?ink:soft),Foreground=Color(dark?white:ink),VerticalAlignment=VerticalAlignment.Center};
  b.Click+=(o,e)=>click();return b;
 }
 void Add(params UIElement[] es){foreach(var e in es)body.Children.Add(e);}
 bool Ask(string s){return MessageBox.Show(w,s,"Zap App",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
 void Error(Exception e){MessageBox.Show(w,e.Message+(e.InnerException==null?"":"\n"+e.InnerException.Message),"Zap App",MessageBoxButton.OK,MessageBoxImage.Warning);}
 static string Label(string n){return n=="general"?"General":n.Replace("general (","").TrimEnd(')');}
 void Status(){
  active=Running;
  Get<TextBlock>("version").Text="Zapret  "+VersionText+(Newer?"   ↑":"");
  Get<TextBlock>("connection").Text=active?"●   Служба работает":"○   Служба остановлена";
  Get<TextBlock>("connection").Foreground=Color(active?green:muted);
 }
 void Show(int index){
  graph=null;
  monitorLabel=null;
  if(!Ready()){Welcome();SyncActivity();return;}
  top.Visibility=Visibility.Visible;
  page=index;Status();menu.Children.Clear();body.Children.Clear();
  Get<ScrollViewer>("scroll").ScrollToTop();
  Get<TextBlock>("heading").Text=tabs[index];
  for(int i=0;i<4;i++){
   int tab=i;
   var b=Btn(Line(Icon(new[]{"\uE80F","\uE8FD","\uE713","\uE895"}[i]),Gap(Text(tabs[i],14,ink,i==index),12)),()=>Show(tab));
   b.Background=Color(index==i?white:"#F0F0F2");b.HorizontalContentAlignment=HorizontalAlignment.Left;
   b.Padding=new Thickness(13,12,8,12);b.Margin=new Thickness(0,0,0,5);menu.Children.Add(b);
  }
  top.Content=new[]{"Проверить связь","Проверить все","Открыть папку","Проверить версию"}[index];
  if(index==0)Home();if(index==1)ListProfiles();if(index==2)Settings();if(index==3)Updates();
  SyncActivity();
 }
 async void Work(Func<string> job,string message,bool scan=false,Action done=null){
  if(busy||repairing)return;
  CancelMonitor();
  busy=true;body.IsEnabled=top.IsEnabled=menu.IsEnabled=Get<Button>("access").IsEnabled=false;
  note.Text=message;
  progress.Visibility=Visibility.Visible;progress.IsIndeterminate=!scan;progress.Value=0;
  if(scan){stop=new CancellationTokenSource();cancel.Visibility=Visibility.Visible;}
  bool ok=false;
  try{note.Text=await Task.Run(job);ok=true;}
  catch(OperationCanceledException){note.Text="Проверка отменена. Исходное состояние службы восстановлено.";}
  catch(Exception ex){note.Text="Операция не завершена. "+ex.Message;if(VisiblePage)Error(ex);}
  finally{
   busy=false;body.IsEnabled=top.IsEnabled=menu.IsEnabled=Get<Button>("access").IsEnabled=true;
   progress.Visibility=cancel.Visibility=Visibility.Collapsed;Show(page);
  }
  if(ok&&done!=null)done();
 }
 bool Access(string action=""){
  if(admin)return true;
  try{
   Process.Start(new ProcessStartInfo(exe,"--admin "+page+" "+action){Verb="runas",UseShellExecute=true});
   ExitApp();
  }catch{note.Text="Для изменения службы нужны права администратора.";}
  return false;
 }
 void Check(){Work(()=>{live=Measure(Current);return "HTTPS   ·   "+DateTime.Now.ToString("HH:mm:ss")+"   ·   "+live.Summary;},"Проверяем доступность сайтов…");}
 async void InitialCheck(){
  string n=Current;
  bool was=active;
  note.Text="Проверяем доступность сайтов…";
  var result=await Task.Run(()=>Measure(n));
  if(busy||live!=null||was!=active||n!=Current||!w.IsVisible)return;
  live=result;
  note.Text="HTTPS   ·   "+DateTime.Now.ToString("HH:mm:ss")+"   ·   "+live.Summary;
  if(page==0)Show(0);
 }
 void Switch(string n){
  if(!Access("switch "+Array.IndexOf(Profiles,n)))return;
  Work(()=>{Apply(n,true,Boot);live=Measure(n);return "Включён "+Label(n)+"   ·   "+live.Summary;},"Применяем профиль…");
 }
 void Toggle(){
  if(!Access("toggle"))return;
  bool on=!Running;
  Work(()=>{Verify();Power(on);live=on?Measure(Current):null;return on?"Служба запущена   ·   "+live.Summary:"Служба остановлена.";},on?"Запускаем…":"Останавливаем…");
 }
 Result Best {get{var names=Profiles;return Winner(scores.Where(x=>names.Contains(x.Name)));}}
 static bool Usable(Result r){return r.Times[0]>=0&&r.Times[1]>=0;}
 static Result Winner(System.Collections.Generic.IEnumerable<Result> results){
  return results.Where(Usable).OrderByDescending(x=>x.Count).ThenBy(x=>x.Avg).FirstOrDefault();
 }
 void Test(bool confirmed=false,bool auto=false){
  if(!confirmed&&!Ask("Zap App временно остановит службу и по очереди запустит профили. Возможны перерывы связи на 1–3 минуты. После теста вернётся прежний профиль. Продолжить?"))return;
  if(!Access("test"))return;
  Show(1);
  int total=Profiles.Length;
  var list=new List<Result>();
  Work(()=>{
   if(auto){
    for(int attempt=0;attempt<20&&!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();attempt++){
     if(stop.Token.WaitHandle.WaitOne(1000))stop.Token.ThrowIfCancellationRequested();
    }
    if(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())return "Сеть недоступна. Состояние службы сохранено.";
   }
   Scan((i,name,r)=>{
    if(r!=null)list.Add(r);
    w.Dispatcher.Invoke(new Action(()=>{note.Text=(i+1)+" / "+total+"     "+Label(name)+(r==null?"":"     "+r.Summary);progress.Value=100.0*(i+(r==null?0:1))/total;}));
   },stop.Token);
   stop.Token.ThrowIfCancellationRequested();
   scores=list;date=DateTime.Now.ToString("dd.MM  HH:mm");live=null;
   File.WriteAllText(cache,new JavaScriptSerializer().Serialize(scores));
   if(auto){
    var best=Winner(list);
    if(best==null)return "Нет профиля с ответом и Discord, и YouTube. Исходное состояние сохранено.";
    var previous=Current;bool wasOn=Running;
    stop.Token.ThrowIfCancellationRequested();
    var candidates=new List<Result>(list);
    for(int attempt=0;attempt<3&&best!=null;attempt++){
     w.Dispatcher.Invoke(new Action(()=>{cancel.Visibility=Visibility.Collapsed;note.Text="Подключаем "+Label(best.Name)+"…";}));
     if(previous!=best.Name||!wasOn)Apply(best.Name,true,Boot);
     live=Measure(best.Name);
     if(Usable(live)&&Running)return "Автоматически включён "+Label(best.Name)+"   ·   "+live.Summary;
     if(previous!=best.Name||!wasOn)Apply(previous,wasOn,Boot);
     live=null;
     candidates.Remove(best);best=Winner(candidates);
    }
    return "Повторная проверка не прошла. Возвращено исходное состояние.";
   }
   return Best==null?"Нет профиля с ответом и Discord, и YouTube.":"Проверка завершена. Выберите профиль, чтобы включить его.";
  },"Готовим проверку…",true,()=>{if(auto)Show(0);});
 }
 async void Refresh(){
  updates="Проверяем версию…";
  try{latest=await Task.Run(()=>Latest());updates=Newer?"Доступна версия "+latest.tag_name:"Установлена актуальная версия";}
  catch{latest=null;updates="Не удалось связаться с GitHub. Повторите проверку.";}
  if(!busy&&page==3)Show(3);
  if(!busy&&Newer&&page!=3) Get<TextBlock>("version").Text="Zapret  "+VersionText+"   ↑";
 }
 bool Newer {get{return latest!=null&&new Version(latest.tag_name.TrimStart('v'))>new Version(VersionText);}}
 void Start(string[] args){
  Directory.CreateDirectory(data);
  root=ServiceFolder(Reg("ImagePath"))??root;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))w=(Window)XamlReader.Load(stream);
  body=Get<StackPanel>("body");menu=Get<StackPanel>("menu");note=Get<TextBlock>("note");progress=Get<ProgressBar>("progress");top=Get<Button>("top");cancel=Get<Button>("cancel");
  cancel.Click+=(o,e)=>stop.Cancel();
  Get<Button>("access").Visibility=Visibility.Collapsed;
  Get<Button>("access").Click+=(o,e)=>Access();
  top.Click+=(o,e)=>{if(page==0)Check();else if(page==1)Test();else if(page==2)Process.Start("explorer.exe","\""+root+"\"");else{Refresh();Show(3);}};
  if(File.Exists(cache))try{scores=new JavaScriptSerializer().Deserialize<List<Result>>(File.ReadAllText(cache));date=File.GetLastWriteTime(cache).ToString("dd.MM  HH:mm");}catch{scores=new List<Result>();}
  bool silent=args.Contains("--auto");
  if(!silent)Show(args.Length>1&&args[0]=="--admin"?int.Parse(args[1]):0);
#if TEST
  if(args.Contains("--welcome"))root=Path.GetTempPath();
  if(args.Contains("--preview")){Preview();return;}
#endif
  var app=new Application{MainWindow=w,ShutdownMode=ShutdownMode.OnMainWindowClose};
  app.SessionEnding+=(o,e)=>exitNow=true;
  PrepareTray(silent);
#if TEST
  if(args.Contains("--tray-test"))TrayTests();
#endif
  w.ContentRendered+=(sender,eventArgs)=>{
  if(timerStarted)return;
  timerStarted=true;
  SyncActivity();
  if(args.Contains("pick")||args.Contains("bundle")){Pick(args.Contains("bundle"));return;}
  if(!Ready())return;
  Refresh();
  if(args.Contains("recovery"))RecoveryClick();
  else if(args.Contains("test"))Test(true);
  else if(args.Contains("toggle"))Toggle();
  else if(args.Contains("switch"))Switch(Profiles[int.Parse(args.Last())]);
  else if(page==0)InitialCheck();
#if TEST
  if(args.Contains("--smoke")){
   var smoke=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
   smoke.Tick+=(o,e)=>{
    if(busy||live==null||updates=="Проверяем версию…"||(args.Contains("--traffic")&&traffic.Count<18))return;
    smoke.Stop();
    File.WriteAllText("smoke.log",note.Text+" "+updates);
    Preview();
    ExitApp();
   };smoke.Start();
  }
#endif
  };
  if(!silent)w.Show();
  app.Run();
 }
 bool timerStarted;
 [STAThread] static void Main(string[] args){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  try{
#if TEST
   if(args.Contains("--verify")){SelfTest();return;}
#endif
   if(args.Contains("--repair")){Environment.ExitCode=Repair();return;}
   if(args.Contains("--enable-recovery")&&admin){
    root=ServiceFolder(Reg("ImagePath"));
    EnableRecovery(true);
    Microsoft.Win32.Registry.SetValue(Prefs,"Hourly",1);
    return;
   }
   bool auto=args.Contains("--auto");
   if(!args.Contains("--admin")){
    try{using(var signal=EventWaitHandle.OpenExisting(WakeName,EventWaitHandleRights.Modify)){if(!auto)signal.Set();return;}}
    catch(WaitHandleCannotBeOpenedException){}
    catch(UnauthorizedAccessException){if(auto)return;}
   }
   bool first;
   using(var mutex=new Mutex(true,admin?"ZapApp.2.Admin":"ZapApp.2.View",out first)){
    if(!first)return;
    new Zap().Start(args);
   }
  }catch(Exception e){
#if TEST
   if(args.Contains("--verify")||args.Contains("--preview")||args.Contains("--smoke")){File.WriteAllText("error.log",e.ToString());return;}
#endif
   if(args.Contains("--repair")||args.Contains("--auto")){Environment.ExitCode=1;return;}
   Environment.ExitCode=1;
   MessageBox.Show(e.Message,"Zap App");
  }
 }
}
