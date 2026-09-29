using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks validated memory observations and parsing without launching a helper or allocating large buffers.</summary>
public sealed class ProcessMemorySnapshotTests
{
    /// <summary>Native memory sampling works for an already-running, exactly owned Process handle.</summary>
    [Fact]
    public void CurrentProcessHasKnownPositiveCounters()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            Assert.Skip("Memory observations support Windows, Linux and macOS.");
            return;
        }

        using var process = Process.GetCurrentProcess();
        var snapshot = ProcessMemorySnapshot.Capture(process);
        if (OperatingSystem.IsMacOS()) Assert.Null(snapshot.PrivateMemoryBytes);
        else Assert.True(snapshot.PrivateMemoryBytes > 0);
        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.AvailablePhysicalMemoryBytes >= 0);
    }

    /// <summary>Exhausted availability is a known observation; unknown process counters are rejected.</summary>
    [Fact]
    public void ZeroAvailableBytesRemainKnownExhaustion()
    {
        Assert.Equal(0, new ProcessMemorySnapshot(0, 1, 1).AvailablePhysicalMemoryBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(-1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(1, 1, 0));
        Assert.Null(new ProcessMemorySnapshot(1, null, 1).PrivateMemoryBytes);
    }

    /// <summary>The Linux kernel counter is parsed in kibibytes and selected independently from MemFree.</summary>
    [Fact]
    public void LinuxAvailableUsesKernelEstimateAndConvertsUnits()
    {
        using var reader = new StringReader("MemTotal: 100000 kB\nMemFree: 3 kB\nMemAvailable:       12345 kB\n");
        Assert.Equal(12345L * 1024, SystemAvailableMemory.ReadLinuxMemAvailable(reader));
    }

    /// <summary>A reported zero is not confused with an absent Linux observation.</summary>
    [Fact]
    public void LinuxZeroAvailabilityIsValid()
    {
        using var reader = new StringReader("MemAvailable: 0 kB\n");
        Assert.Equal(0, SystemAvailableMemory.ReadLinuxMemAvailable(reader));
    }

    /// <summary>Missing, negative, malformed or overflowing kernel counters fail closed.</summary>
    /// <param name="contents">Synthetic kernel text.</param>
    [Theory]
    [InlineData("MemFree: 4 kB\n")]
    [InlineData("MemAvailable: -4 kB\n")]
    [InlineData("MemAvailable: four kB\n")]
    [InlineData("MemAvailable: 100 MB\n")]
    [InlineData("MemAvailable: 9223372036854775807 kB\n")]
    [InlineData("MemAvailable: 9007199254740992 kB\n")]
    public void InvalidLinuxCountersAreErrors(string contents)
    {
        using var reader = new StringReader(contents);
        Assert.Throws<IOException>(() => SystemAvailableMemory.ReadLinuxMemAvailable(reader));
    }
}
