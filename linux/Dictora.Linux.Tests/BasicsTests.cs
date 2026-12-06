using Xunit;

namespace Dictora.Linux.Tests;

public class BasicsTests
{
    static Func<string, string?> Env(params (string, string)[] pairs)
    {
        var d = pairs.ToDictionary(p => p.Item1, p => p.Item2);
        return k => d.GetValueOrDefault(k);
    }

    [Theory]
    [InlineData("wayland", SessionKind.Wayland)]
    [InlineData("X11", SessionKind.X11)]
    [InlineData("tty", SessionKind.Unknown)]
    public void Reads_the_session_type(string type, SessionKind expected) =>
        Assert.Equal(expected, Session.Detect(Env(("XDG_SESSION_TYPE", type))));

    [Fact]
    public void Falls_back_to_the_display_variables()
    {
        Assert.Equal(SessionKind.Wayland, Session.Detect(Env(("WAYLAND_DISPLAY", "wayland-0"))));
        Assert.Equal(SessionKind.X11, Session.Detect(Env(("DISPLAY", ":0"))));
        Assert.Equal(SessionKind.Unknown, Session.Detect(Env()));
    }

    [Fact]
    public void Follows_the_xdg_folders()
    {
        Assert.Equal("/home/user/.config/dictora", Paths.ConfigFolder(Env(("HOME", "/home/user"))));
        Assert.Equal("/cfg/dictora", Paths.ConfigFolder(Env(("XDG_CONFIG_HOME", "/cfg"), ("HOME", "/home/user"))));
        Assert.Equal("/run/user/1000/dictora.sock", Paths.SocketPath(Env(("XDG_RUNTIME_DIR", "/run/user/1000")), 1000));
        Assert.Equal("/tmp/dictora-1000.sock", Paths.SocketPath(Env(), 1000));
    }

    [Fact]
    public void Too_short_a_recording_is_dropped_and_a_real_one_becomes_a_wav()
    {
        Assert.Null(Pcm.ToWav(new byte[1000]));
        var wav = Pcm.ToWav(new byte[16_000 * 2]);   // one second
        Assert.NotNull(wav);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav!, 0, 4));
        Assert.Equal(44 + 16_000 * 2, wav!.Length);
    }
}
