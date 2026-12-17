using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the exact portable catalog binding used by the native Windows waveform factory.</summary>
public sealed class NativePcmTrackBindingTests
{
    private static readonly Guid Aac = new("00001610-0000-0010-8000-00aa00389b71");

    /// <summary>The measured WinRT and MF IDs use different namespaces and source collection orders.</summary>
    [Fact]
    public void ReversedIdsBindBothLanguagesThroughCompleteUniqueMetadata()
    {
        var english = Native("catalog-english", "1", "en");
        var french = Native("catalog-french", "0", "fr");
        var sourceFrench = Source("1", 0, "fra");
        var sourceEnglish = Source("2", 1, "eng");
        Assert.Same(sourceEnglish,
            NativePcmTrackBinding.Resolve([english, french], [sourceFrench, sourceEnglish], english.Id));
        Assert.Same(sourceFrench,
            NativePcmTrackBinding.Resolve([english, french], [sourceEnglish, sourceFrench], french.Id));
    }

    /// <summary>A unique selected track cannot hide indistinguishable peer occurrences in either catalog.</summary>
    [Fact]
    public void IndistinguishablePeersRejectTheEntireBinding()
    {
        var selected = Native("selected", "9", "en");
        DecodedMediaTrack[] native = [selected, Native("peer-a", "10", "fr"), Native("peer-b", "11", "fra")];
        NativeFilePcmTrack[] sources = [Source("1", 0, "eng"), Source("2", 1, "fr"), Source("3", 2, "fra")];
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve(native, sources, selected.Id));
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve(
            [selected, Native("duplicate-metadata", "20", "eng")], [sources[0], sources[1]], selected.Id));
    }

    /// <summary>Counts, identities, original formats and named languages must all belong to complete compatible catalogs.</summary>
    [Fact]
    public void MismatchedOrIncompleteCatalogsRejectBinding()
    {
        var selected = Native("selected", "1", "en");
        var source = Source("2", 0, "eng");
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve([selected], [], selected.Id));
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve([selected], [source], "absent"));
        Assert.Throws<NotSupportedException>(() =>
            NativePcmTrackBinding.Resolve([selected], [source with { Language = "fr" }], selected.Id));
        Assert.Throws<NotSupportedException>(() =>
            NativePcmTrackBinding.Resolve([selected], [source with { SampleRate = 44100 }], selected.Id));
        Assert.Throws<NotSupportedException>(() =>
            NativePcmTrackBinding.Resolve([selected with { Audio = null }], [source], selected.Id));
        Assert.Throws<NotSupportedException>(() =>
            NativePcmTrackBinding.Resolve([selected with { Codec = "unrecognized" }], [source], selected.Id));
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve(
            [selected, Native("peer", "3", "fr")], [source, source with { Language = "fr" }], selected.Id));
    }

    /// <summary>Explicit unknown language may correspond uniquely, while subtype GUIDs remain exact and labels irrelevant.</summary>
    [Fact]
    public void UnknownLanguageAndExplicitGuidRemainConservative()
    {
        var selected = Native("selected", "unrelated-id", null) with
        {
            Codec = Aac.ToString("D"), Label = "misleading French label"
        };
        var source = Source("7", 11, "und");
        Assert.Same(source, NativePcmTrackBinding.Resolve([selected], [source], selected.Id));
        Assert.Throws<NotSupportedException>(() =>
            NativePcmTrackBinding.Resolve([selected with { Language = "en" }], [source], selected.Id));
        Assert.Throws<NotSupportedException>(() => NativePcmTrackBinding.Resolve([selected],
            [source with { CodecSubtype = new Guid("00001600-0000-0010-8000-00aa00389b71") }], selected.Id));
    }

    /// <summary>Creates a complete WinRT catalog occurrence with a deliberately unrelated original identifier.</summary>
    private static DecodedMediaTrack Native(string id, string nativeId, string? language)
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Audio, "AAC", true, NativeId: nativeId, Language: language,
            Audio: new DecodedAudioFormat(16000, 1));
    }

    /// <summary>Creates immutable MF source metadata without deriving its identifier from either collection index.</summary>
    private static NativeFilePcmTrack Source(string id, int index, string? language)
    {
        return new NativeFilePcmTrack(id, index, language, Aac, 16000, 1);
    }
}
