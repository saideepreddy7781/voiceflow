using Xunit;

namespace Dictora.Linux.Tests;

public class DaemonTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "dictora-d-" + Guid.NewGuid().ToString("N")[..8]);
    string Socket => Path.Combine(_dir, "d.sock");

    public DaemonTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    static DictationFlow Flow() => new(new FakeRecorder(), () => Task.FromResult<string?>("k"), _ => new FakeTranscriber("hi"),
        (_, t, _) => Task.FromResult(t), new FakeInserter(), new FakeNotifier(), () => new Dictora.Core.Preferences());

    static async Task WaitForSocketAsync(string path)
    {
        for (var i = 0; i < 100 && !File.Exists(path); i++) await Task.Delay(20);
    }

    [Fact]
    public async Task Commands_reach_the_service_and_quit_stops_it()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var run = new Daemon(Flow(), Socket).RunAsync(cts.Token);
        await WaitForSocketAsync(Socket);

        Assert.Equal("idle", await DaemonClient.SendAsync(Socket, "status"));
        Assert.Equal("listening", await DaemonClient.SendAsync(Socket, "toggle"));
        Assert.Equal("listening", await DaemonClient.SendAsync(Socket, "status"));
        Assert.Equal("working", await DaemonClient.SendAsync(Socket, "toggle"));
        Assert.Equal("unknown command", await DaemonClient.SendAsync(Socket, "rm -rf /"));
        Assert.Equal("stopping", await DaemonClient.SendAsync(Socket, "quit"));

        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(Socket));
    }

    [Fact]
    public async Task The_socket_is_private_to_the_user()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var run = new Daemon(Flow(), Socket).RunAsync(cts.Token);
        await WaitForSocketAsync(Socket);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Socket));
        await DaemonClient.SendAsync(Socket, "quit");
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_second_service_refuses_to_start()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var first = new Daemon(Flow(), Socket).RunAsync(cts.Token);
        await WaitForSocketAsync(Socket);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new Daemon(Flow(), Socket).RunAsync(cts.Token));
        await DaemonClient.SendAsync(Socket, "quit");
        await first.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_socket_file_left_by_a_crash_is_cleaned_up()
    {
        File.WriteAllText(Socket, "stale");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var run = new Daemon(Flow(), Socket).RunAsync(cts.Token);
        await WaitForSocketAsync(Socket);
        Assert.Equal("idle", await DaemonClient.SendAsync(Socket, "status"));
        await DaemonClient.SendAsync(Socket, "quit");
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Talking_to_a_service_that_is_not_running_says_how_to_start_it()
    {
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => DaemonClient.SendAsync(Socket, "toggle"));
        Assert.Contains("systemctl --user start dictora", e.Message);
    }
}
