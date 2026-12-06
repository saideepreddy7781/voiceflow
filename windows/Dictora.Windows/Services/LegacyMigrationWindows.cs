using Dictora.Core;
using Dictora.Windows.Native;
using Microsoft.Win32;

namespace Dictora.Windows;

/// <summary>
/// The Windows half of moving from VoiceFlow to Dictora: the data folder, the saved API keys in Credential
/// Manager, and the "Start with Windows" entry. Runs at every launch but does work only the first time.
/// </summary>
internal static class LegacyMigrationWindows
{
    public static void Run()
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var copied = LegacyMigration.CopyDataFolder(Path.Combine(appData, LegacyMigration.OldName), Path.Combine(appData, "Dictora"));

            var oldKeys = new CredentialStore(LegacyMigration.OldName + "/");
            var newKeys = new CredentialStore();
            foreach (var key in Enum.GetValues<SecretKey>())
            {
                if (newKeys.Contains(key) || oldKeys.Read(key) is not { Length: > 0 } value) continue;
                newKeys.Save(key, value);
            }

            // A "Start with Windows" entry under the old name moves to the new one.
            using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (run?.GetValue(LegacyMigration.OldName) != null)
            {
                run.DeleteValue(LegacyMigration.OldName, throwOnMissingValue: false);
                StartupRegistration.Set(true);
            }
            if (copied > 0) Logger.Info($"Carried {copied} files over from {LegacyMigration.OldName}.");
        }
        catch (Exception e)
        {
            // Never stop the app from starting because an old install could not be read.
            Logger.Error("Could not carry data over from the old VoiceFlow install", e);
        }
    }
}
