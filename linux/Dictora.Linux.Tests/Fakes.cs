using Dictora.Core;
using Dictora.Core.Speech;

namespace Dictora.Linux.Tests;

public sealed class FakeRunner(params string[] installed) : ICommandRunner
{
    public readonly List<(string Program, string[] Args, string? Stdin)> Calls = [];
    public readonly Dictionary<string, CommandResult> Results = [];
    readonly HashSet<string> _installed = new(installed);

    public bool Exists(string program) => _installed.Contains(program);

    public Task<CommandResult> RunAsync(string program, IReadOnlyList<string> args, string? stdin = null, TimeSpan? timeout = null,
                                        CancellationToken cancel = default)
    {
        Calls.Add((program, args.ToArray(), stdin));
        return Task.FromResult(Results.TryGetValue(program, out var r) ? r : new CommandResult(0, "", ""));
    }
}

public sealed class FakeRecorder : IRecorder
{
    public byte[]? Wav = new byte[100];
    public Exception? StartError;
    public bool IsRecording { get; private set; }
    public void Start() { if (StartError != null) throw StartError; IsRecording = true; }
    public Task<byte[]?> StopAsync() { IsRecording = false; return Task.FromResult(Wav); }
}

public sealed class FakeNotifier : INotifier
{
    public readonly List<string> Messages = [];
    public void Notify(string title, string body) => Messages.Add($"{title}|{body}");
}

public sealed class FakeInserter(InsertResult? result = null) : IInserter
{
    public readonly List<string> Inserted = [];
    public Task<InsertResult> InsertAsync(string text, CancellationToken cancel = default)
    {
        Inserted.Add(text);
        return Task.FromResult(result ?? new InsertResult(InsertOutcome.Typed));
    }
}

public sealed class FakeTranscriber(string text, Exception? error = null) : ITranscriber
{
    public Task<string> TranscribeAsync(byte[] wav, string? language, string? prompt, CancellationToken cancel = default) =>
        error != null ? Task.FromException<string>(error) : Task.FromResult(text);
}
