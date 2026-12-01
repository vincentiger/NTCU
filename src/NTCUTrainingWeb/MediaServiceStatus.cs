using System.Net.Http.Json;
namespace NTCUTrainingWeb;
public sealed class MediaServiceStatus(IConfiguration config):BackgroundService {
 readonly HttpClient client=new(){Timeout=TimeSpan.FromSeconds(3)};
 string status="unknown";
 public string Status=>Volatile.Read(ref status);
 protected override async Task ExecuteAsync(CancellationToken stoppingToken){
  while(!stoppingToken.IsCancellationRequested){
   try{
    var root=config["Media:MonitorBaseUrl"]??"http://127.0.0.1:5082";
    var result=await client.GetFromJsonAsync<CapacityReply>(root.TrimEnd('/')+"/health/capacity",stoppingToken);
    status=result?.Status is "normal" or "busy" or "unconfigured"?result.Status:"unknown";
   }catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
   catch{status="unavailable";}
   await Task.Delay(TimeSpan.FromSeconds(5),stoppingToken);
  }
 }
 public override void Dispose(){client.Dispose();base.Dispose();}
 sealed record CapacityReply(string Status);
}
