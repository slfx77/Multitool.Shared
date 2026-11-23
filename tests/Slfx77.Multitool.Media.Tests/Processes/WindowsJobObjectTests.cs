using System.Diagnostics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks job ABI, native limits and exact descendant ownership using small sleeping process fixtures.</summary>
public sealed class WindowsJobObjectTests
{
    /// <summary>Native structures retain their pointer-width-dependent Windows ABI.</summary>
    [Fact]
    public void JobNativeLayoutMatchesWindowsAbi()
    {
        Assert.Equal(IntPtr.Size == 8 ? 64 : 48, Marshal.SizeOf<JobBasicLimitInformation>());
        Assert.Equal(48, Marshal.SizeOf<JobIoCounters>());
        Assert.Equal(IntPtr.Size == 8 ? 144 : 112, Marshal.SizeOf<JobExtendedLimitInformation>());
        Assert.Equal(IntPtr.Size == 8 ? 112 : 96,
            Marshal.OffsetOf<JobExtendedLimitInformation>(nameof(JobExtendedLimitInformation.ProcessMemoryLimit))
                .ToInt32());
    }

    /// <summary>A configured cap limits aggregate and per-process commitment and retains both lifecycle flags.</summary>
    [Fact]
    public void MemoryCapSetsBothLimitsAndLifecycleFlags()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object policy.");
            return;
        }

        var limits = WindowsJobObject.CreateLimits(123456);
        Assert.Equal(0x2700U, limits.BasicLimitInformation.LimitFlags);
        Assert.Equal((nuint)123456, limits.ProcessMemoryLimit);
        Assert.Equal((nuint)123456, limits.JobMemoryLimit);
        var uncapped = WindowsJobObject.CreateLimits(null);
        Assert.Equal(0x2400U, uncapped.BasicLimitInformation.LimitFlags);
        Assert.Equal((nuint)0, uncapped.ProcessMemoryLimit);
        Assert.Equal((nuint)0, uncapped.JobMemoryLimit);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                WindowsJobObject.CreateLimits(0);
            }
        });
    }

    /// <summary>Closing the job kills its descendants even after the initial parent exited successfully.</summary>
    [Fact]
    public async Task JobCloseEndsDescendantAfterParentExit()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var process = new Process { StartInfo = fixture.Tree(exitParent: true) };
        Assert.True(process.Start());
        using var job = WindowsJobObject.Assign(process, 512L * 1024 * 1024);
        await fixture.WaitReadyAsync();
        fixture.AssertAlive();
        Assert.True(job.GetPeakMemoryBytes() > 0);
        fixture.Release();
        await process.WaitForExitAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        fixture.AssertOnlyChildAlive();
        job.Dispose();
        fixture.AssertExited();
        Assert.Null(job.GetPeakMemoryBytes());
        job.Terminate();
        job.Dispose();
    }

    /// <summary>Explicit termination ends the live job and tolerates repeated cleanup calls.</summary>
    [Fact]
    public async Task ExplicitTerminationEndsLiveTreeAndIsIdempotent()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var process = new Process { StartInfo = fixture.Tree() };
        Assert.True(process.Start());
        using var job = WindowsJobObject.Assign(process, null);
        await fixture.WaitReadyAsync();
        fixture.AssertAlive();
        job.Terminate();
        job.Terminate();
        fixture.AssertExited();
    }
}
