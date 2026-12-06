using System.Net.Sockets;
using System.Text;

namespace Dictora.Linux;

/// <summary>
/// The background service. It listens on a socket in your private runtime folder. A desktop keyboard shortcut runs
/// <c>dictora toggle</c>, which sends one word to this socket. That works the same on X11 and Wayland, where a
/// program is not allowed to grab keys system-wide.
/// </summary>
public sealed class Daemon(DictationFlow flow, string socketPath)
{
    public static readonly string[] Commands = ["toggle", "start", "stop", "status", "quit"];

    public async Task RunAsync(CancellationToken cancel)
    {
        PrepareSocketPath(socketPath);
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        File.SetUnixFileMode(socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        listener.Listen(8);
        using var quit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        try
        {
            while (!quit.IsCancellationRequested)
            {
                var client = await listener.AcceptAsync(quit.Token).ConfigureAwait(false);
                _ = Task.Run(async () =>
                {
                    using (client)
                    {
                        if (await HandleAsync(client).ConfigureAwait(false)) await quit.CancelAsync().ConfigureAwait(false);
                    }
                });
            }
        }
        catch (OperationCanceledException) { }
        finally { try { File.Delete(socketPath); } catch (IOException) { } }
    }

    /// <summary>Reads one command, runs it, writes one reply. Returns true if the service should stop.</summary>
    async Task<bool> HandleAsync(Socket client)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var buffer = new byte[64];
        int read;
        try { read = await client.ReceiveAsync(buffer, timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { return false; }
        var command = Encoding.ASCII.GetString(buffer, 0, read).Trim().ToLowerInvariant();

        string reply;
        var stop = false;
        switch (command)
        {
            case "toggle": reply = Describe(await flow.ToggleAsync().ConfigureAwait(false)); break;
            case "start": reply = Describe(await flow.StartOnlyAsync().ConfigureAwait(false)); break;
            case "stop": reply = Describe(await flow.StopOnlyAsync().ConfigureAwait(false)); break;
            case "status": reply = Describe(flow.State); break;
            case "quit": reply = "stopping"; stop = true; break;
            default: reply = "unknown command"; break;
        }
        await client.SendAsync(Encoding.UTF8.GetBytes(reply + "\n")).ConfigureAwait(false);
        return stop;
    }

    static string Describe(FlowState state) => state switch
    {
        FlowState.Recording => "listening",
        FlowState.Processing => "working",
        _ => "idle",
    };

    /// <summary>Removes a socket file left by a crash, but refuses to start if another service is answering on it.</summary>
    static void PrepareSocketPath(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            probe.Connect(new UnixDomainSocketEndPoint(path));
            throw new InvalidOperationException("Dictora is already running.");
        }
        catch (SocketException)
        {
            File.Delete(path);
        }
    }
}

/// <summary>What <c>dictora toggle</c> and friends use to talk to the service.</summary>
public static class DaemonClient
{
    public static async Task<string> SendAsync(string socketPath, string command, CancellationToken cancel = default)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), timeout.Token).ConfigureAwait(false);
        }
        catch (SocketException)
        {
            throw new InvalidOperationException("Dictora isn't running. Start it with: systemctl --user start dictora   (or: dictora daemon)");
        }
        await socket.SendAsync(Encoding.ASCII.GetBytes(command), timeout.Token).ConfigureAwait(false);
        var buffer = new byte[128];
        var read = await socket.ReceiveAsync(buffer, timeout.Token).ConfigureAwait(false);
        return Encoding.UTF8.GetString(buffer, 0, read).Trim();
    }
}
