using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
var builder=Host.CreateApplicationBuilder(args);
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory,"appsettings.json"),optional:true).AddEnvironmentVariables().AddCommandLine(args);
builder.Services.AddDbContext<TrainingDb>(o=>PipelineDatabase.Configure(o,builder.Configuration));
builder.Services.AddSingleton<MediaStorage>();builder.Services.AddSingleton<HlsTranscoder>();builder.Services.AddHostedService<TranscodeWorker>();
await builder.Build().RunAsync();
public sealed class TranscodeWorker(IServiceScopeFactory scopes,HlsTranscoder transcoder,ILogger<TranscodeWorker> logger,IConfiguration config):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested){
            try {
                MediaJob? job;
                using(var scope=scopes.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();await MediaCleanup.Sweep(db,scope.ServiceProvider.GetRequiredService<MediaStorage>(),stoppingToken);job=await new MediaQueue(db).ClaimAsync(stoppingToken);}
                if(job is null){await Task.Delay(2000,stoppingToken);continue;}
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);timeout.CancelAfter(TimeSpan.FromMinutes(Math.Clamp(config.GetValue("Media:Processing:MaxMinutes",360),1,1440)));
                using var heartbeatStop=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                var heartbeat=Renew(job,timeout,heartbeatStop.Token);
                int duration=0;string? error=null;
                string? lastStage=null;
                try {duration=await transcoder.ConvertAsync(job,timeout.Token,p=>{if(p.Stage!=lastStage){lastStage=p.Stage;logger.LogInformation("Media job {Job} stage {Stage}",job.Id,p.Stage);}return Task.CompletedTask;});}
                catch(OperationCanceledException) when(!stoppingToken.IsCancellationRequested){error="轉碼逾時或工作租約失效，將重新排程。";}
                catch(Exception ex) when(ex is not OperationCanceledException){error=ex is System.ComponentModel.Win32Exception?"無法啟動 FFmpeg，請檢查媒體工具設定。":ex.Message;logger.LogWarning("Media job {Job} failed: {Error}",job.Id,error);}
                finally {heartbeatStop.Cancel();try{await heartbeat;}catch(OperationCanceledException){}}
                stoppingToken.ThrowIfCancellationRequested();
                using var finishScope=scopes.CreateScope();
                var accepted=await new MediaQueue(finishScope.ServiceProvider.GetRequiredService<TrainingDb>()).FinishAsync(job,duration,error,stoppingToken);
                logger.LogInformation("Media job {Job} finished. Accepted={Accepted}, Success={Success}",job.Id,accepted,error is null);
            } catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception ex){logger.LogError(ex,"Worker polling failed");await Task.Delay(5000,stoppingToken);}
        }
    }
    async Task Renew(MediaJob job,CancellationTokenSource work,CancellationToken ct)
    {
        try {
            while(true){await Task.Delay(TimeSpan.FromSeconds(15),ct);using var scope=scopes.CreateScope();
                if(!await new MediaQueue(scope.ServiceProvider.GetRequiredService<TrainingDb>()).RenewAsync(job,ct)){work.Cancel();return;}}
        }catch(OperationCanceledException) when(ct.IsCancellationRequested){}
        catch(Exception ex){logger.LogWarning(ex,"Lease renewal failed");work.Cancel();}
    }
}
