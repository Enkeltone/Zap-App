#if TEST
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Zap{
 static void MonitorTests(){
  for(int first=0;first<4;first++)for(int second=0;second<4;second++)foreach(bool internet in new[]{false,true}){
   int tries=0,waits=0,connections=0;
   var code=ConfirmFailure(()=>{
    var failure=tries++==0?first:second;
    return System.Threading.Tasks.Task.FromResult(new Result{Times=new[]{(failure&1)==1?-1:40,(failure&2)==2?-3:30,-1,-1}});
   },()=>{connections++;return System.Threading.Tasks.Task.FromResult(internet);},
    ()=>{waits++;return System.Threading.Tasks.Task.FromResult(true);}).GetAwaiter().GetResult();
   int overlap=first&second;
   if(tries!=(first==0?1:2)||waits!=tries-1||connections!=(overlap==0?0:1)||code!=(overlap==0?0:internet?overlap:-1))throw new Exception("Monitor validation");
  }
  File.WriteAllText("monitor.log","32/32 checks passed");
 }
 void TrayTests(){
  int step=0;
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(700)};
  timer.Tick+=(s,e)=>{
   try{
    File.AppendAllText("tray.log",String.Format("{0} visible={1} graph={2} status={3} watch={4}\n",step,w.IsVisible,graphTimer.IsEnabled,visibleTimer.IsEnabled,hourly.IsEnabled));
    if(!hourly.IsEnabled||!tray.Visible)throw new Exception("Tray missing");
    if(step==0||step==2){
     if(w.IsVisible||graphTimer.IsEnabled||visibleTimer.IsEnabled)throw new Exception("Background UI running");
     if(step==0&&hourly.Interval.TotalSeconds!=30)throw new Exception("Login delay");
     wake.Set();
    }else if(step==1||step==3){
     if(!w.IsVisible||!visibleTimer.IsEnabled||!graphTimer.IsEnabled)throw new Exception("Window hidden");
     if(step==1)w.Close();else Show(2);
    }else if(step==4){
     if(graphTimer.IsEnabled)throw new Exception("Chart on settings");
     timer.Stop();File.AppendAllText("tray.log","PASS");ExitApp();
    }
    step++;
   }catch(Exception ex){File.AppendAllText("tray.log",ex.ToString());timer.Stop();ExitApp();}
  };
  timer.Start();
 }
 static void TestPower(FrameworkElement root){
  var button=(FrameworkElement)root.FindName("PowerButton");
  if(button==null)button=FindButton(root);
  if(button==null)throw new Exception("No power control");
  int checkedPoints=0;int misses=0;
  for(int x=-43;x<=43;x++)for(int y=-43;y<=43;y++){
   if(x*x+y*y>=44*44)continue;
   Point p=button.TranslatePoint(new Point(x+44,y+44),root);
   var target=root.InputHitTest(p) as DependencyObject;
   while(target!=null&&target!=button)target=VisualTreeHelper.GetParent(target);
   if(target==null){misses++;continue;}
   checkedPoints++;
  }
  File.AppendAllText("power.log",root.ActualWidth+" "+checkedPoints+" OK "+misses+" missed\n");
  if(misses>0&&root.IsVisible)throw new Exception("Missed clicks "+misses);
 }
 static FrameworkElement FindButton(DependencyObject node){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
   var c=VisualTreeHelper.GetChild(node,i);
   var e=c as FrameworkElement;
   if(e!=null&&e.Name=="PowerButton")return e;
   var hit=FindButton(c);if(hit!=null)return hit;
  }
  return null;
 }
 static void SelfTest(){
  MonitorTests();
  root=ServiceFolder(Reg("ImagePath"));
  Verify();
  ValidateFolder();
  if(ServiceFolder("\"C:\\Test Folder\\bin\\winws2.exe\" --wf-tcp-out=80")!=@"C:\Test Folder")throw new Exception("Service folder");
  var partialResult=new Result{Name="partial",Times=new[]{-3,2,3,1}};
  var good=new Result{Name="ok",Times=new[]{100,80,-3,-3}};
  var best=new Result{Name="best",Times=new[]{300,300,300,300}};
  if(Winner(new[]{partialResult})!=null||Winner(new[]{partialResult,good})!=good||Winner(new[]{good,best})!=best)throw new Exception("Selection");
  if(File.Exists("inspect.zip")){
   var initial=root;
   root=Path.GetFullPath("first run "+Guid.NewGuid().ToString("N"));
   Unpack("inspect.zip",root);ValidateFolder();InitLists();
   if(Profiles.Length!=24||!Read("lists/list-exclude-user.txt").Contains("domain.example.abc"))throw new Exception("Bundle");
   Directory.Delete(root,true);
   root=initial;
  }
  var sample=new Result{Name=Current,Times=new[]{101,99,-1,-3}};
  var js=new System.Web.Script.Serialization.JavaScriptSerializer();
  var roundtrip=js.Deserialize<Result[]>(js.Serialize(new[]{sample})).Single();
  if(roundtrip.Count!=2||roundtrip.Avg!=100)throw new Exception("Results cache");
  if(Ports("1,10-15,65535")!="1,10-15,65535")throw new Exception("Ports");
  foreach(var bad in new[]{"65536","0","9-1","3-","1,,5"}){
   bool rejected=false;
   try{Ports(bad);}catch{rejected=true;}
   if(!rejected)throw new Exception("Invalid port accepted");
  }
  string log=VersionText+" "+Current+"\n";
  foreach(var n in Profiles)log+=n+" "+Args(n).Length+"\n";
  var r=Latest();log+=r.tag_name+"\n";
  var dest=Path.GetFullPath("test-"+Guid.NewGuid().ToString("N"));
  if(File.Exists("inspect.zip")){
   Extract("inspect.zip",dest,r.assets.Single(x=>x.browser_download_url.EndsWith(".zip")).digest);
   root=Prepare(dest,r.tag_name.TrimStart('v'));
   foreach(var n in Profiles)log+=n+" "+Args(n).Length+"\n";
   foreach(var mode in new[]{"disabled","ws-disorder","ws-disorder2","ws-fake"}){
    File.WriteAllText(P(WS),"mode="+mode);
    string a=Args(Current);
    if(a.Contains("GooglevideoWS")!=(mode!="disabled"))throw new Exception(mode);
   }
   File.WriteAllText(P(Game),"mode=all\r\ntcp=1234-5678\r\nudp=4532");
   if(!Args(Current).Contains("1234-5678")||!Args(Current).Contains("4532"))throw new Exception("Game");
   Directory.Delete(dest,true);
  }
  log+=Measure("check").Summary;
  File.WriteAllText("verify.log",log);
 }
 void Preview(){
  for(int i=0;i<4;i++){
   Show(i);
   var e=(FrameworkElement)w.Content;
   if(i==0&&Ready()&&e.IsVisible){
    foreach(int width in new[]{805,920,1230}){
     e.Measure(new Size(width,650));e.Arrange(new Rect(0,0,width,650));e.UpdateLayout();
     TestPower(e);
    }
   }
   e.Measure(new Size(920,650));e.Arrange(new Rect(0,0,920,650));e.UpdateLayout();
   var bitmap=new RenderTargetBitmap(920,650,96,96,PixelFormats.Pbgra32);
   var vis=new DrawingVisual();
   using(var ctx=vis.RenderOpen()){ctx.DrawRectangle(w.Background,null,new Rect(0,0,920,650));ctx.DrawRectangle(new VisualBrush(e),null,new Rect(0,0,920,650));}
   bitmap.Render(vis);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
   using(var s=File.Create("preview"+i+".png"))png.Save(s);
  }
 }
}
#endif
