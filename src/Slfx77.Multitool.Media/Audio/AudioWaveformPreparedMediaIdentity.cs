using System.Text;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Copies bounded source occurrence and timing identity independently of presentation labels and source paths.</summary>
internal static class AudioWaveformPreparedMediaIdentity
{
    private static readonly UTF8Encoding IdentityEncoding = new(false, true);

    /// <summary>Validates membership and unique persistence identity before snapshotting the selected audio metadata.</summary>
    internal static AudioWaveformCacheKey Create(DecodedMediaTrack selected, DecodedMediaDescription description,
        AssetReference? sourceReference)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(description.Tracks);
        if (description.Tracks.Count is < 1 or > 256 || description.Duration < TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Waveform identity requires a bounded source catalog and nonnegative declared duration.",
                nameof(description));
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        DecodedMediaTrack? occurrence = null;
        var persistenceMatches = 0;
        foreach (var track in description.Tracks)
        {
            if (track is null || string.IsNullOrWhiteSpace(track.Id) || !ids.Add(track.Id))
            {
                throw new ArgumentException("Waveform source occurrence identities are missing or duplicated.",
                    nameof(description));
            }

            if (track.Id == selected.Id)
            {
                occurrence = track;
            }

            if (selected.NativeId is not null && track.Kind == DecodedMediaKind.Audio &&
                track.NativeId == selected.NativeId && track.NativeIndex == selected.NativeIndex)
            {
                persistenceMatches++;
            }
        }

        if (occurrence is null || (selected.NativeId is not null && persistenceMatches != 1))
        {
            throw new ArgumentException("The selected audio occurrence is absent or ambiguous in its source catalog.",
                nameof(selected));
        }

        var result = Encode(selected, description, sourceReference);
        if (!result.Equals(Encode(occurrence, description, sourceReference)))
        {
            throw new ArgumentException("Selected audio metadata does not match its source occurrence.",
                nameof(selected));
        }

        return result;
    }

    /// <summary>
    ///     Serializes only invariant decoding inputs; BinaryWriter length-prefixes all strings and optional values
    ///     explicitly.
    /// </summary>
    private static AudioWaveformCacheKey Encode(DecodedMediaTrack track, DecodedMediaDescription description,
        AssetReference? sourceReference)
    {
        if (track.Kind != DecodedMediaKind.Audio || !track.IsSupported ||
            track.Audio is not { SampleRate: > 0, Channels: > 0 } audio ||
            audio.Channels > AudioWaveformEnvelope.MaximumChannels || track.NativeIndex < 0 ||
            string.IsNullOrWhiteSpace(track.Codec))
        {
            throw new ArgumentException(
                "Waveform identity requires supported audio with complete PCM and codec metadata.", nameof(track));
        }

        var identity = track.NativeId ?? track.Id;
        if (string.IsNullOrWhiteSpace(identity) ||
            (track.NativeId is null && identity.StartsWith("native-item:", StringComparison.Ordinal)) ||
            IsAbsolutePath(identity))
        {
            throw new ArgumentException("A stable original audio occurrence identity is required for persistence.",
                nameof(track));
        }

        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, IdentityEncoding, true))
        {
            writer.Write("Multitool.Waveform.AudioOccurrence.v1");
            writer.Write(track.NativeId is not null);
            WriteText(writer, identity);
            writer.Write(track.NativeIndex.HasValue);
            if (track.NativeIndex is { } nativeIndex)
            {
                writer.Write(nativeIndex);
            }

            WriteText(writer, track.Codec);
            WriteText(writer, track.Revision);
            WriteText(writer, track.Platform);
            WriteText(writer, track.Language);
            writer.Write(audio.SampleRate);
            writer.Write(audio.Channels);
            writer.Write(description.TimelineOrigin.Ticks);
            writer.Write(description.Duration.HasValue);
            if (description.Duration is { } duration)
            {
                writer.Write(duration.Ticks);
            }

            writer.Write(sourceReference is not null);
            if (sourceReference is not null)
            {
                WriteText(writer, sourceReference.SourceId);
                WriteText(writer, sourceReference.Path);
                WriteText(writer, sourceReference.OccurrenceId);
            }
        }

        return new AudioWaveformCacheKey(bytes.ToArray());
    }

    /// <summary>Bounds metadata before encoding while retaining null separately from an explicitly empty source value.</summary>
    private static void WriteText(BinaryWriter writer, string? value)
    {
        writer.Write(value is not null);
        if (value is null)
        {
            return;
        }

        if (IdentityEncoding.GetByteCount(value) > 4096)
        {
            throw new ArgumentException("Waveform identity metadata exceeds the supported UTF-8 field bound.",
                nameof(value));
        }

        writer.Write(value);
    }

    /// <summary>Rejects Windows and Unix absolute path spellings consistently on all supported host platforms.</summary>
    private static bool IsAbsolutePath(string identity)
    {
        return identity[0] is '/' or '\\' ||
               (identity.Length >= 3 && char.IsAsciiLetter(identity[0]) && identity[1] == ':' &&
                identity[2] is '/' or '\\') ||
               identity.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
    }
}
