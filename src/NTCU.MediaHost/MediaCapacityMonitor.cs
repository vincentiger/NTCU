using System.Net.NetworkInformation;
using System.Diagnostics;
namespace NTCUTrainingWeb;
public sealed class MediaCapacityMonitor(IConfiguration config,ILogger<MediaCapacityMonitor> log):BackgroundService {
 public string Status=>Volatile.Read(ref status);
 string status="unknown";
 protected override async Task ExecuteAsync(CancellationToken stoppingToken){
  var previous=new Dictionary<string,long>();var clock=Stopwatch.StartNew();double last=0;int high=0,low=0;
  while(!stoppingToken.IsCancellationRequested){
   try{
    var budget=config.GetValue<double>("Media:CapacityMbps");
    var nicId=config["Media:CapacityInterfaceId"];
    var interfaces=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&n.NetworkInterfaceType!=NetworkInterfaceType.Tunnel&&(string.IsNullOrWhiteSpace(nicId)||n.Id==nicId)).ToArray();
    var now=clock.Elapsed.TotalSeconds;var current=interfaces.ToDictionary(n=>n.Id,n=>n.GetIPv4Statistics().BytesSent);
    var valid=previous.Count>0&&current.Count>0&&current.Keys.Order().SequenceEqual(previous.Keys.Order())&&current.All(x=>x.Value>=previous[x.Key]);
    if(budget<=0)status="unconfigured";
    else if(valid&&now>last){
     var mbps=current.Sum(x=>(double)(x.Value-previous[x.Key]))*8/(now-last)/1_000_000;
     high=mbps>=budget*.8?high+1:0;low=mbps<budget*.7?low+1:0;
     if(high>=2)status="busy";
     else if(low>=2)status="normal";
    }else{status="unknown";high=low=0;}
    previous=current;last=now;
   }catch(Exception ex){status="unknown";previous.Clear();high=low=0;log.LogWarning("Media capacity sampling unavailable: {Type}",ex.GetType().Name);}
   await Task.Delay(TimeSpan.FromSeconds(5),stoppingToken);
  }
 }
}
