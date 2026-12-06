namespace Dictora.Linux;

public enum SessionKind { X11, Wayland, Unknown }

public static class Session
{
    /// <summary>Which display server this desktop session uses.</summary>
    public static SessionKind Detect(Func<string, string?> env)
    {
        var type = env("XDG_SESSION_TYPE")?.Trim().ToLowerInvariant();
        if (type == "wayland") return SessionKind.Wayland;
        if (type == "x11") return SessionKind.X11;
        if (!string.IsNullOrEmpty(env("WAYLAND_DISPLAY"))) return SessionKind.Wayland;
        if (!string.IsNullOrEmpty(env("DISPLAY"))) return SessionKind.X11;
        return SessionKind.Unknown;
    }

    public static SessionKind Detect() => Detect(Environment.GetEnvironmentVariable);
}
