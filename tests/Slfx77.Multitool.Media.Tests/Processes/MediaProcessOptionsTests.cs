using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks declared capture bounds and incompatible process settings before a child can launch.</summary>
public sealed class MediaProcessOptionsTests
{
    /// <summary>Defaults retain stderr-only behavior while explicit capture limits remain independent immutable values.</summary>
    [Fact]
    public void DefaultsAndLargestCaptureAreExplicit()
    {
        var defaults = new MediaProcessOptions();
        var largest = new MediaProcessOptions(64 * 1024 * 1024, TimeSpan.FromSeconds(2), "Poster");
        Assert.Null(defaults.MaximumStandardOutputBytes);
        Assert.Null(defaults.CompletionGrace);
        Assert.Equal("Media", defaults.DiagnosticName);
        Assert.Equal(64 * 1024 * 1024, largest.MaximumStandardOutputBytes);
        Assert.Equal(TimeSpan.FromSeconds(2), largest.CompletionGrace);
        Assert.Equal("Poster", largest.DiagnosticName);
    }

    /// <summary>Capture limits reject zero, negative values and values above the portable allocation ceiling.</summary>
    /// <param name="maximum">An invalid output byte ceiling.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(64 * 1024 * 1024 + 1)]
    public void InvalidCaptureBoundsAreRejected(int maximum)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MediaProcessOptions(maximum));
    }

    /// <summary>The grace must be positive and representable by the existing bounded wait contract.</summary>
    /// <param name="milliseconds">An invalid timeout duration.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(4294967295d)]
    public void InvalidCompletionGraceIsRejected(double milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessOptions(completionGrace: TimeSpan.FromMilliseconds(milliseconds)));
    }

    /// <summary>A diagnostic name cannot be empty or whitespace-only.</summary>
    /// <param name="name">An invalid diagnostic label.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" \t")]
    public void EmptyDiagnosticNameIsRejected(string name)
    {
        Assert.Throws<ArgumentException>(() => new MediaProcessOptions(diagnosticName: name));
    }

    /// <summary>A null label is rejected separately from a valid captured string.</summary>
    [Fact]
    public void NullDiagnosticNameIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new MediaProcessOptions(diagnosticName: null!));
    }

    /// <summary>Diagnostic labels admit the exact bounded length and reject a single extra character.</summary>
    [Fact]
    public void DiagnosticNameLengthHasAnInclusiveBoundary()
    {
        var label = new string('m', 128);
        Assert.Equal(label, new MediaProcessOptions(diagnosticName: label).DiagnosticName);
        Assert.Throws<ArgumentException>(() => new MediaProcessOptions(diagnosticName: label + "m"));
    }

    /// <summary>Capture and redirected-stdout settings must agree before an otherwise valid child can publish readiness.</summary>
    /// <param name="capture">Whether the request enables binary capture while the start configuration disables it.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CaptureRequiresMatchingRedirectionBeforeLaunch(bool capture)
    {
        using var fixture = new MediaProcessFixture();
        var info = fixture.Command("exit 0;", "exit 0");
        info.RedirectStandardOutput = !capture;
        await Assert.ThrowsAsync<ArgumentException>(() => MediaProcessRunner.RunAsync(info,
            new MediaProcessOptions(capture ? 64 : null), TestContext.Current.CancellationToken));
        Assert.False(fixture.IsReady);
    }

    /// <summary>An input pipe is rejected because the runner has no input producer and cannot own its completion.</summary>
    [Fact]
    public async Task StdinRedirectionIsRejectedBeforeLaunch()
    {
        using var fixture = new MediaProcessFixture();
        var info = fixture.Command("exit 0;", "exit 0");
        info.RedirectStandardInput = true;
        await Assert.ThrowsAsync<ArgumentException>(() => MediaProcessRunner.RunAsync(info,
            new MediaProcessOptions(64), TestContext.Current.CancellationToken));
        Assert.False(fixture.IsReady);
    }
}
