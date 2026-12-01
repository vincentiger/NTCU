using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public sealed class ResendMailTests
{
    private sealed class Transport : HttpMessageHandler, IHttpClientFactory
    {
        public HttpStatusCode Status=HttpStatusCode.OK;
        public bool Timeout;
        public int Calls;
        public string? Payload;
        public string? Authorization;
        public Uri? Address;
        public HttpClient CreateClient(string name)=>new(this,false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Calls++;Address=request.RequestUri;Authorization=request.Headers.Authorization?.ToString();
            Payload=await request.Content!.ReadAsStringAsync(token);
            if(Timeout)throw new TaskCanceledException();
            return new HttpResponseMessage(Status){Content=new StringContent("{}")};
        }
    }
    [Theory]
    [InlineData(200,false)]
    [InlineData(401,false)]
    [InlineData(429,false)]
    [InlineData(500,false)]
    [InlineData(200,true)]
    public async Task Resend_sends_server_side_and_handles_failure(int status,bool timeout)
    {
        await using var app=new PipelineFactory();
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["Resend:ApiKey"]="test-only-key",["Email:From"]="LMS <sender@example.test>",
            ["Email:PublicBaseUrl"]="https://lms.example.test"
        }).Build();
        var transport=new Transport{Status=(HttpStatusCode)status,Timeout=timeout};
        var mail=new MailService(config,app.Services.GetRequiredService<IWebHostEnvironment>(),transport);
        Assert.True(mail.IsConfigured);
        Assert.Equal("https://lms.example.test",mail.PublicBaseUrl);
        if(status==200&&!timeout)await mail.SendAsync("recipient@example.test","重設密碼","30 分鐘有效");
        else await Assert.ThrowsAsync<MailDeliveryException>(()=>mail.SendAsync("recipient@example.test","重設密碼","30 分鐘有效"));
        Assert.Equal(1,transport.Calls);
        Assert.Equal("https://api.resend.com/emails",transport.Address!.AbsoluteUri);
        Assert.Equal("Bearer test-only-key",transport.Authorization);
        var data=JsonDocument.Parse(transport.Payload!).RootElement;
        Assert.Equal("recipient@example.test",data.GetProperty("to")[0].GetString());
        Assert.Equal("30 分鐘有效",data.GetProperty("text").GetString());
        Assert.False(data.TryGetProperty("apiKey",out _));
    }
}
