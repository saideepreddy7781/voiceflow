using Xunit;

namespace Dictora.Linux.Tests;

public class DoctorTests
{
    static Func<string, string?> Env(string type) => k => k == "XDG_SESSION_TYPE" ? type : null;

    [Fact]
    public async Task A_complete_x11_setup_has_no_blocking_problem()
    {
        var run = new FakeRunner("parec", "xdotool", "secret-tool", "notify-send");
        run.Results["secret-tool"] = new CommandResult(0, "gsk_x", "");
        var lines = await Doctor.RunAsync(run, Env("x11"), new SecretStore(run, _ => null), "/nonexistent.sock");
        Assert.DoesNotContain(lines, l => !l.Ok && l.Blocking);
    }

    [Fact]
    public async Task Missing_pieces_are_named_with_the_command_that_installs_them()
    {
        var run = new FakeRunner();
        var lines = await Doctor.RunAsync(run, Env("x11"), new SecretStore(run, _ => null), "/nonexistent.sock");
        var text = string.Join("\n", lines.Select(l => l.Text));
        Assert.Contains("sudo apt install pulseaudio-utils", text);
        Assert.Contains("sudo apt install xdotool", text);
        Assert.Contains("dictora set-key", text);
    }

    [Fact]
    public async Task Wayland_without_a_typing_tool_is_blocking_and_with_the_clipboard_is_not()
    {
        var none = new FakeRunner("parec", "secret-tool");
        none.Results["secret-tool"] = new CommandResult(0, "k", "");
        var a = await Doctor.RunAsync(none, Env("wayland"), new SecretStore(none, _ => null), "/x.sock");
        Assert.Contains(a, l => !l.Ok && l.Blocking && l.Text.StartsWith("Typing"));

        var clip = new FakeRunner("parec", "secret-tool", "wl-copy");
        clip.Results["secret-tool"] = new CommandResult(0, "k", "");
        var b = await Doctor.RunAsync(clip, Env("wayland"), new SecretStore(clip, _ => null), "/x.sock");
        Assert.DoesNotContain(b, l => !l.Ok && l.Blocking);
    }
}
