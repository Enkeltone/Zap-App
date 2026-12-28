using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Zap {
 const string incoming="#12856F",outgoing="#7067C8";
 class Reading{
  public string Id,Name;
  public long Received,Sent;
  public double Time,Down,Up;
  public DateTime At;
 }
 static Reading Counters(){
  var n=NetworkInterface.GetAllNetworkInterfaces()
   .Where(x=>x.OperationalStatus==OperationalStatus.Up && (x.NetworkInterfaceType==NetworkInterfaceType.Ethernet||x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211||x.NetworkInterfaceType==NetworkInterfaceType.GigabitEthernet))
   .OrderByDescending(x=>x.GetIPProperties().GatewayAddresses.Count>0).ThenByDescending(x=>x.Speed).FirstOrDefault();
  if(n==null)return null;
  var io=n.GetIPStatistics();
  return new Reading{Id=n.Id,Name=n.Name,Received=io.BytesReceived,Sent=io.BytesSent,Time=(double)Stopwatch.GetTimestamp()/Stopwatch.Frequency,At=DateTime.Now};
 }
 readonly List<Reading> traffic=new List<Reading>();
 Reading last;
 Canvas graph;
 TextBlock downText,upText,adapter,scaleText,startText;
 double interval=10;
 bool sampling;
 async void Sample(){
  if(sampling||!VisiblePage||graph==null)return;
  sampling=true;
  Reading now=null;
  try{now=await Task.Run(()=>Counters());}catch(NetworkInformationException){}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
  finally{sampling=false;}
  if(!VisiblePage||graph==null)return;
  if(last==null||now==null||now.Id!=last.Id||now.Time-last.Time>4||now.Received<last.Received||now.Sent<last.Sent)traffic.Clear();
  else if(now.Time>last.Time){
   double elapsed=now.Time-last.Time;
   now.Down=(now.Received-last.Received)*8.0/elapsed;
   now.Up=(now.Sent-last.Sent)*8.0/elapsed;
   traffic.Add(now);traffic.RemoveAll(r=>now.Time-r.Time>60);
  }
  last=now;DrawTraffic();
 }
 void StartTraffic(){
  graphTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  graphTimer.Tick+=(o,e)=>Sample();
 }
 static string Rate(double bps){
  if(bps<1000)return bps.ToString("0")+" бит/с";
  if(bps<1000000)return (bps/1000).ToString("0.#")+" Кбит/с";
  if(bps<1000000000)return (bps/1000000).ToString("0.##")+" Мбит/с";
  return (bps/1000000000).ToString("0.##")+" Гбит/с";
 }
 Border TrafficCard(){
  downText=Text("—",14,incoming,true);upText=Text("—",14,outgoing,true);
  adapter=Text("",12,muted);adapter.MaxWidth=185;adapter.TextWrapping=TextWrapping.NoWrap;adapter.TextTrimming=TextTrimming.CharacterEllipsis;
  var legend=Line(Text("↓  ",17,incoming,true),downText,Gap(Text("↑  ",17,outgoing,true),18),upText);
  legend.ToolTip="↓ Приём     ↑ Отправка";
  var header=Pair(Line(Text("Сеть",16,ink,true),Gap(adapter,10)),legend);
  graph=new Canvas{Height=63,Background=Brushes.Transparent,ClipToBounds=true,Margin=new Thickness(0,7,0,1)};
  graph.SizeChanged+=(o,e)=>DrawTraffic();
  graph.ToolTip="Скорость на сетевом адаптере для всех приложений";
  graph.MouseMove+=(o,e)=>{
   if(traffic.Count==0)return;
   if(graph!=o)return;
   double time=last.Time-interval+interval*e.GetPosition(graph).X/Math.Max(1,graph.ActualWidth);
   var sample=traffic.OrderBy(r=>Math.Abs(r.Time-time)).First();
   graph.ToolTip=Math.Abs(sample.Time-time)>1.5?"Нет данных":sample.At.ToString("HH:mm:ss")+"    ↓ "+Rate(sample.Down)+"    ↑ "+Rate(sample.Up);
  };
  scaleText=Text("",11,muted);
  var footer=new Grid();
  startText=Text("−10 с",11,muted);
  footer.Children.Add(Pair(startText,Text("Сейчас",11,muted)));
  footer.Children.Add(scaleText);
  var card=Card(Stack(header,graph,footer));
  card.Padding=new Thickness(18,10,18,9);
  DrawTraffic();return card;
 }
 void DrawTraffic(){
  if(graph==null)return;
  interval=traffic.Count<2?10:Math.Min(60,Math.Max(10,Math.Ceiling(last.Time-traffic[0].Time)));
  startText.Text="−"+interval+" с";
  adapter.Text=last==null?"Нет данных":last.Name;
  adapter.ToolTip="Общий трафик адаптера  ·  "+adapter.Text;
  downText.Text=traffic.Count==0?"—":Rate(last.Down);
  upText.Text=traffic.Count==0?"—":Rate(last.Up);
  double width=graph.ActualWidth-8,h=graph.Height-9;
  graph.Children.Clear();if(width<5)return;
  double peak=traffic.Select(r=>Math.Max(r.Down,r.Up)).DefaultIfEmpty(0).Max();
  double magnitude=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(1000,peak))));
  double scale=Math.Ceiling(Math.Max(1000,peak)/magnitude*2)/2*magnitude;
  scaleText.Text=traffic.Count==0?"":"Шкала до "+Rate(scale);
  scaleText.HorizontalAlignment=HorizontalAlignment.Center;
  var layer=new DrawingGroup();
  using(var dc=layer.Open()){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width+8,graph.Height));
   var divider=new Pen(Color("#E9ECF0"),1);
   for(int i=0;i<3;i++)dc.DrawLine(divider,new Point(4,4+h*i/2),new Point(4+width,4+h*i/2));
   for(int i=1;i<6;i++)dc.DrawLine(new Pen(Color("#F1F3F4"),1),new Point(4+width*i/6,4),new Point(4+width*i/6,4+h));
   if(traffic.Count>0){
    foreach(bool down in new[]{true,false}){
     var c=Color(down?incoming:outgoing) as SolidColorBrush;
     var points=traffic.Select(r=>new Point(4+width*(1-(last.Time-r.Time)/interval),4+h*(1-(down?r.Down:r.Up)/scale))).ToList();
     var path=new StreamGeometry();
     using(var g=path.Open()){
      g.BeginFigure(new Point(points[0].X,4+h),true,false);
      g.LineTo(points[0],false,false);
      for(int i=1;i<points.Count;i++){
       var a=points[i-1];var b=points[i];double dx=(b.X-a.X)*.36;
       g.BezierTo(new Point(a.X+dx,a.Y),new Point(b.X-dx,b.Y),b,true,true);
      }
      g.LineTo(new Point(points.Last().X,4+h),false,false);
     }
     var top=c.Color;top.A=62;var bottom=c.Color;bottom.A=3;
     dc.DrawGeometry(new LinearGradientBrush(top,bottom,90),new Pen(c,1.9){LineJoin=PenLineJoin.Round},path);
     dc.DrawEllipse(c,new Pen(Brushes.White,1),points.Last(),3.4,3.4);
    }
   }
  }
  layer.Freeze();
  graph.Background=new DrawingBrush(layer){Stretch=Stretch.None,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center};
 }
}
