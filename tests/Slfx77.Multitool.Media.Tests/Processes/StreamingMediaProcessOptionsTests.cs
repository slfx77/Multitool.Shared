using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks explicit streaming timeout policy without starting child processes.</summary>
public sealed class StreamingMediaProcessOptionsTests
{
    /// <summary>Default streaming has no active-read deadline and retains the existing thirty-second EOF grace.</summary>
    [Fact]
    public void DefaultPolicyDoesNotTimeOutIdlePlayback()
    {
        var options = new StreamingMediaProcessOptions();
        Assert.Null(options.ReadTimeout);
        Assert.Equal(TimeSpan.FromSeconds(30), options.CompletionGrace);
        Assert.Equal("Media", options.DiagnosticName);
    }

    /// <summary>Both deadlines reject invalid timer values rather than silently disabling cancellation.</summary>
    /// <param name="milliseconds">The invalid timer value.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(0d)]
    [InlineData(4294967295d)]
    public void InvalidDeadlinesAreRejected(double milliseconds)
    {
        var timeout = TimeSpan.FromMilliseconds(milliseconds);
        Assert.Throws<ArgumentOutOfRangeException>(() => new StreamingMediaProcessOptions(readTimeout: timeout));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StreamingMediaProcessOptions(completionGrace: timeout));
    }

    /// <summary>Streaming diagnostics retain the existing shared label admission.</summary>
    [Fact]
    public void LabelAdmissionMatchesBoundedRunner()
    {
        Assert.Throws<ArgumentException>(() => new StreamingMediaProcessOptions(diagnosticName: " "));
        Assert.Throws<ArgumentException>(() => new StreamingMediaProcessOptions(diagnosticName: new string('x', 129)));
    }
}
