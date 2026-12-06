using Dictora.Core;
using Xunit;

namespace Dictora.Linux.Tests;

public class FlowTests
{
    static (DictationFlow Flow, FakeRecorder Rec, FakeInserter Ins, FakeNotifier Note) Make(
        string? key = "gsk_x", string transcript = "hello there", Exception? transcribeError = null,
        InsertResult? insert = null, FakeRecorder? rec = null)
    {
        rec ??= new FakeRecorder();
        var ins = new FakeInserter(insert);
        var note = new FakeNotifier();
        var flow = new DictationFlow(rec, () => Task.FromResult(key), _ => new FakeTranscriber(transcript, transcribeError),
            (_, t, _) => Task.FromResult(t + "."), ins, note, () => new Preferences());
        return (flow, rec, ins, note);
    }

    [Fact]
    public async Task Press_once_to_listen_and_again_to_type()
    {
        var (flow, rec, ins, _) = Make();
        Assert.Equal(FlowState.Recording, await flow.ToggleAsync());
        Assert.True(rec.IsRecording);
        Assert.Equal(FlowState.Processing, await flow.ToggleAsync());
        await flow.WhenIdleAsync();
        Assert.Equal(["hello there."], ins.Inserted);
        Assert.Equal(FlowState.Idle, flow.State);
    }

    [Fact]
    public async Task Without_a_key_it_says_how_to_add_one_and_does_not_record()
    {
        var (flow, rec, _, note) = Make(key: null);
        Assert.Equal(FlowState.Idle, await flow.ToggleAsync());
        Assert.False(rec.IsRecording);
        Assert.Contains(note.Messages, m => m.Contains("dictora set-key"));
    }

    [Fact]
    public async Task A_dead_microphone_is_reported_not_swallowed()
    {
        var (flow, _, _, note) = Make(rec: new FakeRecorder { StartError = new InvalidOperationException("no parec") });
        Assert.Equal(FlowState.Idle, await flow.ToggleAsync());
        Assert.Contains(note.Messages, m => m.Contains("no parec"));
    }

    [Fact]
    public async Task A_recording_too_short_to_hear_types_nothing()
    {
        var (flow, _, ins, note) = Make(rec: new FakeRecorder { Wav = null });
        await flow.ToggleAsync(); await flow.ToggleAsync(); await flow.WhenIdleAsync();
        Assert.Empty(ins.Inserted);
        Assert.Contains(note.Messages, m => m.Contains("too short"));
        Assert.Equal(FlowState.Idle, flow.State);
    }

    [Fact]
    public async Task An_empty_transcript_types_nothing()
    {
        var (flow, _, ins, note) = Make(transcript: "   ");
        await flow.ToggleAsync(); await flow.ToggleAsync(); await flow.WhenIdleAsync();
        Assert.Empty(ins.Inserted);
        Assert.Contains(note.Messages, m => m.Contains("didn't catch"));
    }

    [Fact]
    public async Task A_groq_error_reaches_the_person_and_the_service_recovers()
    {
        var (flow, _, ins, note) = Make(transcribeError: ProviderException.RateLimited(5));
        await flow.ToggleAsync(); await flow.ToggleAsync(); await flow.WhenIdleAsync();
        Assert.Empty(ins.Inserted);
        Assert.Contains(note.Messages, m => m.Contains("rate limit"));
        Assert.Equal(FlowState.Idle, flow.State);
        Assert.Equal(FlowState.Recording, await flow.ToggleAsync());   // usable again straight away
    }

    [Fact]
    public async Task Clipboard_only_tells_the_person_to_paste()
    {
        var (flow, _, _, note) = Make(insert: new InsertResult(InsertOutcome.CopiedOnly));
        await flow.ToggleAsync(); await flow.ToggleAsync(); await flow.WhenIdleAsync();
        Assert.Contains(note.Messages, m => m.Contains("Ctrl+V"));
    }

    [Fact]
    public async Task A_failed_insert_shows_the_text_so_it_is_not_lost()
    {
        var (flow, _, _, note) = Make(insert: new InsertResult(InsertOutcome.Failed, "xdotool: no display"));
        await flow.ToggleAsync(); await flow.ToggleAsync(); await flow.WhenIdleAsync();
        Assert.Contains(note.Messages, m => m.Contains("hello there."));
    }

    [Fact]
    public async Task Start_and_stop_only_do_nothing_in_the_wrong_state()
    {
        var (flow, rec, _, _) = Make();
        Assert.Equal(FlowState.Idle, await flow.StopOnlyAsync());
        Assert.Equal(FlowState.Recording, await flow.StartOnlyAsync());
        Assert.Equal(FlowState.Recording, await flow.StartOnlyAsync());
        Assert.True(rec.IsRecording);
    }
}
