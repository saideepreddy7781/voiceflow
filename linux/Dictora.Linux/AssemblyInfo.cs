using System.Runtime.Versioning;

// Dictora for Linux runs on Linux. macOS is allowed so the tests and a developer build run on a Mac too.
[assembly: SupportedOSPlatform("linux")]
[assembly: SupportedOSPlatform("macos")]
