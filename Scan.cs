using System;
using System.Linq;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

partial class Zap {
 static readonly string[] hosts={"discord.com","www.youtube.com","i.ytimg.com","gateway.discord.gg"};
 public class Result{
  public string Name; public int[] Times;
  public int Count{get{return Times.Count(x=>x>=0);}}
  public int Avg{get{return (int)Times.Where(x=>x>=0).DefaultIfEmpty(0).Average();}}
  public string Summary{get{return Times[0]==-2?"Ошибка запуска":Count+" из "+hosts.Length+(Count>0?"   ·   "+Avg+" мс":"");}}
 }
 static async Task<int> Probe(string host){
  try{
   using(var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})){
    client.Timeout=TimeSpan.FromSeconds(4);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("ZapApp/1.0");
    var sw=Stopwatch.StartNew();
    using(var res=await client.GetAsync("https://"+host+"/",HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
     return (int)res.StatusCode<500?(int)sw.ElapsedMilliseconds:-4;
   }
  }catch(TaskCanceledException){return -3;}catch{return -1;}
 }
 static Result Measure(string name){return new Result{Name=name,Times=Task.WhenAll(hosts.Select(Probe)).GetAwaiter().GetResult()};}
 static void Scan(Action<int,string,Result> report,CancellationToken cancel,Func<bool> finished=null,string skip=null){
  Verify();
  var names=Profiles.Where(n=>n!=skip).ToArray();
  var configs=names.Select(Args).ToArray();
  bool restore=Running;
  try{
   Power(false);
   if(Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length>0)throw new Exception("Закройте отдельно запущенный Zapret.");
   for(int i=0;i<names.Length;i++){
    if(finished!=null&&finished())break;
    cancel.ThrowIfCancellationRequested();
    report(i,names[i],null);
    using(var proc=Process.Start(new ProcessStartInfo(Binary,configs[i]){WorkingDirectory=P("bin"),UseShellExecute=false,CreateNoWindow=true})){
     try{
      if(proc.WaitForExit(850)){report(i,names[i],new Result{Name=names[i],Times=Enumerable.Repeat(-2,hosts.Length).ToArray()});continue;}
      var r=Measure(names[i]);
      if(proc.HasExited)r.Times=Enumerable.Repeat(-2,hosts.Length).ToArray();
      report(i,names[i],r);
     }finally{if(!proc.HasExited){proc.Kill();proc.WaitForExit(4000);}}
    }
   }
  }finally{if(restore)Power(true);}
 }
}
