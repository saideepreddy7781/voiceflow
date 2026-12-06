namespace Dictora.Core;

/// <summary>
/// Dictora used to be called VoiceFlow. This carries a person's data folder over to the new name on first
/// launch. Nothing is deleted from the old folder, and a file that already exists in the new one is never
/// overwritten.
/// </summary>
public static class LegacyMigration
{
    public const string OldName = "VoiceFlow";
    public const string Marker = ".migrated-from-voiceflow";

    /// <summary>Copies every file the new folder doesn't have yet. Returns how many were copied.</summary>
    public static int CopyDataFolder(string oldFolder, string newFolder)
    {
        if (!Directory.Exists(oldFolder)) return 0;
        var marker = Path.Combine(newFolder, Marker);
        if (File.Exists(marker)) return 0;
        Directory.CreateDirectory(newFolder);
        var copied = CopyMissing(oldFolder, newFolder);
        File.WriteAllText(marker, $"Copied from {OldName} on {DateTime.UtcNow:O}\n");
        return copied;
    }

    static int CopyMissing(string from, string to)
    {
        var copied = 0;
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (File.Exists(target)) continue;
            File.Copy(file, target);
            copied++;
        }
        foreach (var dir in Directory.GetDirectories(from))
            copied += CopyMissing(dir, Path.Combine(to, Path.GetFileName(dir)));
        return copied;
    }
}
