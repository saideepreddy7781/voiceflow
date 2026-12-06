using System.Net;
using VoiceFlow.Core;
using Xunit;

namespace VoiceFlow.Core.Tests;

[Collection("GroqHttp")]
public class RetryTests : IDisposable
{
    readonly Func<TimeSpan, CancellationToken, Task> _oldPause = GroqHttp.Pause;
    readonly List<TimeSpan> _pauses = [];

    public RetryTests() => GroqHttp.Pause = (d, _) => { _pauses.Add(d); return Task.CompletedTask; };
    public void Dispose() => GroqHttp.Pause = _oldPause;

    sealed class Scripted(params object[] steps) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var step = steps[Math.Min(Calls++, steps.Length - 1)];
            if (step is Exception e) throw e;
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)(int)step) { Content = new StringContent("{}") });
        }
    }

    static Task<GroqResponse> Send(Scripted handler) =>
        GroqHttp.SendDetailedAsync(new HttpClient(handler), () => new HttpRequestMessage(HttpMethod.Get, "https://example.test/x"),
            TimeSpan.FromSeconds(5), CancellationToken.None);

    [Fact]
    public async Task Recovers_after_two_dropped_connections()
    {
        var h = new Scripted(new HttpRequestException("connection reset"), new HttpRequestException("connection reset"), 200);
        var r = await Send(h);
        Assert.Equal(3, h.Calls);
        Assert.Equal(2, _pauses.Count);
        Assert.True(_pauses[1] > _pauses[0]);
        Assert.Equal("{}", System.Text.Encoding.UTF8.GetString(r.Data));
    }

    [Fact]
    public async Task Retries_a_server_hiccup()
    {
        var h = new Scripted(503, 200);
        await Send(h);
        Assert.Equal(2, h.Calls);
    }

    [Fact]
    public async Task Gives_up_after_three_attempts_with_a_plain_message()
    {
        var h = new Scripted(new HttpRequestException("no route"));
        var e = await Assert.ThrowsAsync<ProviderException>(() => Send(h));
        Assert.Equal(ProviderErrorKind.Network, e.Kind);
        Assert.Equal(RetryPolicy.MaxAttempts, h.Calls);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(429)]
    [InlineData(400)]
    public async Task Does_not_retry_a_bad_key_or_a_rate_limit(int status)
    {
        var h = new Scripted(status);
        await Assert.ThrowsAsync<ProviderException>(() => Send(h));
        Assert.Equal(1, h.Calls);
    }

    [Fact]
    public void Backoff_grows_and_stays_short()
    {
        Assert.Equal(TimeSpan.FromSeconds(0.4), RetryPolicy.Delay(1, 1));
        Assert.True(RetryPolicy.Delay(2, 1) > RetryPolicy.Delay(1, 1));
        Assert.True(RetryPolicy.Delay(1, 1.2) < TimeSpan.FromSeconds(0.5));
    }
}
