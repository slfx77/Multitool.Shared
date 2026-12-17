using System.Globalization;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Video;

/// <summary>Checks compatibility-sensitive seek, stream mapping and literal path behavior without launching a process.</summary>
public sealed class FfmpegVideoPosterCommandTests
{
    /// <summary>Distinguishes unknown/zero first-frame behavior from timed seeking, including positive sub-ten-tick durations.</summary>
    /// <param name="durationTicks">Known duration ticks, or null for unavailable metadata.</param>
    /// <param name="expectedSeek">Exact expected seek argument, or null when no seek is permitted.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(0L, null)]
    [InlineData(1L, "0")]
    [InlineData(19L, "0")]
    [InlineData(99_999_999L, "0.999999")]
    [InlineData(200_000_000L, "1")]
    public void SeekUsesTheAcceptedRecipeWithoutInventingAnUnknownPosition(long? durationTicks, string? expectedSeek)
    {
        var duration = durationTicks is { } ticks ? TimeSpan.FromTicks(ticks) : (TimeSpan?)null;
        var metadata = new FfmpegVideoProbeResult(3, 640, 360, duration);
        var start = FfmpegVideoPoster.CreateStartInfo(Path.GetFullPath("decoder.exe"),
            Path.GetFullPath("input.bin"), metadata, 160, 90);
        var arguments = start.ArgumentList.ToArray();
        var seek = Array.IndexOf(arguments, "-ss");
        if (expectedSeek is null)
        {
            Assert.Equal(-1, seek);
            Assert.DoesNotContain("-accurate_seek", arguments);
        }
        else
        {
            Assert.True(seek > Array.IndexOf(arguments, "-i") + 1);
            Assert.Equal(expectedSeek, arguments[seek + 1]);
            Assert.DoesNotContain("-accurate_seek", arguments);
        }

        Assert.Equal("0:3", arguments[Array.IndexOf(arguments, "-map") + 1]);
    }

    /// <summary>
    ///     Preserves literal paths and invariant whole-microsecond formatting with square-pixel scaling and automatic
    ///     rotation.
    /// </summary>
    [Fact]
    public void PathsRemainLiteralAndDisplayOptionsSurviveNonEnglishCulture()
    {
        var prior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var executable = Path.GetFullPath("tool directory/decoder.exe");
            var input = Path.GetFullPath("source directory/$clip;[100%]&'`(take).bin");
            var metadata = new FfmpegVideoProbeResult(12, 640, 360, TimeSpan.FromTicks(12_345_670));
            var start = FfmpegVideoPoster.CreateStartInfo(executable, input, metadata, 160, 90);
            var arguments = start.ArgumentList.ToArray();
            Assert.Equal(executable, start.FileName);
            Assert.Equal(input, arguments[Array.IndexOf(arguments, "-i") + 1]);
            Assert.Equal("0:12", arguments[Array.IndexOf(arguments, "-map") + 1]);
            Assert.Equal("0.123456", arguments[Array.IndexOf(arguments, "-ss") + 1]);
            Assert.Equal("", start.Arguments);
            Assert.False(start.UseShellExecute);
            Assert.True(start.RedirectStandardOutput);
            Assert.True(start.RedirectStandardError);
            Assert.True(start.CreateNoWindow);
            Assert.DoesNotContain("-noautorotate", arguments);
            var filter = arguments[Array.IndexOf(arguments, "-vf") + 1];
            Assert.Contains("min(iw,160)", filter, StringComparison.Ordinal);
            Assert.Contains("min(ih,90)", filter, StringComparison.Ordinal);
            Assert.Contains("force_original_aspect_ratio=decrease", filter, StringComparison.Ordinal);
            Assert.Contains("reset_sar=1", filter, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = prior;
        }
    }
}
