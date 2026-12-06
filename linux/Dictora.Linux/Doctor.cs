namespace Dictora.Linux;

public sealed record DoctorLine(bool Ok, bool Blocking, string Text);

/// <summary>Checks that everything Dictora needs is on this machine, and says how to fix what isn't.</summary>
public static class Doctor
{
    public static async Task<IReadOnlyList<DoctorLine>> RunAsync(ICommandRunner run, Func<string, string?> env, SecretStore secrets, string socketPath)
    {
        var lines = new List<DoctorLine>();
        void Add(bool ok, bool blocking, string good, string bad) => lines.Add(new DoctorLine(ok, blocking, ok ? good : bad));

        var session = Session.Detect(env);
        lines.Add(new DoctorLine(session != SessionKind.Unknown, false,
            session == SessionKind.Unknown ? "Can't tell if this is X11 or Wayland. Run Dictora from a desktop session." : $"Desktop session: {session}"));

        Add(run.Exists("parec"), true, "Microphone: parec found", "Microphone: parec is missing. Install it: sudo apt install pulseaudio-utils");

        switch (session)
        {
            case SessionKind.X11:
                Add(run.Exists("xdotool"), true, "Typing: xdotool found", "Typing: xdotool is missing. Install it: sudo apt install xdotool");
                break;
            case SessionKind.Wayland:
                var wtype = run.Exists("wtype");
                var paste = run.Exists("wl-copy");
                lines.Add(new DoctorLine(wtype || paste, wtype || paste ? false : true,
                    wtype ? "Typing: wtype found (works on KDE, Sway and Hyprland; GNOME needs the clipboard fallback)"
                    : paste ? "Typing: wl-copy found. Text goes to the clipboard and you press Ctrl+V"
                    : "Typing: install wl-clipboard (sudo apt install wl-clipboard) and optionally wtype"));
                break;
            default:
                Add(run.Exists("xdotool") || run.Exists("wtype") || run.Exists("wl-copy"), true, "Typing: a typing tool was found", "Typing: install xdotool (X11) or wl-clipboard (Wayland)");
                break;
        }

        Add(secrets.HasKeyring, false, "Key storage: keyring found", "Key storage: install libsecret-tools (sudo apt install libsecret-tools) or set GROQ_API_KEY");
        var key = await secrets.GetGroqKeyAsync().ConfigureAwait(false);
        Add(key != null, true, "Groq key: saved", "Groq key: none yet. Run: dictora set-key");
        Add(run.Exists("notify-send"), false, "Notifications: notify-send found", "Notifications: install libnotify-bin (sudo apt install libnotify-bin) to see status messages");

        string running;
        try { running = await DaemonClient.SendAsync(socketPath, "status").ConfigureAwait(false); }
        catch (InvalidOperationException) { running = ""; }
        Add(running.Length > 0, false, $"Service: running ({running})", "Service: not running. Start it: systemctl --user enable --now dictora");

        return lines;
    }
}
