using Slfx77.Multitool.Media.Processing.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the actual platform observation adapter without launching a subprocess or creating memory pressure.</summary>
public sealed class ModelProcessMemoryObserverTests
{
    /// <summary>Host observations use the maintained process counters and retain unsupported private bytes explicitly.</summary>
    [Fact]
    public void CaptureReportsRealHostCounters()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS(),
            "The maintained physical-memory adapter supports Windows, Linux and macOS.");
        var sample = ModelProcessMemoryObserver.Capture();
        Assert.True(sample.AvailablePhysicalBytes >= 0);
        Assert.Equal(sample.AvailablePhysicalBytes, sample.Capacity.AvailablePhysicalBytes);
        Assert.Equal(OperatingSystem.IsWindows(), sample.Capacity.UsesCommitHeadroom);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal("windows-current-commit", sample.Capacity.PolicyId);
            Assert.NotNull(sample.Capacity.CommittedBytes);
            Assert.True(sample.Capacity.CommitLimitBytes > 0);
            Assert.True(sample.Capacity.AvailableCommitBytes >= 0);
            Assert.Equal(sample.Capacity.CommitLimitBytes - sample.Capacity.CommittedBytes,
                sample.Capacity.AvailableCommitBytes);
        }
        else
        {
            Assert.Equal("physical", sample.Capacity.PolicyId);
            Assert.Null(sample.Capacity.CommittedBytes);
            Assert.Null(sample.Capacity.CommitLimitBytes);
            Assert.Null(sample.Capacity.AvailableCommitBytes);
        }

        Assert.True(sample.ProcessWorkingSetBytes > 0);
        if (OperatingSystem.IsMacOS())
        {
            Assert.Null(sample.ProcessPrivateBytes);
        }
        else
        {
            Assert.True(sample.ProcessPrivateBytes > 0);
        }

        Assert.NotNull(ModelProcessMemoryObserver.CreateGate());
    }
}
