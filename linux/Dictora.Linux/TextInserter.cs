namespace Dictora.Linux;

public enum InsertOutcome { Typed, Pasted, CopiedOnly, Failed }

public sealed record InsertResult(InsertOutcome Outcome, string Detail = "");

public interface IInserter
{
    Task<InsertResult> InsertAsync(string text, CancellationToken cancel = default);
}

/// <summary>
/// Puts the dictated text into the app you were using. X11 allows typing into other windows; Wayland doesn't, so
/// there it tries the compositor's virtual keyboard, then a paste through ydotool, and finally leaves the text on the
/// clipboard with a notice, which always works.
/// </summary>
public sealed class TextInserter(ICommandRunner run, SessionKind session) : IInserter
{
    internal sealed record Step(string Program, IReadOnlyList<string> Args, InsertOutcome Success, string? Stdin = null);

    /// <summary>The ordered ways to insert <paramref name="text"/> for this session. A step whose program is missing is skipped.</summary>
    internal static IReadOnlyList<IReadOnlyList<Step>> Plan(SessionKind session, string text)
    {
        // "--" ends the option list, so text that starts with "-" is typed and never read as a flag.
        var x11Type = new Step("xdotool", ["type", "--clearmodifiers", "--delay", "2", "--", text], InsertOutcome.Typed);
        var wtype = new Step("wtype", ["--", text], InsertOutcome.Typed);
        var wlCopy = new Step("wl-copy", ["--"], InsertOutcome.CopiedOnly, text);
        var ydotoolPaste = new Step("ydotool", ["key", "29:1", "47:1", "47:0", "29:0"], InsertOutcome.Pasted);
        var xclip = new Step("xclip", ["-selection", "clipboard"], InsertOutcome.CopiedOnly, text);

        IReadOnlyList<Step> x11 = [x11Type];
        IReadOnlyList<Step> wayland = [wtype];
        IReadOnlyList<Step> waylandPaste = [wlCopy, ydotoolPaste];
        IReadOnlyList<Step> clipboard = [wlCopy];
        IReadOnlyList<Step> x11Clipboard = [xclip];

        return session switch
        {
            SessionKind.X11 => [x11, x11Clipboard],
            SessionKind.Wayland => [wayland, waylandPaste, clipboard],
            _ => [x11, wayland, waylandPaste, clipboard, x11Clipboard],
        };
    }

    public async Task<InsertResult> InsertAsync(string text, CancellationToken cancel = default)
    {
        if (text.Length == 0) return new InsertResult(InsertOutcome.Failed, "nothing to insert");
        var lastError = "no way to type text was found. Install xdotool (X11) or wtype / wl-clipboard (Wayland)";
        foreach (var way in Plan(session, text))
        {
            if (way.Any(s => !run.Exists(s.Program))) continue;
            var ok = true;
            foreach (var step in way)
            {
                var result = await run.RunAsync(step.Program, step.Args, step.Stdin, TimeSpan.FromSeconds(10), cancel).ConfigureAwait(false);
                if (!result.Ok) { ok = false; lastError = $"{step.Program}: {result.Error.Trim()}"; break; }
            }
            if (ok) return new InsertResult(way[^1].Success);
        }
        return new InsertResult(InsertOutcome.Failed, lastError);
    }
}
