using System.Diagnostics;
using Dictora.Core.Audio;

namespace Dictora.Linux;

public interface IRecorder
{
    bool IsRecording { get; }
    void Start();

    /// <summary>Stops and returns the recording as a WAV file, or null if it was too short to hold speech.</summary>
    Task<byte[]?> StopAsync();
}

/// <summary>Records the microphone with parec, which PulseAudio and PipeWire both provide. Mono, 16 kHz, 16-bit.</summary>
public sealed class ParecRecorder : IRecorder
{
    public static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(2);
    const int BytesPerSecond = 16_000 * 2;
    Process? _process;
    MemoryStream? _pcm;
    Task? _reader;

    public bool IsRecording => _process is { HasExited: false };

    public void Start()
    {
        if (IsRecording) return;
        var info = new ProcessStartInfo("parec")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in new[] { "--format=s16le", "--rate=16000", "--channels=1", "--latency-msec=20" }) info.ArgumentList.Add(a);
        _pcm = new MemoryStream();
        _process = Process.Start(info) ?? throw new InvalidOperationException("Could not start parec. Install pulseaudio-utils.");
        var pcm = _pcm;
        var stream = _process.StandardOutput.BaseStream;
        _reader = Task.Run(async () =>
        {
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                if (pcm.Length >= MaxLength.TotalSeconds * BytesPerSecond) break;
                pcm.Write(buffer, 0, read);
            }
        });
    }

    public async Task<byte[]?> StopAsync()
    {
        var process = _process;
        if (process == null || _pcm == null) return null;
        try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
        try { await (_reader ?? Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); } catch (TimeoutException) { }
        process.Dispose();
        _process = null;
        var pcm = _pcm.ToArray();
        _pcm = null;
        return Pcm.ToWav(pcm);
    }
}

public static class Pcm
{
    public const double MinimumSeconds = 0.3;

    /// <summary>Wraps raw 16-bit mono 16 kHz audio in a WAV file, or returns null if it is shorter than 0.3 seconds.</summary>
    public static byte[]? ToWav(ReadOnlySpan<byte> pcm)
    {
        if (pcm.Length < MinimumSeconds * 16_000 * 2) return null;
        var samples = new float[pcm.Length / 2];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pcm[(i * 2)..]) / 32768f;
        return AudioMath.Wav(samples);
    }
}
