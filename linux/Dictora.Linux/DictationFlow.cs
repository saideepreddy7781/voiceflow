using Dictora.Core;
using Dictora.Core.Speech;

namespace Dictora.Linux;

public enum FlowState { Idle, Recording, Processing }

public interface INotifier
{
    void Notify(string title, string body);
}

/// <summary>
/// One key press starts listening, the next one stops, transcribes, tidies and types the text.
/// Toggling returns at once; the slow part runs in the background and the state says where it is.
/// </summary>
public sealed class DictationFlow(
    IRecorder recorder,
    Func<Task<string?>> getKey,
    Func<string, ITranscriber> transcriberFor,
    Func<string, string, CancellationToken, Task<string>> clean,
    IInserter inserter,
    INotifier notifier,
    Func<Preferences> preferences)
{
    readonly SemaphoreSlim _gate = new(1, 1);
    Task _work = Task.CompletedTask;

    public FlowState State { get; private set; } = FlowState.Idle;

    /// <summary>Completes when no dictation is being processed. Tests wait on this.</summary>
    public Task WhenIdleAsync() => _work;

    public async Task<FlowState> ToggleAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            switch (State)
            {
                case FlowState.Idle:
                    return await StartAsync().ConfigureAwait(false);
                case FlowState.Recording:
                    State = FlowState.Processing;
                    _work = Task.Run(ProcessAsync);
                    return State;
                default:
                    return State; // still finishing the last one
            }
        }
        finally { _gate.Release(); }
    }

    /// <summary>Starts listening if idle. Does nothing otherwise.</summary>
    public async Task<FlowState> StartOnlyAsync() => State == FlowState.Idle ? await ToggleAsync().ConfigureAwait(false) : State;

    /// <summary>Stops and processes if listening. Does nothing otherwise.</summary>
    public async Task<FlowState> StopOnlyAsync() => State == FlowState.Recording ? await ToggleAsync().ConfigureAwait(false) : State;

    async Task<FlowState> StartAsync()
    {
        if (await getKey().ConfigureAwait(false) == null)
        {
            notifier.Notify("Dictora needs a Groq key", "Run: dictora set-key");
            return State;
        }
        try
        {
            recorder.Start();
        }
        catch (Exception e)
        {
            notifier.Notify("Dictora can't hear you", e.Message);
            return State;
        }
        State = FlowState.Recording;
        notifier.Notify("Dictora", "Listening…");
        return State;
    }

    async Task ProcessAsync()
    {
        try
        {
            var wav = await recorder.StopAsync().ConfigureAwait(false);
            if (wav == null) { notifier.Notify("Dictora", "That was too short to hear anything."); return; }
            var key = await getKey().ConfigureAwait(false);
            if (key == null) { notifier.Notify("Dictora needs a Groq key", "Run: dictora set-key"); return; }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var prefs = preferences();
            var transcript = (await transcriberFor(key).TranscribeAsync(wav, prefs.WhisperLanguage, null, cts.Token).ConfigureAwait(false)).Trim();
            if (transcript.Length == 0) { notifier.Notify("Dictora", "I didn't catch anything."); return; }

            var text = (await clean(key, transcript, cts.Token).ConfigureAwait(false)).Trim();
            if (text.Length == 0) text = transcript;

            var result = await inserter.InsertAsync(text, cts.Token).ConfigureAwait(false);
            switch (result.Outcome)
            {
                case InsertOutcome.CopiedOnly:
                    notifier.Notify("Copied to the clipboard", "Press Ctrl+V to paste it.");
                    break;
                case InsertOutcome.Failed:
                    notifier.Notify("Dictora couldn't type it", $"{result.Detail}. Your text: {Shorten(text)}");
                    break;
            }
        }
        catch (ProviderException e)
        {
            notifier.Notify("Dictora", e.Message);
        }
        catch (OperationCanceledException)
        {
            notifier.Notify("Dictora", "That took too long. Try again.");
        }
        catch (Exception e)
        {
            notifier.Notify("Dictora hit a problem", e.Message);
        }
        finally
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            State = FlowState.Idle;
            _gate.Release();
        }
    }

    static string Shorten(string s) => s.Length <= 160 ? s : s[..160] + "…";
}
