using System.Runtime.InteropServices;
using Dictora.Core;
using Dictora.Core.AI;
using Dictora.Core.Speech;

namespace Dictora.Linux;

public static class Program
{
    public const string Usage = """
        Dictora for Linux

        Usage: dictora <command>

          daemon     Run the background service (the systemd unit does this for you)
          toggle     Start listening, or stop and type what you said. Bind this to a keyboard shortcut.
          start      Start listening
          stop       Stop listening and type what you said
          status     Show whether Dictora is idle, listening or working
          quit       Stop the background service
          set-key    Save your Groq API key in the desktop keyring (reads it from the terminal)
          doctor     Check that everything Dictora needs is installed
          version    Show the version
        """;

    public static async Task<int> Main(string[] args)
    {
        var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        var runner = new ProcessRunner();
        var secrets = new SecretStore(runner, Environment.GetEnvironmentVariable);
        var socket = Paths.SocketPath();
        try
        {
            switch (command)
            {
                case "daemon": return await RunDaemonAsync(runner, secrets, socket);
                case "toggle" or "start" or "stop" or "status" or "quit":
                    Console.WriteLine(await DaemonClient.SendAsync(socket, command));
                    return 0;
                case "set-key": return await SetKeyAsync(secrets);
                case "doctor":
                    var lines = await Doctor.RunAsync(runner, Environment.GetEnvironmentVariable, secrets, socket);
                    foreach (var l in lines) Console.WriteLine($"{(l.Ok ? "ok  " : l.Blocking ? "FAIL" : "note")}  {l.Text}");
                    return lines.Any(l => !l.Ok && l.Blocking) ? 1 : 0;
                case "version" or "--version" or "-v":
                    Console.WriteLine($"Dictora {typeof(Program).Assembly.GetName().Version?.ToString(3)}");
                    return 0;
                default:
                    Console.WriteLine(Usage);
                    return command is "help" or "--help" or "-h" ? 0 : 2;
            }
        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    static async Task<int> RunDaemonAsync(ICommandRunner runner, SecretStore secrets, string socket)
    {
        var store = new PreferenceStore(Paths.ConfigFolder());
        Directory.CreateDirectory(Paths.ConfigFolder());
        var inserter = new TextInserter(runner, Session.Detect());
        var flow = new DictationFlow(
            new ParecRecorder(),
            () => secrets.GetGroqKeyAsync(),
            key => new GroqTranscriber(key, store.Load().TranscriptionModel),
            async (key, transcript, cancel) =>
            {
                var prefs = store.Load();
                if (prefs.CleanupLevel == CleanupLevel.None) return transcript;
                var request = new CleanupRequest(transcript, WritingStyle.Casual, Level: prefs.CleanupLevel,
                    Telugu: prefs.SpeaksTelugu ? prefs.TeluguScript : null, Hindi: prefs.SpeaksHindi ? prefs.HindiScript : null);
                return (await new TextCleaner(new GroqChat(key), prefs.CleanupModel).CleanAsync(request, cancel)).Text;
            },
            inserter,
            new NotifySendNotifier(runner),
            store.Load);
        GroqHttp.WarmUp();
        using var stop = new CancellationTokenSource();
        // Ctrl+C and systemd's stop signal end the service cleanly: the loop stops, the socket is removed, the exit code is 0.
        void Stop() { try { stop.Cancel(); } catch (ObjectDisposedException) { } }
        using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; Stop(); });
        using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx => { ctx.Cancel = true; Stop(); });
        using var sighup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, ctx => { ctx.Cancel = true; Stop(); });
        Console.Error.WriteLine($"Dictora is listening on {socket}");
        await new Daemon(flow, socket).RunAsync(stop.Token);
        return 0;
    }

    static async Task<int> SetKeyAsync(SecretStore secrets)
    {
        if (!secrets.HasKeyring)
        {
            Console.Error.WriteLine("No keyring found. Install libsecret-tools (sudo apt install libsecret-tools), or set GROQ_API_KEY.");
            return 1;
        }
        Console.Error.Write("Paste your Groq API key (get one at console.groq.com/keys), then press Enter: ");
        var key = ReadSecret();
        if (string.IsNullOrWhiteSpace(key)) { Console.Error.WriteLine("No key entered."); return 1; }
        var check = await new KeyTester().CheckAsync(SecretKey.Groq, key);
        if (check.Status == KeyCheckStatus.InvalidKey) { Console.Error.WriteLine(check.Summary); return 1; }
        await secrets.SaveGroqKeyAsync(key);
        Console.Error.WriteLine(check.Status == KeyCheckStatus.Ok ? "Key checked and saved in your keyring." : $"Saved, but couldn't check it: {check.Summary}");
        return 0;
    }

    /// <summary>Reads a line without echoing it when a person is typing; reads normally when the key is piped in.</summary>
    static string ReadSecret()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var buffer = new System.Text.StringBuilder();
        while (Console.ReadKey(intercept: true) is var k && k.Key != ConsoleKey.Enter)
        {
            if (k.Key == ConsoleKey.Backspace) { if (buffer.Length > 0) buffer.Length--; }
            else if (!char.IsControl(k.KeyChar)) buffer.Append(k.KeyChar);
        }
        Console.Error.WriteLine();
        return buffer.ToString();
    }
}
