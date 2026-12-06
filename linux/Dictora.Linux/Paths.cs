namespace Dictora.Linux;

/// <summary>Where Dictora keeps its files, following the XDG folders.</summary>
public static class Paths
{
    public static string ConfigFolder(Func<string, string?> env)
    {
        var baseDir = env("XDG_CONFIG_HOME") is { Length: > 0 } x ? x : Path.Combine(env("HOME") ?? "/tmp", ".config");
        return Path.Combine(baseDir, "dictora");
    }

    /// <summary>The socket the service listens on. It lives in the per-user runtime folder, which only that user can open.</summary>
    public static string SocketPath(Func<string, string?> env, uint uid)
    {
        if (env("XDG_RUNTIME_DIR") is { Length: > 0 } run) return Path.Combine(run, "dictora.sock");
        return Path.Combine("/tmp", $"dictora-{uid}.sock");
    }

    public static string ConfigFolder() => ConfigFolder(Environment.GetEnvironmentVariable);

    public static string SocketPath() => SocketPath(Environment.GetEnvironmentVariable, Interop.CurrentUid());
}

internal static class Interop
{
    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "getuid")]
    static extern uint GetUid();

    public static uint CurrentUid()
    {
        try { return GetUid(); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return 0; }
    }
}
