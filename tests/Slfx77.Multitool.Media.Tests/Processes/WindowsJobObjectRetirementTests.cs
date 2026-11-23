using System.Diagnostics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks confirmed job retirement, retry ownership and the native active-process accounting layout.</summary>
public sealed class WindowsJobObjectRetirementTests
{
    /// <summary>Basic accounting uses the Windows ABI on every test platform and pointer width.</summary>
    [Fact]
    public void BasicAccountingLayoutMatchesWindowsAbi()
    {
        Assert.Equal(48, Marshal.SizeOf<JobBasicAccountingInformation>());
        Assert.Equal(32, Marshal.OffsetOf<JobBasicAccountingInformation>(
            nameof(JobBasicAccountingInformation.TotalPageFaultCount)).ToInt32());
        Assert.Equal(36, Marshal.OffsetOf<JobBasicAccountingInformation>(
            nameof(JobBasicAccountingInformation.TotalProcesses)).ToInt32());
        Assert.Equal(40, Marshal.OffsetOf<JobBasicAccountingInformation>(
            nameof(JobBasicAccountingInformation.ActiveProcesses)).ToInt32());
        Assert.Equal(44, Marshal.OffsetOf<JobBasicAccountingInformation>(
            nameof(JobBasicAccountingInformation.TotalTerminatedProcesses)).ToInt32());
    }

    /// <summary>An already-exited successful root needs no job and preserves its original exit status.</summary>
    [Fact]
    public async Task AlreadyExitedRootDoesNotRequireJobAssignment()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object assignment.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var process = new Process { StartInfo = fixture.Command("exit 0;", "exit 0") };
        Assert.True(process.Start());
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        using var job = WindowsJobObject.AssignIfRunning(process, null);
        Assert.Null(job);
        Assert.Equal(0, process.ExitCode);
    }

    /// <summary>A canceled attempt preserves its exact token and open job for a confirmed, idempotent retry.</summary>
    [Fact]
    public async Task PreCanceledRetirementKeepsJobOpenUntilRetryDrainsIt()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object retirement.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var process = new Process { StartInfo = fixture.Tree() };
        Assert.True(process.Start());
        using var job = WindowsJobObject.Assign(process, null);
        await fixture.WaitReadyAsync();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                return job.TerminateAndDrainAsync(TimeSpan.FromSeconds(5), cancellation.Token).AsTask();
            }

            throw new PlatformNotSupportedException("Windows job object retirement.");
        });
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        fixture.AssertAlive();
        Assert.NotNull(job.GetPeakMemoryBytes());

        await job.TerminateAndDrainAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        fixture.AssertExitedWithoutWaiting();
        Assert.Null(job.GetPeakMemoryBytes());
        await job.TerminateAndDrainAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        fixture.AssertExitedWithoutWaiting();
    }

    /// <summary>Legacy closure cannot be reported later as an observed zero-active-process drain.</summary>
    [Fact]
    public async Task LegacyClosedHandleCannotPretendRetirementWasConfirmed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object retirement.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var process = new Process { StartInfo = fixture.Tree() };
        Assert.True(process.Start());
        using var job = WindowsJobObject.Assign(process, null);
        await fixture.WaitReadyAsync();
        fixture.AssertAlive();

        job.Dispose();
        Assert.Null(job.GetPeakMemoryBytes());
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                return job.TerminateAndDrainAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)
                    .AsTask();
            }

            throw new PlatformNotSupportedException("Windows job object retirement.");
        });
        fixture.AssertExited();
    }
}
