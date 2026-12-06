using Dictora.Core;
using Xunit;

namespace Dictora.Core.Tests;

public class LegacyMigrationTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "dictora-mig-" + Guid.NewGuid().ToString("N"));
    string Old => Path.Combine(_root, "VoiceFlow");
    string New => Path.Combine(_root, "Dictora");

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void Copies_files_and_subfolders_and_keeps_the_old_ones()
    {
        Directory.CreateDirectory(Path.Combine(Old, "meetings"));
        File.WriteAllText(Path.Combine(Old, "history.json"), "h");
        File.WriteAllText(Path.Combine(Old, "meetings", "m1.json"), "m");

        var copied = LegacyMigration.CopyDataFolder(Old, New);

        Assert.Equal(2, copied);
        Assert.Equal("h", File.ReadAllText(Path.Combine(New, "history.json")));
        Assert.Equal("m", File.ReadAllText(Path.Combine(New, "meetings", "m1.json")));
        Assert.True(File.Exists(Path.Combine(Old, "history.json")));
    }

    [Fact]
    public void Never_overwrites_a_file_the_new_folder_has()
    {
        Directory.CreateDirectory(Old); Directory.CreateDirectory(New);
        File.WriteAllText(Path.Combine(Old, "history.json"), "old");
        File.WriteAllText(Path.Combine(New, "history.json"), "new");

        LegacyMigration.CopyDataFolder(Old, New);

        Assert.Equal("new", File.ReadAllText(Path.Combine(New, "history.json")));
    }

    [Fact]
    public void Runs_once()
    {
        Directory.CreateDirectory(Old);
        File.WriteAllText(Path.Combine(Old, "a.json"), "a");
        LegacyMigration.CopyDataFolder(Old, New);
        File.WriteAllText(Path.Combine(Old, "b.json"), "b");

        Assert.Equal(0, LegacyMigration.CopyDataFolder(Old, New));
        Assert.False(File.Exists(Path.Combine(New, "b.json")));
    }

    [Fact]
    public void A_fresh_install_does_nothing()
    {
        Assert.Equal(0, LegacyMigration.CopyDataFolder(Old, New));
        Assert.False(Directory.Exists(New));
    }
}
