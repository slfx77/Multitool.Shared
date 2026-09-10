using Windows.Media.Core;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Owns a small generated silent PCM WAVE and a real Windows MediaPlayer used by the stock-control demonstration.</summary>
internal sealed class GeneratedWaveSource : IDisposable
{
    private readonly string _path;
    private readonly MediaSource _source;
    private bool _disposed;

    /// <summary>Creates a finite local WAVE with bounded write buffers and prepares manual native playback.</summary>
    public GeneratedWaveSource()
    {
        _path = Path.Combine(Path.GetTempPath(), "Multitool.ControlGallery." + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            WriteWave(_path);
            _source = MediaSource.CreateFromUri(new Uri(_path));
            Player = new MediaPlayer { Source = _source, Volume = 0.05, AutoPlay = false };
        }
        catch
        {
            File.Delete(_path);
            throw;
        }
    }

    /// <summary>The native player borrowed by the gallery's MediaPlayerElement.</summary>
    public MediaPlayer Player { get; }

    /// <summary>Releases the native player, its source and its generated file after the view detaches.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Player.Pause();
        Player.Source = null;
        Player.Dispose();
        _source.Dispose();
        File.Delete(_path);
    }

    /// <summary>Writes ninety seconds of 8 kHz mono unsigned PCM silence using one 4 KiB sample block.</summary>
    private static void WriteWave(string path)
    {
        const int sampleRate = 8000;
        const int sampleCount = sampleRate * 90;
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + sampleCount);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate);
        writer.Write((ushort)1);
        writer.Write((ushort)8);
        writer.Write("data"u8);
        writer.Write(sampleCount);
        var block = new byte[4096];
        Array.Fill(block, (byte)128);
        for (var written = 0; written < sampleCount; written += block.Length)
            writer.Write(block, 0, Math.Min(block.Length, sampleCount - written));
    }
}
