using Xunit;

namespace Dictora.Linux.Tests;

public class SecretStoreTests
{
    [Fact]
    public async Task Saving_sends_the_key_on_stdin_never_in_the_command_line()
    {
        var run = new FakeRunner("secret-tool");
        await new SecretStore(run, _ => null).SaveGroqKeyAsync("  gsk_secret_value  ");
        var call = Assert.Single(run.Calls);
        Assert.Equal("gsk_secret_value", call.Stdin);
        Assert.DoesNotContain(call.Args, a => a.Contains("gsk_secret_value"));
    }

    [Fact]
    public async Task Reads_the_key_from_the_keyring()
    {
        var run = new FakeRunner("secret-tool");
        run.Results["secret-tool"] = new CommandResult(0, "gsk_from_keyring\n", "");
        Assert.Equal("gsk_from_keyring", await new SecretStore(run, _ => null).GetGroqKeyAsync());
    }

    [Fact]
    public async Task Falls_back_to_the_environment_variable()
    {
        var store = new SecretStore(new FakeRunner(), k => k == "GROQ_API_KEY" ? " gsk_env " : null);
        Assert.Equal("gsk_env", await store.GetGroqKeyAsync());
    }

    [Fact]
    public async Task No_key_anywhere_is_null()
    {
        var run = new FakeRunner("secret-tool");
        run.Results["secret-tool"] = new CommandResult(1, "", "");
        Assert.Null(await new SecretStore(run, _ => null).GetGroqKeyAsync());
    }

    [Fact]
    public async Task Saving_without_a_keyring_explains_what_to_install()
    {
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => new SecretStore(new FakeRunner(), _ => null).SaveGroqKeyAsync("k"));
        Assert.Contains("libsecret-tools", e.Message);
    }
}
