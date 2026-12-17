// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>A made-up recording for the sample pages: a hummed tone with the rise and fall of speech. It plays only on request.</summary>
internal sealed class WorkspaceVoice : IAsyncDisposable
{
    private const int Rate = 16000;
    private readonly NativeMediaSession _session;

    private WorkspaceVoice(LocalizationController localization, bool volume)
    {
        View = new NativeMediaPreview { FitsPanel = true, ShowsVolume = volume, IsAudioOnly = true, ShowAudioWaveform = true, ShowFilteringToggle = false };
        View.SetLocalization(localization);
        _session = new NativeMediaSession(View);
    }

    internal NativeMediaPreview View { get; }

    /// <summary>Prepares the recording, paused at its start.</summary>
    internal static WorkspaceVoice Create(LocalizationController localization, double seconds, bool volume = false)
    {
        var voice = new WorkspaceVoice(localization, volume);
        byte[] wave = Hum(seconds);
        _ = voice._session.ReplaceAsync(async token =>
        {
            var input = await PreparedMediaInput.FromWaveAsync(wave, token);
            return input.WithWaveformSource(async next => await PcmWaveReader.OpenAsync(new MemoryStream(wave, writable: false), cancellationToken: next));
        }, autoPlay: false);
        return voice;
    }

    public ValueTask DisposeAsync() => _session.DisposeAsync();

    private static byte[] Hum(double seconds)
    {
        int count = (int)(Math.Clamp(seconds, .2, 30) * Rate);
        var wave = new byte[44 + (count * 2)];
        "RIFF"u8.CopyTo(wave);
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(4), 36 + (count * 2));
        "WAVEfmt "u8.CopyTo(wave.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(24), Rate);
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(28), Rate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(34), 16);
        "data"u8.CopyTo(wave.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(40), count * 2);
        for (int i = 0; i < count; i++)
        {
            double time = (double)i / Rate, rise = Math.Abs(Math.Sin(time * 9.1)) * Math.Abs(Math.Sin((time * 3.3) + .4)) * Math.Sin(Math.PI * i / count);
            BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(44 + (i * 2)), (short)(Math.Sin(time * 2 * Math.PI * 170) * rise * 14000));
        }
        return wave;
    }
}
