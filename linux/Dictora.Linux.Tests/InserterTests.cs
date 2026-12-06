using Xunit;

namespace Dictora.Linux.Tests;

public class InserterTests
{
    [Fact]
    public async Task X11_types_with_xdotool_and_ends_the_option_list()
    {
        var run = new FakeRunner("xdotool");
        var result = await new TextInserter(run, SessionKind.X11).InsertAsync("hello world");
        Assert.Equal(InsertOutcome.Typed, result.Outcome);
        var call = Assert.Single(run.Calls);
        Assert.Equal("xdotool", call.Program);
        Assert.Contains("--", call.Args);
        Assert.Equal("hello world", call.Args[^1]);
    }

    [Fact]
    public async Task Text_that_looks_like_a_flag_or_a_command_is_one_plain_argument()
    {
        var run = new FakeRunner("xdotool");
        const string risky = "--delay 9999; rm -rf ~ $(whoami) `id`";
        await new TextInserter(run, SessionKind.X11).InsertAsync(risky);
        var call = Assert.Single(run.Calls);
        Assert.Equal(risky, call.Args[^1]);
        Assert.Equal("--", call.Args[^2]);
    }

    [Fact]
    public async Task Wayland_prefers_wtype()
    {
        var run = new FakeRunner("wtype", "wl-copy");
        var result = await new TextInserter(run, SessionKind.Wayland).InsertAsync("hi");
        Assert.Equal(InsertOutcome.Typed, result.Outcome);
        Assert.Equal("wtype", Assert.Single(run.Calls).Program);
    }

    [Fact]
    public async Task Wayland_falls_back_to_a_paste_when_the_compositor_refuses_wtype()
    {
        var run = new FakeRunner("wtype", "wl-copy", "ydotool");
        run.Results["wtype"] = new CommandResult(1, "", "Compositor does not support the virtual keyboard protocol");
        var result = await new TextInserter(run, SessionKind.Wayland).InsertAsync("hi");
        Assert.Equal(InsertOutcome.Pasted, result.Outcome);
        Assert.Equal(["wtype", "wl-copy", "ydotool"], run.Calls.Select(c => c.Program));
        Assert.Equal("hi", run.Calls[1].Stdin);
    }

    [Fact]
    public async Task Wayland_without_any_typing_tool_leaves_the_text_on_the_clipboard()
    {
        var run = new FakeRunner("wl-copy");
        var result = await new TextInserter(run, SessionKind.Wayland).InsertAsync("hi");
        Assert.Equal(InsertOutcome.CopiedOnly, result.Outcome);
    }

    [Fact]
    public async Task Fails_with_a_helpful_message_when_nothing_is_installed()
    {
        var result = await new TextInserter(new FakeRunner(), SessionKind.X11).InsertAsync("hi");
        Assert.Equal(InsertOutcome.Failed, result.Outcome);
        Assert.Contains("xdotool", result.Detail);
    }

    [Fact]
    public async Task Empty_text_is_not_inserted()
    {
        var run = new FakeRunner("xdotool");
        Assert.Equal(InsertOutcome.Failed, (await new TextInserter(run, SessionKind.X11).InsertAsync("")).Outcome);
        Assert.Empty(run.Calls);
    }
}
