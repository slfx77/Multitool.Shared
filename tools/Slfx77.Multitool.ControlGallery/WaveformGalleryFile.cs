using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Retains a generated WAVE file written with the actual shared bounded PCM exporter.</summary>
internal sealed class WaveformGalleryFile(string path) : IAsyncDisposable
{
    /// <summary>Streams the fixture to a unique native input, keeping waveform decoding outside the preparation wait.</summary>
    internal static async Task<PreparedMediaInput> PrepareAsync(bool silence, bool unknownDuration, bool available,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(), "Multitool.WaveformGallery." + Guid.NewGuid().ToString("N") + ".wav");
        var owner = new WaveformGalleryFile(path);
        try
        {
            await Task.Run(async () =>
            {
                await using var source = new WaveformGallerySource(silence, false, false);
                await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                    65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                await WaveExporter.ExportAsync(source, output, cancellationToken).ConfigureAwait(false);
            }, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var input = PreparedMediaInput.FromFile(path, owner);
            if (available) input.WithWaveformSource(_ => ValueTask.FromResult<Slfx77.Multitool.Core.Media.IAudioSource>(
                new WaveformGallerySource(silence, true, unknownDuration)));
            return input;
        }
        catch
        {
            await owner.DisposeAsync();
            throw;
        }
    }

    /// <summary>Deletes only the exact file allocated for this fixture, after native player and decoder retirement.</summary>
    public ValueTask DisposeAsync()
    {
        File.Delete(path);
        return ValueTask.CompletedTask;
    }
}
