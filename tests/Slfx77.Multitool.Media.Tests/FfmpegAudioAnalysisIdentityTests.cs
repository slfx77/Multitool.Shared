using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks conservative persistent admission and decoder invalidation independently of installed FFmpeg tools.</summary>
public sealed class FfmpegAudioAnalysisIdentityTests
{
    private const string StaticVersion = """
                                         ffmpeg version 8.0-static
                                         built with gcc 15.1.0
                                         configuration: --enable-static --disable-shared --enable-gpl
                                         libavutil      60.  8.100 / 60.  8.100
                                         libavcodec     62. 11.100 / 62. 11.100
                                         libavformat    62.  3.100 / 62.  3.100
                                         libavfilter    11.  4.100 / 11.  4.100
                                         libswresample   6.  1.100 /  6.  1.100
                                         """;

    /// <summary>
    ///     Only reviewed self-contained demuxers persist; formats with potential external dependencies stay playable
    ///     without a key.
    /// </summary>
    /// <param name="format">Actual optional ffprobe format evidence.</param>
    /// <param name="expected">Whether that evidence admits persistence.</param>
    [Theory]
    [InlineData("wav", true)]
    [InlineData("flac", true)]
    [InlineData("ogg", true)]
    [InlineData("mp3", true)]
    [InlineData("aac", true)]
    [InlineData("nut", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("WAV", false)]
    [InlineData("hls", false)]
    [InlineData("dash", false)]
    [InlineData("concat", false)]
    [InlineData("mov,mp4,m4a,3gp,3g2,mj2", false)]
    [InlineData("matroska,webm", false)]
    [InlineData("wav,hls", false)]
    public void FormatAdmissionRequiresSelfContainedEvidence(string? format, bool expected)
    {
        Assert.Equal(expected, FfmpegAudioAnalysisIdentity.IsSelfContained(format));
    }

    /// <summary>
    ///     Script and batch wrappers are rejected before launching them, while native executable families remain
    ///     candidates.
    /// </summary>
    [Fact]
    public void ScriptWrappersAndTruncatedImagesDoNotIdentifyTheDecoder()
    {
        var image = new byte[64];
        "MZ"u8.CopyTo(image);
        Assert.True(FfmpegAudioAnalysisIdentity.IsNativeImage(image));
        Assert.False(FfmpegAudioAnalysisIdentity.IsNativeImage(image.AsSpan(0, 63)));
        "\u007fELF"u8.CopyTo(image);
        Assert.True(FfmpegAudioAnalysisIdentity.IsNativeImage(image));
        "#!/bin/sh\nexec ffmpeg.real \"$@\""u8.CopyTo(image);
        Assert.False(FfmpegAudioAnalysisIdentity.IsNativeImage(image));
        "@echo off\r\nffmpeg.real.exe %*"u8.CopyTo(image);
        Assert.False(FfmpegAudioAnalysisIdentity.IsNativeImage(image));
    }

    /// <summary>Actual Chocolatey shim resources and adjacent target descriptors cannot be mistaken for decoder binaries.</summary>
    [Fact]
    public void NativePackageManagerShimsDoNotIdentifyTheirTargetBinary()
    {
        Assert.True(FfmpegAudioAnalysisIdentity.IsShimMetadata("ShimGen generated shim - Chocolatey Shim"));
        Assert.True(FfmpegAudioAnalysisIdentity.IsShimMetadata("shimgen.exe"));
        Assert.True(FfmpegAudioAnalysisIdentity.IsShimMetadata("Scoop Shim"));
        Assert.False(FfmpegAudioAnalysisIdentity.IsShimMetadata("ffmpeg.exe"));
        Assert.False(FfmpegAudioAnalysisIdentity.IsShimMetadata(null));
        var shim = Path.Combine(Path.GetTempPath(), "ffmpeg-shim-" + Guid.NewGuid().ToString("N") + ".exe");
        var descriptor = Path.ChangeExtension(shim, ".shim");
        try
        {
            File.WriteAllText(descriptor, "path = another-native-decoder.exe");
            Assert.True(FfmpegAudioAnalysisIdentity.IsKnownShim(shim));
        }
        finally
        {
            File.Delete(descriptor);
        }
    }

    /// <summary>
    ///     Executable bytes, actual library/build evidence and runtime architectures independently invalidate the decoder
    ///     key.
    /// </summary>
    [Fact]
    public void DecoderAndRuntimeChangesInvalidateIdentity()
    {
        var fingerprint = new byte[32];
        var original = Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion));
        Assert.Equal(original.Digest, Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion)).Digest);
        fingerprint[31] = 1;
        Assert.NotEqual(original.Digest, Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion)).Digest);
        fingerprint[31] = 0;
        Assert.NotEqual(original.Digest, Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint,
                StaticVersion.Replace("62. 11.100 / 62. 11.100", "62. 11.100 / 62. 12.100", StringComparison.Ordinal)))
            .Digest);
        Assert.NotEqual(original.Digest, Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint,
            StaticVersion.Replace("--enable-gpl", "--disable-gpl", StringComparison.Ordinal))).Digest);
        Assert.NotEqual(original.Digest,
            Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion, "Arm64")).Digest);
        Assert.NotEqual(original.Digest,
            Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion, host: "Arm64")).Digest);
        Assert.NotEqual(original.Digest,
            Assert.IsType<AudioWaveformCacheKey>(Key(fingerprint, StaticVersion, system: "Test OS 2")).Digest);
    }

    /// <summary>
    ///     Incomplete dependency evidence, malformed output and excessive data disable optional caching instead of
    ///     guessing a decoder identity.
    /// </summary>
    [Fact]
    public void IncompleteOrSharedLibraryBuildEvidenceDisablesPersistence()
    {
        var fingerprint = new byte[32];
        Assert.Null(Key(fingerprint,
            StaticVersion.Replace("--disable-shared", "--enable-shared", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint,
            StaticVersion.Replace("--enable-static", "--disable-static", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint, StaticVersion.Replace("--enable-static", "", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint, StaticVersion.Replace("libavcodec", "unavailable", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint, StaticVersion + "\nconfiguration: --enable-static"));
        Assert.Null(Key(fingerprint, StaticVersion + "\nlibavcodec 62. 11.100 / 62. 11.100"));
        Assert.Null(Key(fingerprint,
            StaticVersion.Replace("62. 11.100 / 62. 11.100", "62. 11.100 / ?", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint,
            StaticVersion.Replace("62. 11.100 / 62. 11.100", "62 / 62 / 62", StringComparison.Ordinal)));
        Assert.Null(Key(fingerprint, new string('a', 65537)));
        Assert.Null(FfmpegAudioAnalysisIdentity.CreateKey(fingerprint, [0xff, 0xfe], "X64", "X64", "Test OS 1"));
    }

    /// <summary>
    ///     Unknown paths and caller cancellation never turn optional caching into a media-admission failure or start a
    ///     version process.
    /// </summary>
    [Fact]
    public async Task MissingEvidenceIsOptionalAndCallerCancellationIsPreserved()
    {
        var missing = Path.Combine(Path.GetTempPath(), "missing-ffmpeg-" + Guid.NewGuid().ToString("N"));
        Assert.Null(FfmpegAudioAnalysisIdentity.CaptureExecutableStamp(missing));
        Assert.Null(await FfmpegAudioAnalysisIdentity.ReadAsync(missing, "wav", (64, 1),
            TestContext.Current.CancellationToken));
        Assert.Null(await FfmpegAudioAnalysisIdentity.ReadAsync(missing, "hls", (64, 1),
            TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FfmpegAudioAnalysisIdentity.ReadAsync(missing, "wav", null, canceled.Token).AsTask());
        Assert.Equal(canceled.Token, error.CancellationToken);
    }

    /// <summary>
    ///     The version process uses only the configured executable and literal version switch, with no media input or
    ///     shell command.
    /// </summary>
    [Fact]
    public void VersionProbeDoesNotIncludeSourcePaths()
    {
        var executable = Path.GetFullPath("tools/$ffmpeg;[1]&'` (test).exe");
        var start = FfmpegAudioAnalysisIdentity.CreateStartInfo(executable);
        Assert.Equal(executable, start.FileName);
        Assert.Equal("-version", Assert.Single(start.ArgumentList));
        Assert.Empty(start.Arguments);
        Assert.False(start.UseShellExecute);
        Assert.True(start.CreateNoWindow);
        Assert.True(start.RedirectStandardOutput);
        Assert.True(start.RedirectStandardError);
        Assert.Throws<ArgumentException>(() => FfmpegAudioAnalysisIdentity.CreateStartInfo("ffmpeg"));
    }

    /// <summary>Creates decoder identity from independently supplied static-build evidence and runtime dimensions.</summary>
    /// <param name="fingerprint">Executable hash.</param>
    /// <param name="version">Runtime banner.</param>
    /// <param name="process">Managed process architecture.</param>
    /// <param name="host">Host architecture.</param>
    /// <param name="system">Host runtime version.</param>
    /// <returns>The optional admitted identity.</returns>
    private static AudioWaveformCacheKey? Key(byte[] fingerprint, string version, string process = "X64",
        string host = "X64", string system = "Test OS 1")
    {
        return FfmpegAudioAnalysisIdentity.CreateKey(fingerprint, Encoding.UTF8.GetBytes(version), process, host,
            system);
    }
}
