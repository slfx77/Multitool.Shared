using System.Globalization;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Binds complete audio catalogs through unique corroborated metadata while retaining distinct native ID namespaces.</summary>
/// <remarks>The caller retains the same immutable prepared bytes for both catalogs. Neither numeric IDs,
/// collection order nor display labels establish correspondence. Every occurrence must have one unique match,
/// including unselected peers; any missing metadata, contradictory catalog or indistinguishable pair rejects binding.</remarks>
internal static class NativePcmTrackBinding
{
    /// <summary>Resolves the selected catalog occurrence only after establishing a complete one-to-one audio correspondence.</summary>
    /// <param name="nativeAudioTracks">The complete WinRT audio catalog, including the selected occurrence.</param>
    /// <param name="sourceAudioTracks">All audio descriptors from the independent Media Foundation source over the same bytes.</param>
    /// <param name="selectedTrackId">The selected stable catalog ID, not its WinRT numeric ID or a source index.</param>
    /// <returns>The actual Media Foundation descriptor corresponding to the selected catalog occurrence.</returns>
    /// <exception cref="NotSupportedException">Catalogs are incomplete, unsupported, contradictory or ambiguous.</exception>
    internal static NativeFilePcmTrack Resolve(IReadOnlyList<DecodedMediaTrack> nativeAudioTracks,
        IReadOnlyList<NativeFilePcmTrack> sourceAudioTracks, string selectedTrackId)
    {
        ArgumentNullException.ThrowIfNull(nativeAudioTracks);
        ArgumentNullException.ThrowIfNull(sourceAudioTracks);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedTrackId);
        if (nativeAudioTracks.Count is < 1 or > 256 || nativeAudioTracks.Count != sourceAudioTracks.Count)
            throw new NotSupportedException("Native audio binding requires complete equal-sized catalogs within the stream limit.");
        var sources = new Dictionary<(Guid Codec, int Rate, int Channels, string Language), NativeFilePcmTrack>();
        var sourceIds = new HashSet<string>(StringComparer.Ordinal);
        var sourceIndexes = new HashSet<int>();
        foreach (var source in sourceAudioTracks)
        {
            if (source is null || string.IsNullOrWhiteSpace(source.NativeId) || !sourceIds.Add(source.NativeId) ||
                source.SourceStreamIndex < 0 || !sourceIndexes.Add(source.SourceStreamIndex))
                throw new NotSupportedException("The Media Foundation audio catalog has invalid or duplicate occurrences.");
            var key = Key(source.CodecSubtype, source.SampleRate, source.Channels, source.Language);
            if (!sources.TryAdd(key, source))
                throw new NotSupportedException("Media Foundation audio occurrences are indistinguishable by their available metadata.");
        }
        var catalogIds = new HashSet<string>(StringComparer.Ordinal);
        var nativeIds = new HashSet<string>(StringComparer.Ordinal);
        NativeFilePcmTrack? selected = null;
        foreach (var native in nativeAudioTracks)
        {
            if (native is null || native.Kind != DecodedMediaKind.Audio || !native.IsSupported ||
                string.IsNullOrWhiteSpace(native.Id) || !catalogIds.Add(native.Id) ||
                string.IsNullOrWhiteSpace(native.NativeId) || !nativeIds.Add(native.NativeId))
                throw new NotSupportedException("The WinRT audio catalog has invalid, unsupported or duplicate occurrences.");
            var key = Key(CodecGuid(native.Codec), native.Audio?.SampleRate, native.Audio?.Channels, native.Language);
            if (!sources.Remove(key, out var source))
                throw new NotSupportedException("The complete native audio catalogs have contradictory or ambiguous metadata.");
            if (string.Equals(native.Id, selectedTrackId, StringComparison.Ordinal)) selected = source;
        }
        if (selected is null || sources.Count != 0)
            throw new NotSupportedException("The selected native audio occurrence is absent from the complete catalog binding.");
        return selected;
    }

    /// <summary>Creates a bounded format key; absent language is explicitly unknown and never matches a named language.</summary>
    private static (Guid Codec, int Rate, int Channels, string Language) Key(Guid codec, int? rate, int? channels, string? language)
    {
        if (codec == Guid.Empty || rate is not > 0 || channels is not > 0 or > AudioWaveformEnvelope.MaximumChannels)
            throw new NotSupportedException("Native audio binding requires an original codec and complete PCM geometry.");
        return (codec, rate.Value, channels.Value, Language(language));
    }

    /// <summary>Maps standard Windows audio subtype names or explicit GUIDs without treating unknown codec names as equivalent.</summary>
    /// <remarks>GUIDs follow the installed Windows SDK mfapi.h and mmreg.h definitions. AAC and ADTS remain distinct subtypes.</remarks>
    private static Guid CodecGuid(string codec)
    {
        if (Guid.TryParse(codec, out var guid) && guid != Guid.Empty) return guid;
        var tag = codec?.ToUpperInvariant() switch
        {
            "PCM" => 0x0001,
            "FLOAT" => 0x0003,
            "MP3" => 0x0055,
            "AAC" => 0x1610,
            _ => throw new NotSupportedException("The native audio subtype has no verified Media Foundation GUID mapping.")
        };
        return new Guid(tag, 0, 0x0010, 0x80, 0, 0, 0xaa, 0, 0x38, 0x9b, 0x71);
    }

    /// <summary>Normalizes recognized ISO language aliases while keeping unknown language explicit.</summary>
    private static string Language(string? language)
    {
        if (string.IsNullOrWhiteSpace(language) || string.Equals(language, "und", StringComparison.OrdinalIgnoreCase)) return string.Empty;
        try
        {
            var code = CultureInfo.GetCultureInfo(language).ThreeLetterISOLanguageName.ToLowerInvariant();
            if (code.Length == 3 && code.All(character => char.IsAsciiLetter(character))) return code;
        }
        catch (CultureNotFoundException) { }
        // Some ICU/NLS versions do not expose ISO 639-2 names as cultures; these exact aliases remain standard.
        return language.ToLowerInvariant() switch
        {
            "eng" => "eng", "fra" or "fre" => "fra",
            _ => throw new NotSupportedException("The original audio language cannot be normalized for catalog binding.")
        };
    }
}
