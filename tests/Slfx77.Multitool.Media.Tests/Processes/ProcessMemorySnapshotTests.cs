using System.Diagnostics;
using Slfx77.Multitool.Core.Concurrency;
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
        if (OperatingSystem.IsMacOS())
        {
            Assert.Null(snapshot.PrivateMemoryBytes);
        }
        else
        {
            Assert.True(snapshot.PrivateMemoryBytes > 0);
        }

        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.AvailablePhysicalMemoryBytes >= 0);
        Assert.NotNull(snapshot.Capacity);
        Assert.Equal(snapshot.AvailablePhysicalMemoryBytes, snapshot.Capacity.AvailablePhysicalBytes);
        if (OperatingSystem.IsWindows())
        {
            Assert.True(snapshot.Capacity.UsesCommitHeadroom);
            Assert.True(snapshot.Capacity.CommittedBytes >= 0);
            Assert.True(snapshot.Capacity.CommitLimitBytes > 0);
            Assert.True(snapshot.Capacity.CommittedBytes <= snapshot.Capacity.CommitLimitBytes);
            Assert.Equal(snapshot.Capacity.CommitLimitBytes - snapshot.Capacity.CommittedBytes,
                snapshot.Capacity.AvailableCommitBytes);
            Assert.Equal("windows-current-commit", snapshot.Capacity.PolicyId);
        }
        else
        {
            Assert.False(snapshot.Capacity.UsesCommitHeadroom);
            Assert.Null(snapshot.Capacity.CommittedBytes);
            Assert.Null(snapshot.Capacity.CommitLimitBytes);
            Assert.Null(snapshot.Capacity.AvailableCommitBytes);
            Assert.Equal("physical", snapshot.Capacity.PolicyId);
        }
    }

    /// <summary>Exhausted availability is a known observation; unknown process counters are rejected.</summary>
    [Fact]
    public void ZeroAvailableBytesRemainKnownExhaustion()
    {
        var legacy = new ProcessMemorySnapshot(0, 1, 1);
        Assert.Equal(0, legacy.AvailablePhysicalMemoryBytes);
        Assert.False(legacy.Capacity.UsesCommitHeadroom);
        Assert.Null(legacy.Capacity.AvailableCommitBytes);
        Assert.Equal(legacy, new ProcessMemorySnapshot(new SystemMemoryCapacity(0), 1, 1));
        Assert.NotEqual(legacy, new ProcessMemorySnapshot(new SystemMemoryCapacity(0, 1, 1), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(-1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessMemorySnapshot(1, 1, 0));
        Assert.Null(new ProcessMemorySnapshot(1, null, 1).PrivateMemoryBytes);
    }

    /// <summary>The new constructor retains its complete observation and refuses an unknown capacity owner.</summary>
    [Fact]
    public void SnapshotRetainsCapacityAndRejectsMissingObservation()
    {
        var capacity = new SystemMemoryCapacity(1024L * 1024 * 1024, 7L * 1024 * 1024 * 1024, 8L * 1024 * 1024 * 1024);
        var snapshot = new ProcessMemorySnapshot(capacity, 123, 456);

        Assert.Same(capacity, snapshot.Capacity);
        Assert.Equal(capacity.AvailablePhysicalBytes, snapshot.AvailablePhysicalMemoryBytes);
        Assert.Equal(123L, snapshot.PrivateMemoryBytes);
        Assert.Equal(456L, snapshot.WorkingSetBytes);
        Assert.Throws<ArgumentNullException>(() => new ProcessMemorySnapshot(null!, 1, 1));
    }

    /// <summary>Native page units convert independently, including valid commitment exceeding installed physical capacity.</summary>
    [Fact]
    public void WindowsPageCountersRetainCurrentCapacityInBytes()
    {
        const ulong pageSize = 16384;
        var capacity = SystemAvailableMemory.FromWindowsCounters(pageSize, 1024, 512, 1536, 2048);

        Assert.True(capacity.UsesCommitHeadroom);
        Assert.Equal(512L * (long)pageSize, capacity.AvailablePhysicalBytes);
        Assert.Equal(1536L * (long)pageSize, capacity.CommittedBytes);
        Assert.Equal(2048L * (long)pageSize, capacity.CommitLimitBytes);
        Assert.Equal(512L * (long)pageSize, capacity.AvailableCommitBytes);
    }

    /// <summary>Exact native exhaustion remains a known Windows observation rather than triggering physical-only fallback.</summary>
    [Fact]
    public void WindowsZeroHeadroomIsAValidExhaustedObservation()
    {
        var capacity = SystemAvailableMemory.FromWindowsCounters(4096, 1024, 0, 2048, 2048);

        Assert.True(capacity.UsesCommitHeadroom);
        Assert.Equal(0L, capacity.AvailablePhysicalBytes);
        Assert.Equal(0L, capacity.AvailableCommitBytes);
        Assert.Equal(capacity.CommittedBytes, capacity.CommitLimitBytes);
        Assert.False(capacity.MeetsRequirement(1));
    }

    /// <summary>
    ///     Native counter conversion rejects missing, inconsistent and overflowing observations before byte
    ///     multiplication.
    /// </summary>
    /// <param name="pageSize">The native byte size of a page.</param>
    /// <param name="totalPhysical">Installed physical pages.</param>
    /// <param name="availablePhysical">Reusable physical pages.</param>
    /// <param name="committed">Current committed pages.</param>
    /// <param name="commitLimit">The current commit limit in pages.</param>
    [Theory]
    [InlineData(0UL, 1UL, 0UL, 0UL, 1UL)]
    [InlineData(4096UL, 0UL, 0UL, 0UL, 1UL)]
    [InlineData(4096UL, 1UL, 0UL, 0UL, 0UL)]
    [InlineData(4096UL, 1UL, 2UL, 0UL, 1UL)]
    [InlineData(4096UL, 1UL, 0UL, 2UL, 1UL)]
    [InlineData((ulong)long.MaxValue + 1, 1UL, 0UL, 0UL, 1UL)]
    [InlineData(4096UL, (ulong)long.MaxValue / 4096 + 1, 0UL, 0UL, 1UL)]
    [InlineData(4096UL, 1UL, 0UL, 0UL, (ulong)long.MaxValue / 4096 + 1)]
    public void InvalidWindowsPageCountersFailClosed(ulong pageSize, ulong totalPhysical, ulong availablePhysical,
        ulong committed, ulong commitLimit)
    {
        Assert.Throws<IOException>(() => SystemAvailableMemory.FromWindowsCounters(pageSize, totalPhysical,
            availablePhysical, committed, commitLimit));
    }

    /// <summary>The largest page-aligned signed byte count remains valid without wrapping either physical or commit capacity.</summary>
    [Fact]
    public void LargestRepresentableWindowsPageCountsConvertExactly()
    {
        const ulong pages = (ulong)long.MaxValue / 4096;
        var capacity = SystemAvailableMemory.FromWindowsCounters(4096, pages, pages, 0, pages);
        const long bytes = (long)(pages * 4096);

        Assert.Equal(bytes, capacity.AvailablePhysicalBytes);
        Assert.Equal(bytes, capacity.CommitLimitBytes);
        Assert.Equal(bytes, capacity.AvailableCommitBytes);
        Assert.True(capacity.MeetsRequirement(bytes));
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
