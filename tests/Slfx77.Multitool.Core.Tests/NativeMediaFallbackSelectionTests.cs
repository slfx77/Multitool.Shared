using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete catalog correspondence when retained native input moves to a decoded session.</summary>
public sealed class NativeMediaFallbackSelectionTests
{
    /// <summary>Order, numeric slots, source IDs and misleading labels do not override language and geometry.</summary>
    [Fact]
    public void ReversedCatalogsPreserveSelectedAlternateAudioAndVideo()
    {
        DecodedMediaTrack[] native =
        [
            Audio("native-en") with { NativeIndex = 0, NativeId = "1", Label = "French" },
            Video("native-small", width: 640, height: 480) with { NativeIndex = 1, NativeId = "2" },
            Audio("native-fr", "fr") with { NativeIndex = 2, NativeId = "3", Label = "English" },
            Video("native-large") with { NativeIndex = 3, NativeId = "4" }
        ];
        DecodedMediaTrack[] decoded =
        [
            Video("decoded-large") with { NativeIndex = 1, NativeId = "2" },
            Audio("decoded-fr", "fra", "aac") with { NativeIndex = 0, NativeId = "1", Label = "other" },
            Video("decoded-small", width: 640, height: 480) with { NativeIndex = 3, NativeId = "4" },
            Audio("decoded-en", "eng", "aac") with { NativeIndex = 2, NativeId = "3", Label = "French" }
        ];
        var beforeNative = native.ToArray();
        var beforeDecoded = decoded.ToArray();
        var result = Resolve(native, decoded, new DecodedMediaTrackSelection("native-large", "native-fr"));
        Assert.Equal(new DecodedMediaTrackSelection("decoded-large", "decoded-fr"), result);
        Assert.Equal(beforeNative, native);
        Assert.Equal(beforeDecoded, decoded);
    }

    /// <summary>Only verified codec aliases establish identity across the two decoder catalogs.</summary>
    /// <param name="nativeCodec">The native codec name.</param>
    /// <param name="decodedCodec">The known equivalent decoded codec name.</param>
    [Theory]
    [InlineData("AAC", "aac")]
    [InlineData("MP3", "mp3")]
    [InlineData("PCM", "pcm_u8")]
    [InlineData("PCM", "pcm_s16le")]
    [InlineData("PCM", "pcm_s24le")]
    [InlineData("PCM", "pcm_s32le")]
    [InlineData("FLOAT", "pcm_f32le")]
    [InlineData("FLOAT", "pcm_f64le")]
    [InlineData("Vorbis", "vorbis")]
    [InlineData("8D2FD10B-5841-4A6B-8905-588FEC1ADED9", "vorbis")]
    [InlineData("{8d2fd10b-5841-4a6b-8905-588fec1aded9}", "vorbis")]
    public void KnownAudioCodecAliasesMatch(string nativeCodec, string decodedCodec)
    {
        Assert.Equal(new DecodedMediaTrackSelection(null, "decoded"), Resolve(
            [Audio("native", codec: nativeCodec)], [Audio("decoded", codec: decodedCodec)],
            new DecodedMediaTrackSelection(null, "native")));
    }

    /// <summary>Vorbis correspondence cannot use another codec, a container name or an unverified subtype.</summary>
    /// <param name="nativeCodec">The original Windows encoding identity.</param>
    /// <param name="decodedCodec">The independently reported decoded encoding identity.</param>
    [Theory]
    [InlineData("Vorbis", "opus")]
    [InlineData("Vorbis", "pcm_s16le")]
    [InlineData("OGG", "vorbis")]
    [InlineData("unknown", "vorbis")]
    [InlineData("8D2FD10B-5841-4A6B-8905-588FEC1ADED8", "vorbis")]
    [InlineData("Vorbis", "unknown")]
    public void UnverifiedVorbisCorrespondenceRefuses(string nativeCodec, string decodedCodec)
    {
        Assert.Throws<NotSupportedException>(() => Resolve(
            [Audio("native", codec: nativeCodec)], [Audio("decoded", codec: decodedCodec)],
            new DecodedMediaTrackSelection(null, "native")));
    }

    /// <summary>Native PCM output metadata never aliases the authored Vorbis codec during general playback recovery.</summary>
    [Fact]
    public void SolePcmAndVorbisRemainDifferentInGeneralPlaybackCorrespondence()
    {
        Assert.Throws<NotSupportedException>(() => Resolve(
            [Audio("native", codec: "PCM")], [Audio("decoded", codec: "vorbis")],
            new DecodedMediaTrackSelection(null, "native")));
    }

