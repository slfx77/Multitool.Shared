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
        Assert.True(sample.ProcessWorkingSetBytes > 0);
        if (OperatingSystem.IsMacOS()) Assert.Null(sample.ProcessPrivateBytes);
        else Assert.True(sample.ProcessPrivateBytes > 0);
        Assert.NotNull(ModelProcessMemoryObserver.CreateGate());
    }
}
