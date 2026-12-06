using System.Diagnostics;
using System.Text;

namespace Dictora.Linux;

public sealed record CommandResult(int ExitCode, string Output, string Error)
{
    public bool Ok => ExitCode == 0;
}

/// <summary>Runs other programs. Everything Dictora does to the desktop goes through this, so tests can fake it.</summary>
public interface ICommandRunner
{
    /// <summary>Whether <paramref name="program"/> is on the PATH.</summary>
    bool Exists(string program);

    /// <summary>
    /// Runs a program with an argument list (never through a shell, so dictated text can't be run as a command).
    /// <paramref name="stdin"/> is written to the program's input.
    /// </summary>
    Task<CommandResult> RunAsync(string program, IReadOnlyList<string> args, string? stdin = null, TimeSpan? timeout = null,
                                 CancellationToken cancel = default);
}

public sealed class ProcessRunner : ICommandRunner
{
    public bool Exists(string program)
    {
        if (program.Contains('/')) return File.Exists(program);
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        return path.Split(':', StringSplitOptions.RemoveEmptyEntries).Any(dir => File.Exists(Path.Combine(dir, program)));
    }

    public async Task<CommandResult> RunAsync(string program, IReadOnlyList<string> args, string? stdin = null, TimeSpan? timeout = null,
                                              CancellationToken cancel = default)
    {
        var info = new ProcessStartInfo(program)
        {
            RedirectStandardInput = stdin != null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = new Process { StartInfo = info };
        try { process.Start(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            return new CommandResult(127, "", $"{program} is not installed");
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(10));
        var output = process.StandardOutput.ReadToEndAsync(cts.Token);
        var error = process.StandardError.ReadToEndAsync(cts.Token);
        try
        {
            if (stdin != null)
            {
                await process.StandardInput.WriteAsync(stdin.AsMemory(), cts.Token).ConfigureAwait(false);
                process.StandardInput.Close();
            }
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return new CommandResult(process.ExitCode, await output.ConfigureAwait(false), await error.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            return new CommandResult(124, "", $"{program} timed out");
        }
    }
}
