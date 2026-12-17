using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains an observed native selection and binds it to a complete decoded catalog over the same immutable input.</summary>
/// <remarks>
///     Native occurrence IDs and per-kind positions are not decoder stream IDs. Correspondence requires a
///     unique complete metadata bijection for each selected kind. Labels and unrelated native IDs never disambiguate
///     repeated encodings. Missing or ambiguous evidence refuses recovery instead of playing another soundtrack.
/// </remarks>
internal sealed class NativeMediaFallbackSelection
{
    private const int MaximumTracks = 256;

    // MFAudioFormat_Vorbis from Windows SDK mfapi.h; container names are not codec identities.
    private static readonly Guid VorbisSubtype = new("8D2FD10B-5841-4A6B-8905-588FEC1ADED9");
    private readonly DecodedMediaTrack[] _native;
    private readonly DecodedMediaTrackSelection _selection;

    /// <summary>Copies the last complete native observations before their playback item is retired.</summary>
    /// <param name="nativeTracks">All native audio and video occurrences over the retained source.</param>
    /// <param name="selection">The observed selected occurrences, retaining explicitly disabled media kinds.</param>
    /// <exception cref="NotSupportedException">The catalog or selection is incomplete or invalid.</exception>
    internal NativeMediaFallbackSelection(IReadOnlyList<DecodedMediaTrack> nativeTracks,
        DecodedMediaTrackSelection selection)
    {
        ArgumentNullException.ThrowIfNull(nativeTracks);
        ArgumentNullException.ThrowIfNull(selection);
        ValidateCatalog(nativeTracks);
        if (selection.AudioTrackId is null && selection.VideoTrackId is null)
        {
            throw new NotSupportedException("There is no observed native track selection to preserve.");
        }

        ValidateSelected(nativeTracks, selection.AudioTrackId, DecodedMediaKind.Audio);
        ValidateSelected(nativeTracks, selection.VideoTrackId, DecodedMediaKind.Video);
        _native = nativeTracks.ToArray();
        _selection = selection;
    }

    /// <summary>Copies the retained native observations into one application's final-decline context.</summary>
    /// <param name="input">The exact input registered for this request.</param>
    /// <param name="decline">The exact cleanup-safe final chain decline caught by the request.</param>
    /// <returns>An immutable observation snapshot without exposing native item or session ownership.</returns>
    internal NativeMediaFinalDeclineContext CreateFinalDeclineContext(MediaDecoderInput input,
        MediaDecoderProvidersDeclinedException decline)
    {
        return new NativeMediaFinalDeclineContext(input, decline, _native, _selection);
    }

    /// <summary>Maps both media kinds without changing decoder state or substituting its default selection.</summary>
    /// <param name="decodedTracks">The complete replacement catalog for the same prepared bytes.</param>
    /// <returns>Corresponding supported occurrences, with disabled kinds still disabled.</returns>
    /// <exception cref="NotSupportedException">
    ///     Either selected kind has missing, contradictory, unsupported or ambiguous
    ///     correspondence.
    /// </exception>
    internal DecodedMediaTrackSelection Resolve(IReadOnlyList<DecodedMediaTrack> decodedTracks)
    {
        ArgumentNullException.ThrowIfNull(decodedTracks);
        ValidateCatalog(decodedTracks);
        return new DecodedMediaTrackSelection(
            ResolveKind(decodedTracks, _selection.VideoTrackId, DecodedMediaKind.Video),
            ResolveKind(decodedTracks, _selection.AudioTrackId, DecodedMediaKind.Audio));
    }

    /// <summary>Requires one unique counterpart for every occurrence of an enabled kind, including unselected peers.</summary>
    private string? ResolveKind(IReadOnlyList<DecodedMediaTrack> decoded, string? selected, DecodedMediaKind kind)
    {
        if (selected is null)
        {
            return null;
        }

        var nativeKind = _native.Where(track => track.Kind == kind).ToArray();
        var decodedKind = decoded.Where(track => track.Kind == kind).ToArray();
        if (nativeKind.Length != decodedKind.Length)
        {
            throw new NotSupportedException("Fallback track catalogs have different occurrence counts.");
        }

        var candidates = new Dictionary<(string Codec, int First, int Second, string Language), DecodedMediaTrack>();
        foreach (var track in decodedKind)
        {
            if (!candidates.TryAdd(Key(track), track))
            {
                throw new NotSupportedException(
                    "Fallback track occurrences are indistinguishable by their available metadata.");
            }
        }

        DecodedMediaTrack? result = null;
        foreach (var track in nativeKind)
        {
            var nativeKey = Key(track);
            if (!candidates.Remove(nativeKey, out var match))
            {
                throw new NotSupportedException(
                    CorrespondenceFailure(kind, nativeKey, candidates.Keys));
            }

            if (track.Id == selected)
            {
                result = match;
            }
        }

        if (result is null || !result.IsSupported || candidates.Count != 0)
        {
            throw new NotSupportedException("The selected native track has no uniquely supported fallback occurrence.");
        }

        return result.Id;
    }

