using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public sealed class CatalogConcurrencyTests
{
    sealed class ConcurrentWorker : DbTransactionInterceptor
    {
        public bool Armed {get;set;}
        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(DbConnection connection,TransactionStartingEventData eventData,InterceptionResult<DbTransaction> result,CancellationToken cancellationToken=default)
        {
            if(Armed){Armed=false;await using var other=new SqliteConnection(connection.ConnectionString);await other.OpenAsync(cancellationToken);var cmd=other.CreateCommand();cmd.CommandText="UPDATE VideoMaterials SET DurationSeconds=99";await cmd.ExecuteNonQueryAsync(cancellationToken);}
            return result;
        }
    }
    [Fact] public async Task Saving_metadata_does_not_overwrite_worker_result_committed_after_snapshot()
    {
        var worker=new ConcurrentWorker();await using var app=new PipelineFactory{Interceptor=worker};using var admin=await app.Admin();
        var created=await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="RACE",name="影片",requireWatch=true});var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        worker.Armed=true;
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync($"/api/pipeline/videos/{id}",new{code="RACE",name="改名",requireWatch=true})).StatusCode);
        Assert.False(worker.Armed,"Transaction interceptor did not run");
        using var scope=app.Services.CreateScope();var video=await scope.ServiceProvider.GetRequiredService<TrainingDb>().VideoMaterials.AsNoTracking().SingleAsync();Assert.Equal("改名",video.Name);Assert.Equal(99,video.DurationSeconds);
    }
}