    /// <summary>A refusal exposes bounded normalized differences without leaking source identities or accepting a mismatch.</summary>
    [Fact]
    public void ContradictoryMetadataReportsBoundedSignaturesWithoutSourcePaths()
    {
        var native = Enumerable.Range(0, 9)
            .Select(index => Audio($"private-source-native-{index}", null, "Vorbis", 24000 + index)).ToArray();
        native[0] = native[0] with { Audio = new DecodedAudioFormat(24000, 1) };
        var decoded = Enumerable.Range(0, 9)
            .Select(index => Audio($"private-source-decoded-{index}", "en-US", "vorbis", 48000 + index) with
            {
                Label = "C:/private-source/voice.ogg", NativeId = "private-source-stream"
            }).ToArray();

        var failure = Assert.Throws<NotSupportedException>(() => Resolve(native, decoded,
            new DecodedMediaTrackSelection(null, native[0].Id)));

        Assert.Contains("Native Audio: codec=vorbis, rate=24000, channels=1, language=<unknown>",
            failure.Message, StringComparison.Ordinal);
        Assert.Contains("Remaining fallback Audio (9): codec=vorbis, rate=48000, channels=2, language=eng-us",
            failure.Message, StringComparison.Ordinal);
        Assert.Contains("rate=48007", failure.Message, StringComparison.Ordinal);
        Assert.Contains("... (1 more)", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("rate=48008", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private-source", failure.Message, StringComparison.Ordinal);
        Assert.InRange(failure.Message.Length, 1, 1499);
    }

    /// <summary>Recognizing Vorbis audio never admits an identically named video encoding.</summary>
    [Fact]
    public void VorbisCannotEstablishVideoCorrespondence()
    {
        Assert.Throws<NotSupportedException>(() => Resolve(
            [Video("native", "Vorbis")], [Video("decoded", "vorbis")],
            new DecodedMediaTrackSelection("native", null)));
        Assert.Throws<NotSupportedException>(() => Resolve(
            [Video("native", "8D2FD10B-5841-4A6B-8905-588FEC1ADED9")],
            [Video("decoded", "8D2FD10B-5841-4A6B-8905-588FEC1ADED9")],
            new DecodedMediaTrackSelection("native", null)));
    }

    /// <summary>H.264 and HEVC aliases match only within their respective codec families.</summary>
    /// <param name="nativeCodec">The native video codec name.</param>
    /// <param name="decodedCodec">The known equivalent decoded codec name.</param>
    [Theory]
    [InlineData("H264", "h264")]
    [InlineData("HEVC", "hevc")]
    [InlineData("HEVC", "h265")]
    public void KnownVideoCodecAliasesMatch(string nativeCodec, string decodedCodec)
    {
        Assert.Equal(new DecodedMediaTrackSelection("decoded", null), Resolve(
            [Video("native", nativeCodec)], [Video("decoded", decodedCodec)],
            new DecodedMediaTrackSelection("native", null)));
    }

    /// <summary>Known base aliases and case normalize while regional identities remain distinct.</summary>
    /// <param name="nativeLanguage">Original native language, including explicit unknown values.</param>
    /// <param name="decodedLanguage">Equivalent decoded language.</param>
    [Theory]
    [InlineData("en", "eng")]
    [InlineData("fr", "fra")]
    [InlineData("eng-US", "en-us")]
    [InlineData(null, "und")]
    [InlineData("und", null)]
    [InlineData(null, null)]
    public void EquivalentLanguagesMatch(string? nativeLanguage, string? decodedLanguage)
    {
        Assert.Equal("decoded", Resolve([Audio("native", nativeLanguage)],
            [Audio("decoded", decodedLanguage)], new DecodedMediaTrackSelection(null, "native")).AudioTrackId);
    }

    /// <summary>A named language cannot match unknown language or a different regional occurrence.</summary>
    /// <param name="nativeLanguage">Original selected language.</param>
    /// <param name="decodedLanguage">Contradictory decoded language.</param>
    [Theory]
    [InlineData("en", "fr")]
    [InlineData("en", null)]
    [InlineData(null, "eng")]
    [InlineData("en-US", "en-GB")]
    public void DifferentLanguagesRefuse(string? nativeLanguage, string? decodedLanguage)
    {
        Assert.Throws<NotSupportedException>(() => Resolve([Audio("native", nativeLanguage)],
            [Audio("decoded", decodedLanguage)], new DecodedMediaTrackSelection(null, "native")));
    }

    /// <summary>Disabled kinds need no metadata correspondence and remain null after fallback.</summary>
    /// <param name="audio">Whether audio is selected and video disabled, rather than the reverse.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisabledKindDoesNotRequireBinding(bool audio)
    {
        var selected = audio ? Audio("native") : Video("native");
        var ignored = audio
            ? Video("ignored") with { Codec = "unknown", Video = null }
            : Audio("ignored") with { Codec = "unknown", Audio = null };
        var decoded = audio ? Audio("decoded") : Video("decoded");
        var selection = audio
            ? new DecodedMediaTrackSelection(null, "native")
            : new DecodedMediaTrackSelection("native", null);
        var expected = audio
            ? new DecodedMediaTrackSelection(null, "decoded")
            : new DecodedMediaTrackSelection("decoded", null);
        Assert.Equal(expected, Resolve([selected, ignored], [decoded], selection));
    }

    /// <summary>An unsupported native selection can recover, but its decoded counterpart must be supported.</summary>
    /// <param name="decodedSupported">Whether the selected decoded occurrence can actually be played.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupportIsRequiredOnTheSelectedDecodedOccurrence(bool decodedSupported)
    {
        DecodedMediaTrack[] native = [Audio("native-en") with { IsSupported = false }, Audio("native-fr", "fr")];
        DecodedMediaTrack[] decoded =
        [
            Audio("decoded-fr", "fra") with { IsSupported = false },
            Audio("decoded-en", "eng") with { IsSupported = decodedSupported }
        ];
        if (decodedSupported)
        {
            Assert.Equal("decoded-en",
                Resolve(native, decoded, new DecodedMediaTrackSelection(null, "native-en")).AudioTrackId);
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                Resolve(native, decoded, new DecodedMediaTrackSelection(null, "native-en")));
        }
    }

    /// <summary>A unique selected occurrence cannot hide ambiguous unselected peers in either catalog.</summary>
    /// <param name="ambiguousNative">Whether the indistinguishable peers are native rather than decoded.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AmbiguousPeersRefuseCompleteBinding(bool ambiguousNative)
    {
        DecodedMediaTrack[] unique = [Audio("selected"), Audio("peer-a", "fr"), Audio("peer-b", "fr", rate: 44100)];
        var ambiguous = unique.ToArray();
        ambiguous[2] = ambiguous[2] with { Audio = ambiguous[1].Audio, Language = "fra", Label = "different label" };
        Assert.Throws<NotSupportedException>(() => Resolve(ambiguousNative ? ambiguous : unique,
            ambiguousNative ? unique : ambiguous, new DecodedMediaTrackSelection(null, "selected")));
    }

    /// <summary>Even a selected match is refused if a peer is missing or contradicts the complete catalog.</summary>
    /// <param name="change">The peer-catalog mismatch independent of the selected occurrence.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("contradictory")]
    public void IncompleteOrContradictoryPeersRefuse(string change)
    {
        DecodedMediaTrack[] native = [Audio("native-en"), Audio("native-fr", "fr")];
        var decoded = new List<DecodedMediaTrack> { Audio("decoded-en"), Audio("decoded-fr", "fra") };
        if (change == "missing")
        {
            decoded.RemoveAt(1);
        }
        else if (change == "extra")
        {
            decoded.Add(Audio("extra", rate: 32000));
        }
        else
        {
            decoded[1] = decoded[1] with { Audio = new DecodedAudioFormat(44100, 2) };
        }

        Assert.Throws<NotSupportedException>(() =>
            Resolve(native, decoded, new DecodedMediaTrackSelection(null, "native-en")));
    }

    /// <summary>Missing and nonpositive geometry cannot establish complete audio or video identity.</summary>
    /// <param name="fault">The missing or malformed format field.</param>
    /// <param name="decodedFault">Whether the defect is in the decoded rather than native catalog.</param>
    [Theory]
    [InlineData("audio", false)]
    [InlineData("audio", true)]
    [InlineData("rate", false)]
    [InlineData("channels", true)]
    [InlineData("video", false)]
    [InlineData("video", true)]
    [InlineData("width", false)]
    [InlineData("height", true)]
    public void IncompleteMetadataRefuses(string fault, bool decodedFault)
    {
        var audio = fault is "audio" or "rate" or "channels";
        var valid = audio ? Audio("selected") : Video("selected");
        var invalid = fault switch
        {
            "audio" => valid with { Audio = null },
            "rate" => valid with { Audio = new DecodedAudioFormat(0, 2) },
            "channels" => valid with { Audio = new DecodedAudioFormat(48000, 0) },
            "video" => valid with { Video = null },
            "width" => valid with { Video = new DecodedVideoFormat(0, 1080, 1920, 1080) },
            _ => valid with { Video = new DecodedVideoFormat(1920, -1, 1920, 1080) }
        };
        var selection = audio
            ? new DecodedMediaTrackSelection(null, "selected")
            : new DecodedMediaTrackSelection("selected", null);
        Assert.Throws<NotSupportedException>(() => Resolve([decodedFault ? valid : invalid],
            [decodedFault ? invalid : valid], selection));
    }

    /// <summary>Known codec families and complete geometry must agree, even when every original ID and label agrees.</summary>
    /// <param name="field">The one contradictory signature component.</param>
    [Theory]
    [InlineData("audio-codec")]
    [InlineData("sample-format")]
    [InlineData("rate")]
    [InlineData("channels")]
    [InlineData("video-codec")]
    [InlineData("width")]
    [InlineData("height")]
    public void ContradictorySelectedMetadataRefuses(string field)
    {
        var audio = field is "audio-codec" or "sample-format" or "rate" or "channels";
        var native = audio ? Audio("same", codec: field == "sample-format" ? "PCM" : "AAC") : Video("same");
        var decoded = field switch
        {
            "audio-codec" => native with { Codec = "MP3" },
            "sample-format" => native with { Codec = "pcm_f32le" },
            "rate" => native with { Audio = new DecodedAudioFormat(44100, 2) },
            "channels" => native with { Audio = new DecodedAudioFormat(48000, 1) },
            "video-codec" => native with { Codec = "HEVC" },
            "width" => native with { Video = new DecodedVideoFormat(1280, 1080, 1920, 1080) },
            _ => native with { Video = new DecodedVideoFormat(1920, 720, 1920, 1080) }
        };
        Assert.Throws<NotSupportedException>(() => Resolve([native], [decoded],
            audio ? new DecodedMediaTrackSelection(null, "same") : new DecodedMediaTrackSelection("same", null)));
    }

    /// <summary>Equal unknown codec strings cannot create identity for either content kind.</summary>
    /// <param name="audio">Whether the occurrence is audio.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualUnknownCodecsRefuse(bool audio)
    {
        var track = audio ? Audio("same", codec: "unverified") : Video("same", "unverified");
        Assert.Throws<NotSupportedException>(() => Resolve([track], [track],
            audio ? new DecodedMediaTrackSelection(null, "same") : new DecodedMediaTrackSelection("same", null)));
    }

    /// <summary>Global occurrence IDs and kind values remain valid even for disabled content kinds.</summary>
    /// <param name="fault">The invalid global identity field.</param>
    /// <param name="decodedFault">Whether the decoded rather than native catalog contains the defect.</param>
    [Theory]
    [InlineData("duplicate", false)]
    [InlineData("duplicate", true)]
    [InlineData("empty", false)]
    [InlineData("empty", true)]
    [InlineData("kind", false)]
    [InlineData("kind", true)]
    public void InvalidCatalogOccurrencesRefuse(string fault, bool decodedFault)
    {
        DecodedMediaTrack[] valid = [Audio("selected"), Video("disabled")];
        var invalid = valid.ToArray();
        invalid[1] = fault switch
        {
            "duplicate" => invalid[1] with { Id = "selected" },
            "empty" => invalid[1] with { Id = " " },
            _ => invalid[1] with { Kind = (DecodedMediaKind)99 }
        };
        Assert.Throws<NotSupportedException>(() => Resolve(decodedFault ? valid : invalid,
            decodedFault ? invalid : valid, new DecodedMediaTrackSelection(null, "selected")));
    }

    /// <summary>A selected ID must identify an occurrence of the requested content kind.</summary>
    /// <param name="videoId">Requested video occurrence.</param>
    /// <param name="audioId">Requested audio occurrence.</param>
    [Theory]
    [InlineData(null, "missing")]
    [InlineData("missing", null)]
    [InlineData(null, "video")]
    [InlineData("audio", null)]
    public void MissingOrWrongKindSelectionRefuses(string? videoId, string? audioId)
    {
        DecodedMediaTrack[] tracks = [Audio("audio"), Video("video")];
        Assert.Throws<NotSupportedException>(() =>
            Resolve(tracks, tracks, new DecodedMediaTrackSelection(videoId, audioId)));
    }

    /// <summary>A fallback request must select at least one occurrence rather than enabling media implicitly.</summary>
    [Fact]
    public void BothKindsDisabledRefusesConstruction()
    {
        Assert.Throws<NotSupportedException>(() =>
            new NativeMediaFallbackSelection([Audio("audio")], new DecodedMediaTrackSelection(null, null)));
    }

    /// <summary>The retained request snapshots catalog entries before the caller changes its collection.</summary>
    [Fact]
    public void ConstructorRetainsOriginalCatalogSnapshot()
    {
        var native = new List<DecodedMediaTrack> { Audio("selected"), Audio("peer", "fr") };
        var request = new NativeMediaFallbackSelection(native, new DecodedMediaTrackSelection(null, "selected"));
        native.Clear();
        native.Add(Audio("replacement", "fr"));
        var result = request.Resolve([Audio("decoded-fr", "fra"), Audio("decoded-en", "eng")]);
        Assert.Equal(new DecodedMediaTrackSelection(null, "decoded-en"), result);
        Assert.Equal("replacement", Assert.Single(native).Id);
    }

    /// <summary>The complete 256-occurrence boundary is accepted with unique positive metadata.</summary>
    [Fact]
    public void MaximumCatalogSizeCanBindCompletely()
    {
        var native = Enumerable.Range(0, 256).Select(index => Audio($"native-{index}", rate: 16000 + index)).ToArray();
        var decoded = Enumerable.Range(0, 256).Reverse().Select(index => Audio($"decoded-{index}", rate: 16000 + index))
            .ToArray();
        Assert.Equal("decoded-255",
            Resolve(native, decoded, new DecodedMediaTrackSelection(null, "native-255")).AudioTrackId);
    }

    /// <summary>Oversized catalogs are refused globally, including tracks of the disabled kind.</summary>
    /// <param name="decodedOversized">Whether the oversized catalog is decoded rather than native.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CatalogAboveLimitRefuses(bool decodedOversized)
    {
        DecodedMediaTrack[] valid = [Audio("selected")];
        var oversized = new[] { Audio("selected") }.Concat(Enumerable.Range(0, 256)
            .Select(index => Video($"disabled-{index}"))).ToArray();
        Assert.Throws<NotSupportedException>(() => Resolve(decodedOversized ? valid : oversized,
            decodedOversized ? oversized : valid, new DecodedMediaTrackSelection(null, "selected")));
    }

    /// <summary>Resolves an actual fallback request without assigning meaning to either catalog's identifiers.</summary>
    /// <param name="native">Complete native catalog over the retained input.</param>
    /// <param name="decoded">Complete decoded catalog over the same input.</param>
    /// <param name="selection">The original selected native occurrences.</param>
    /// <returns>The mapped decoded selection.</returns>
    private static DecodedMediaTrackSelection Resolve(IReadOnlyList<DecodedMediaTrack> native,
        IReadOnlyList<DecodedMediaTrack> decoded, DecodedMediaTrackSelection selection)
    {
        return new NativeMediaFallbackSelection(native, selection).Resolve(decoded);
    }

    /// <summary>Creates audio metadata whose display and native identifiers intentionally cannot distinguish peers.</summary>
    /// <param name="id">Unique catalog occurrence identity.</param>
    /// <param name="language">Original language, or null for unknown.</param>
    /// <param name="codec">Original codec name.</param>
    /// <param name="rate">Positive source sample rate.</param>
    /// <returns>An immutable supported stereo occurrence.</returns>
    private static DecodedMediaTrack Audio(string id, string? language = "en", string codec = "AAC", int rate = 48000)
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Audio, codec, true, NativeIndex: 0, NativeId: "unrelated",
            Label: "same label",
            Language: language, Audio: new DecodedAudioFormat(rate, 2));
    }

    /// <summary>Creates video metadata with independently specified stored geometry.</summary>
    /// <param name="id">Unique catalog occurrence identity.</param>
    /// <param name="codec">Original codec name.</param>
    /// <param name="width">Stored canvas width.</param>
    /// <param name="height">Stored canvas height.</param>
    /// <returns>An immutable supported video occurrence with unknown language.</returns>
    private static DecodedMediaTrack Video(string id, string codec = "H264", int width = 1920, int height = 1080)
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Video, codec, true, NativeIndex: 0, NativeId: "unrelated",
            Label: "same label",
            Video: new DecodedVideoFormat(width, height, width, height));
    }
}