    /// <summary>Reports bounded normalized signatures without exposing source paths, labels or occurrence IDs.</summary>
    /// <param name="kind">The selected media kind whose complete correspondence failed.</param>
    /// <param name="native">The native signature with no remaining exact counterpart.</param>
    /// <param name="fallback">Unmatched decoded signatures in their original catalog order.</param>
    /// <returns>The original refusal with enough bounded metadata to identify the contradictory fields.</returns>
    private static string CorrespondenceFailure(DecodedMediaKind kind,
        (string Codec, int First, int Second, string Language) native,
        IReadOnlyCollection<(string Codec, int First, int Second, string Language)> fallback)
    {
        const int maximumSignatures = 8;
        var signatures =
            string.Join("; ", fallback.Take(maximumSignatures).Select(key => DescribeSignature(kind, key)));
        var omitted = fallback.Count > maximumSignatures
            ? FormattableString.Invariant($"; ... ({fallback.Count - maximumSignatures} more)")
            : string.Empty;
        return "Native and fallback track catalogs have ambiguous or contradictory metadata. " +
               FormattableString.Invariant($"Native {kind}: {DescribeSignature(kind, native)}. ") +
               FormattableString.Invariant($"Remaining fallback {kind} ({fallback.Count}): {signatures}{omitted}.");
    }

    /// <summary>Formats only fields that participate in correspondence, bounding long normalized language subtags.</summary>
    /// <param name="kind">Determines whether geometry means rate/channels or stored width/height.</param>
    /// <param name="key">An already validated normalized correspondence key.</param>
    /// <returns>An invariant diagnostic signature with no original source identity.</returns>
    private static string DescribeSignature(DecodedMediaKind kind,
        (string Codec, int First, int Second, string Language) key)
    {
        var language = key.Language.Length == 0 ? "<unknown>"
            : key.Language.Length > 64 ? key.Language[..64] + "..." : key.Language;
        return kind == DecodedMediaKind.Audio
            ? FormattableString.Invariant(
                $"codec={key.Codec}, rate={key.First}, channels={key.Second}, language={language}")
            : FormattableString.Invariant(
                $"codec={key.Codec}, width={key.First}, height={key.Second}, language={language}");
    }

    /// <summary>Validates bounded occurrence identities without imposing a relationship between backend identifier namespaces.</summary>
    private static void ValidateCatalog(IReadOnlyList<DecodedMediaTrack> tracks)
    {
        if (tracks.Count is < 1 or > MaximumTracks)
        {
            throw new NotSupportedException("Fallback correspondence requires a complete bounded track catalog.");
        }

        var identities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            if (track is null || string.IsNullOrWhiteSpace(track.Id) || !identities.Add(track.Id) ||
                !Enum.IsDefined(track.Kind))
            {
                throw new NotSupportedException(
                    "Fallback track catalogs contain invalid or duplicate occurrence identities.");
            }
        }
    }

    /// <summary>Rejects a stale identity or a selection from another media kind before source retirement.</summary>
    private static void ValidateSelected(IReadOnlyList<DecodedMediaTrack> tracks, string? id, DecodedMediaKind kind)
    {
        if (id is not null && !tracks.Any(track => track.Id == id && track.Kind == kind))
        {
            throw new NotSupportedException("The observed native track selection is absent from its source catalog.");
        }
    }

    /// <summary>Builds a conservative source signature; repeated signatures remain ambiguous even when labels differ.</summary>
    private static (string Codec, int First, int Second, string Language) Key(DecodedMediaTrack track)
    {
        var codec = Codec(track.Codec, track.Kind);
        var language = NativeMediaTrackLanguage.Normalize(track.Language);
        if (track.Kind == DecodedMediaKind.Audio && track.Audio is
                { SampleRate: > 0, Channels: > 0 and <= AudioWaveformEnvelope.MaximumChannels } audio)
        {
            return (codec, audio.SampleRate, audio.Channels, language);
        }

        if (track.Kind == DecodedMediaKind.Video && track.Video is { StoredWidth: > 0, StoredHeight: > 0 } video)
        {
            return (codec, video.StoredWidth, video.StoredHeight, language);
        }

        throw new NotSupportedException("Fallback correspondence requires original audio or video geometry.");
    }

    /// <summary>Recognizes explicit Windows and FFmpeg encoding names; an unknown name is never a wildcard.</summary>
    private static string Codec(string name, DecodedMediaKind kind)
    {
        if (kind == DecodedMediaKind.Audio && Guid.TryParse(name, out var subtype) && subtype == VorbisSubtype)
        {
            return "vorbis";
        }

        var normalized = name?.ToUpperInvariant();
        return (kind, normalized) switch
        {
            (DecodedMediaKind.Audio, "AAC") => "aac",
            (DecodedMediaKind.Audio, "MP3") => "mp3",
            (DecodedMediaKind.Audio, "PCM" or "PCM_U8" or "PCM_S16LE" or "PCM_S24LE" or "PCM_S32LE") => "pcm",
            (DecodedMediaKind.Audio, "FLOAT" or "PCM_F32LE" or "PCM_F64LE") => "float",
            (DecodedMediaKind.Audio, "FLAC") => "flac",
            (DecodedMediaKind.Audio, "ALAC") => "alac",
            (DecodedMediaKind.Audio, "OPUS") => "opus",
            (DecodedMediaKind.Audio, "VORBIS") => "vorbis",
            (DecodedMediaKind.Video, "H264") => "h264",
            (DecodedMediaKind.Video, "H265" or "HEVC") => "hevc",
            (DecodedMediaKind.Video, "VP8" or "VP80") => "vp8",
            (DecodedMediaKind.Video, "VP9" or "VP90") => "vp9",
            _ => throw new NotSupportedException("The source codec has no verified fallback correspondence mapping.")
        };
    }
}
