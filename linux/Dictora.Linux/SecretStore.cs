namespace Dictora.Linux;

/// <summary>
/// The Groq key lives in the desktop keyring (GNOME Keyring or KWallet, through libsecret's secret-tool).
/// It is never written to a settings file. For servers without a keyring, the GROQ_API_KEY environment
/// variable works too.
/// </summary>
public sealed class SecretStore(ICommandRunner run, Func<string, string?> env)
{
    const string Service = "dictora";
    const string Account = "groq";

    public bool HasKeyring => run.Exists("secret-tool");

    public async Task<string?> GetGroqKeyAsync(CancellationToken cancel = default)
    {
        if (HasKeyring)
        {
            var found = await run.RunAsync("secret-tool", ["lookup", "service", Service, "account", Account], cancel: cancel).ConfigureAwait(false);
            if (found.Ok && found.Output.Trim() is { Length: > 0 } key) return key;
        }
        return env("GROQ_API_KEY")?.Trim() is { Length: > 0 } fromEnv ? fromEnv : null;
    }

    public async Task SaveGroqKeyAsync(string key, CancellationToken cancel = default)
    {
        if (!HasKeyring) throw new InvalidOperationException("No keyring found. Install libsecret-tools (sudo apt install libsecret-tools), or set GROQ_API_KEY.");
        var result = await run.RunAsync("secret-tool", ["store", "--label", "Dictora Groq API key", "service", Service, "account", Account], key.Trim(), cancel: cancel).ConfigureAwait(false);
        if (!result.Ok) throw new InvalidOperationException($"The keyring refused the key: {result.Error.Trim()}");
    }

    public async Task DeleteGroqKeyAsync(CancellationToken cancel = default)
    {
        if (HasKeyring) await run.RunAsync("secret-tool", ["clear", "service", Service, "account", Account], cancel: cancel).ConfigureAwait(false);
    }
}
