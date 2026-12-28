using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Diagnostics;

partial class Zap {
 void Home(){
  var hero=new Grid{Height=154,ClipToBounds=true};
  foreach(int d in new[]{286,226,168,118}){
   var ring=new Ellipse{Height=d,Width=d,Stroke=Color(active?"#4E9382":"#64656D"),Opacity=1.02-d/320.0,StrokeThickness=1,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,108-d/2,0),IsHitTestVisible=false};
   if(d==118&&active)ring.Fill=Color("#193FC59F");
   hero.Children.Add(ring);
  }
  var power=Btn(Icon("\uE7E8",33,ink),Toggle);
  power.Name="PowerButton";power.Padding=new Thickness(0);
  power.Template=(ControlTemplate)w.FindResource("PowerTemplate");
  System.Windows.Automation.AutomationProperties.SetName(power,active?"Остановить Zapret":"Запустить Zapret");
  power.Background=Color(white);power.Width=power.Height=88;
  power.Clip=new EllipseGeometry(new Point(44,44),45,45);
  power.HorizontalAlignment=HorizontalAlignment.Right;power.Margin=new Thickness(0,0,64,0);power.ToolTip=active?"Остановить службу":"Запустить службу";
  Panel.SetZIndex(power,10);
  hero.Children.Add(power);
  var title=Stack(Line(Text("●",14,active?"#8CE6BC":"#AFB0B5"),Gap(Text("СЛУЖБА ZAPRET",11,"#CCCDD3",true),8)),Gap(Text(active?"Включено":"Выключено",32,white,true),0,7),
   Gap(Line(Icon("\uE8FD",15,"#C8C9CD"),Gap(Text(Label(Current),14,"#DCDDE0",true),9)),0,17));
  title.IsHitTestVisible=false;title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(27,0,202,0);hero.Children.Add(title);
  Add(Card(hero,0,ink));
  Add(TrafficCard());
  var best=Best;
  var rec=Stack(Text(best==null?"Подбор профиля":"Лучший в проверке   ·   "+Label(best.Name),16,ink,true),
    Gap(Text(best==null?Profiles.Length+" профиля   ·   Сравнение по доступности и задержке":best.Summary+"   ·   "+date,13,muted),0,5));
  var recommendation=Card(Pair(rec,Btn(best==null?"Проверить все":"К результатам",()=>{if(best==null)Test();else Show(1);},true)));
  recommendation.Padding=new Thickness(18,11,18,11);Add(recommendation);
  Add(Pair(Text("Доступность сайтов",17,ink,true),Text("HTTPS",12,muted,true)));
  var grid=new Grid{Margin=new Thickness(0,9,0,0)};
  for(int i=0;i<2;i++){grid.ColumnDefinitions.Add(new ColumnDefinition());grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});}
  string[] names={"Discord","YouTube","YouTube • картинки","Discord • шлюз"};
  for(int i=0;i<4;i++){
   int t=live==null?-9:live.Times[i];
   var row=Card(Pair(Line(Text("●",12,t==-9?"#BABBC2":t<0?"#CC7052":"#38AB80"),Gap(Text(names[i],13,ink,true),8)),Text(t==-9?"—":t==-3?"Тайм-аут":t==-4?"Ошибка 5xx":t<0?"Нет связи":t+" мс",13,muted)),14);
   row.Padding=new Thickness(15,10,15,10);row.ToolTip=hosts[i];row.Margin=new Thickness(i%2*5,0,(1-i%2)*5,7);
   Grid.SetColumn(row,i%2);Grid.SetRow(row,i/2);grid.Children.Add(row);
  }
  Add(grid);
 }
 void ListProfiles(){
  var b=Best;
  Add(Card(Stack(Text(b==null?"Сравнение профилей":"Рекомендуем   ·   "+Label(b.Name),18,white,true),
    Gap(Text(b==null?"Сначала сравниваем число ответивших сайтов, затем среднее время ответа.":"Ответили "+b.Summary+"   ·   "+date+"   ·   Выбор остаётся за вами",13,"#CECFD3"),0,6)),20,ink));
  var rows=Stack();
  var map=scores.ToDictionary(x=>x.Name);
  foreach(var n in Profiles.OrderByDescending(x=>map.ContainsKey(x)&&Usable(map[x])).ThenByDescending(x=>map.ContainsKey(x)?map[x].Count:-1).ThenBy(x=>map.ContainsKey(x)?map[x].Avg:int.MaxValue)){
   Result r;map.TryGetValue(n,out r);
   bool selected=n==Current;
   var button=Btn(selected&&active?"Активен":"Включить",()=>Switch(n),!selected&&b!=null&&n==b.Name);
   button.IsEnabled=!selected||!active;button.Width=102;button.Padding=new Thickness(8,7,8,7);
   var text=Text(r==null?"—":r.Summary,13,muted);text.Width=138;
   if(r!=null)text.ToolTip=string.Join("\n",hosts.Select((h,i)=>h+"   "+(r.Times[i]<0?"—":r.Times[i]+" мс")));
   var row=Pair(Text(Label(n),14,selected?green:ink,true),Line(text,button));
   rows.Children.Add(new Border{Child=row,Padding=new Thickness(0,9,0,9),BorderThickness=new Thickness(0,0,0,1),BorderBrush=Color(soft)});
  }
  Add(Card(rows,14));
 }
 const string RunKey=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
 static CheckBox Box(string title,bool value){return new CheckBox{Content=title,IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,10,0,3)};}
 static ComboBox Choice(string[] items,int index){
  return new ComboBox{ItemsSource=items,SelectedIndex=Math.Max(0,index),Width=200};
 }
 static TextBox Input(string value){return new TextBox{Text=value,Width=200};}
 void Settings(){
  var startup=Box("Запускать службу вместе с Windows",Boot);
  var auto=Box("Запускать Zap App в трее при входе в Windows",Login);
  var watch=Box("Проверять связь при входе и раз в час",Watch);
  monitorLabel=Gap(Text(monitorInfo,13,muted),0,9);
  var configured=Convert.ToInt32(Registry.GetValue(Prefs,"Recovery",0))==1;
  var recovery=Btn(configured?"Отключить":"Разрешить",RecoveryClick);
  var background=Card(Stack(Text("Фоновая работа",16,ink,true),auto,watch,monitorLabel,
    Gap(Pair(Text(RecoveryEnabled?"Автовосстановление включено":configured?"Сменили папку · обновите разрешение":"Автовосстановление выключено",14,ink,true),recovery),0,10),
    Gap(Text("При сбое повторяем проверку через 15 секунд. Смена профиля может прервать связь. Если Windows сообщает о работе микрофона, смену откладываем.",13,muted),0,6)));
  auto.Click+=(o,e)=>{try{SetLogin(auto.IsChecked==true);note.Text="Автозапуск сохранён.";}catch(Exception ex){auto.IsChecked=Login;Error(ex);}};
  watch.Click+=(o,e)=>{Registry.SetValue(Prefs,"Hourly",watch.IsChecked==true?1:0);CancelMonitor();MonitorStatus(Watch?"Проверки включены":"Проверки отключены");};
  Add(Card(Stack(Text("Служба Windows",16,ink,true),startup)));
  var modes=new[]{"disabled","all","tcp","udp"};
  var game=Choice(new[]{"Выключен","TCP и UDP","Только TCP","Только UDP"},Array.IndexOf(modes,Option(Game,"mode","disabled")));
  var tcp=Input(Option(Game,"tcp","1024-65535"));var udp=Input(Option(Game,"udp","1024-65535"));
  var wsModes=new[]{"disabled","ws-disorder","ws-disorder2","ws-fake"};
  var ws=Choice(wsModes,Array.IndexOf(wsModes,Option(WS,"mode","ws-disorder")));
  string ip=Read(Ip);
  int oldIp=ip.Trim()==""?2:ip.Contains("203.0.113.113/32")?0:1;
  var ips=Choice(new[]{"Выключен","Из списка","Все адреса"},oldIp);
  var reload=Box("Загрузить свежий список IPSet при сохранении",false);
  var form=Stack(Pair(Text("Игровой фильтр",15,ink,true),game),Gap(Pair(Text("Порты TCP"),tcp),0,10),Gap(Pair(Text("Порты UDP"),udp),0,10),Gap(Pair(Text("Фильтр IPSet"),ips),0,10));
  bool v2=Binary.EndsWith("2.exe");
  if(v2)form.Children.Add(Gap(Pair(Text("YouTube WS"),ws),0,10));
  form.Children.Add(reload);
  Add(Card(form));
  var binaries=Directory.GetFiles(P("bin"),"*.bin").Where(x=>!System.IO.Path.GetFileName(x).StartsWith("ACTIVE_")).ToArray();
  var choices=new[]{"Оставить текущий"}.Concat(binaries.Select(System.IO.Path.GetFileNameWithoutExtension)).ToArray();
  var targets=new[]{"bin/ACTIVE_DISCORD_UDP.bin","bin/ACTIVE_GAME_UDP.bin"};
  var selectors=targets.Select(t=>Choice(choices,1+Array.FindIndex(binaries,f=>File.Exists(P(t))&&File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(P(t)))))).ToArray();
  foreach(var sel in selectors)sel.Width=300;
  Add(Card(new Expander{Header="Шаблоны UDP",Content=Stack(Gap(Pair(Text("Discord"),selectors[0]),0,12),Gap(Pair(Text("Игры"),selectors[1]),0,10))}));
  var files=new[]{"lists/list-general-user.txt","lists/list-exclude-user.txt","lists/ipset-exclude-user.txt"};
  var inputs=files.Select(f=>new TextBox{Text=Read(f),Height=92,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}).ToArray();
  var lists=Stack();
  for(int i=0;i<3;i++){lists.Children.Add(Gap(Text(new[]{"Домены","Исключения доменов","Исключения IP"}[i],13,muted),0,10));lists.Children.Add(Gap(inputs[i],0,5));}
  Add(Card(new Expander{Header="Свои списки   ·   одна запись на строку",Content=lists}));
  var save=Btn(admin?"Сохранить и применить":"Открыть для редактирования",()=>{
   if(!Access())return;
   if(active&&!Ask("Для применения настроек служба перезапустится. Продолжить?"))return;
   var changes=new Dictionary<string,string>();
   changes[Game]="mode="+modes[game.SelectedIndex]+"\r\ntcp="+tcp.Text+"\r\nudp="+udp.Text+"\r\n";
   if(v2)changes[WS]="mode="+ws.Text+"\r\n";
   for(int i=0;i<3;i++)changes[files[i]]=inputs[i].Text;
   int selected=ips.SelectedIndex;
   bool download=reload.IsChecked==true;
   var indices=selectors.Select(s=>s.SelectedIndex-1).ToArray();
   bool boot=startup.IsChecked==true;
   Work(()=>{
    foreach(string line in changes[Game].Trim().Split('\n').Skip(1))Ports(line.Trim().Substring(4));
    if(download){
     using(var client=Client()){
      string fresh=client.DownloadString("https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/ipset-service.txt");
      if(!fresh.Contains("/")||fresh.Contains("<")||fresh.Length<100)throw new Exception("Некорректный список IPSet.");
      changes[selected==1?Ip:Ip+".backup"]=fresh;
     }
    }
    if(selected!=oldIp&&!(download&&selected==1)){
     if(oldIp==1&&!download)changes[Ip+".backup"]=ip;
     string saved=Read(Ip+".backup");
     if(selected==1&&saved.Trim()=="")throw new Exception("Нет резервного списка IPSet.");
     changes[Ip]=selected==1?saved:selected==0?"203.0.113.113/32\r\n":"";
    }
    var old=changes.Keys.ToDictionary(f=>f,f=>File.Exists(P(f))?File.ReadAllBytes(P(f)):null);
    var payload=changes.ToDictionary(k=>k.Key,k=>System.Text.Encoding.UTF8.GetBytes(k.Value));
    for(int j=0;j<2;j++)if(indices[j]>=0){
     old[targets[j]]=File.ReadAllBytes(P(targets[j]));
     payload[targets[j]]=File.ReadAllBytes(binaries[indices[j]]);
    }
    Apply(Current,Running,boot,()=>{foreach(var x in payload)File.WriteAllBytes(P(x.Key),x.Value);},
      ()=>{foreach(var x in old)if(x.Value==null)File.Delete(P(x.Key));else File.WriteAllBytes(P(x.Key),x.Value);});
    ClearScores();return "Настройки применены.";
   },"Сохраняем настройки…");
  },true);
  foreach(UIElement e in body.Children)e.IsEnabled=admin;
  body.Children.Insert(0,background);
  body.Children.Insert(0,Card(Pair(Stack(Text("Папка Zapret",16,ink,true),Gap(Text(root,13,muted),0,5)),Btn("Выбрать папку",()=>Pick(false),true))));
  Add(save);
 }
 void ClearScores(){scores.Clear();live=null;File.Delete(cache);}
 void Updates(){
  Add(Card(Stack(Text("Zapret   "+VersionText,25,white,true),Gap(Text(updates,15,"#D8D9DD"),0,8)),24,ink));
  Add(Card(Stack(Text("Источник обновлений",16,ink,true),Gap(Text("Flowseal / zapret-discord-youtube   ·   GitHub Releases",14,muted),0,7),
   Gap(Text("Zap App проверяет обновления при запуске. Перед установкой он сверит SHA-256 архива, сохранит прежнюю папку рядом с Zapretik и перенесёт пользовательские списки и настройки.",14,muted),0,16),
   Gap(Text(root,13,muted),0,15)),22));
  if(Newer){
   var r=latest;
   Add(Btn(admin?"Обновить до "+r.tag_name:"Получить права для обновления",()=>{
    if(!Access()||!Ask("Обновить Zapret до "+r.tag_name+"? Во время установки связь может прерваться."))return;
    Work(()=>{var backup=Install(r);ClearScores();updates="Обновление установлено";return "Копия сохранена в "+backup;},"Загружаем и проверяем архив…");
   },true));
  }
 }
}
