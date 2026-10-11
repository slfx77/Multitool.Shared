using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks original conversion results and retained prepared-input ownership through the existing process owner.</summary>
public sealed class MediaProcessOwnedRunnerTests
{
    /// <summary>A nonzero conversion remains an original-code result with diagnostics after its input is released.</summary>
    [Fact]
    public async Task NonzeroExitPreservesDiagnosticsAndReleasesInputBeforeReturn()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var command = StderrOnly(fixture.Command("[Console]::Error.Write('bad packet'); exit 17;",
            "printf 'bad packet' >&2; exit 17"));

        var result = await MediaProcessRunner.RunOwnedAsync(command, lease, cancellationToken: cancellation.Token);

        Assert.Equal(17, result.ExitCode);
        Assert.Equal("bad packet", result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Invalid launch settings and pre-cancellation leave the input with its caller without launching a process.</summary>
    [Fact]
    public async Task ValidationAndPreCancellationDoNotTransferInput()
    {
        using var fixture = new MediaProcessFixture();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var invalid = fixture.Command("exit 0;", "exit 0");

        await Assert.ThrowsAsync<ArgumentException>(() => MediaProcessRunner.RunOwnedAsync(invalid, lease,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(fixture.IsReady);
        Assert.Equal(0, lease.Attempts);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var valid = StderrOnly(fixture.Command("exit 0;", "exit 0"));
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MediaProcessRunner.RunOwnedAsync(valid, lease, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.False(fixture.IsReady);
        Assert.Equal(0, lease.Attempts);
        Assert.Equal(0, lease.CompletedReleases);

        await lease.DisposeAsync();
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>A failed release after successful conversion retains the actual process owner for one successful retry.</summary>
    [Fact]
    public async Task FailedInputReleaseRetainsTheSameOwnerAndRetriesWithoutDuplicateRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var rejectRelease = true;
        var expected = new IOException("Prepared input could not be released.");
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            if (rejectRelease)
            {
                throw expected;
            }
        });
        var command = StderrOnly(fixture.Command("exit 0;", "exit 0"));
        var failure = await Assert.ThrowsAsync<IOException>(() =>
            MediaProcessRunner.RunOwnedAsync(command, lease, cancellationToken: cancellation.Token));
        var retirement = Assert.IsType<StreamingMediaProcess>(failure.Data[StreamingMediaProcess.RetirementDataKey]);
        try
        {
            Assert.Same(expected, failure);
            Assert.Equal(1, lease.Attempts);
            Assert.Equal(0, lease.CompletedReleases);
            rejectRelease = false;

            await retirement.DisposeAsync();
            Assert.Equal(2, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
            await retirement.DisposeAsync();
            Assert.Equal(2, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            rejectRelease = false;
            await retirement.DisposeAsync();
        }
    }

    /// <summary>Caller cancellation stays primary when automatic input retirement fails until an explicit retry.</summary>
    [Fact]
    public async Task CancellationPreservesTokenAndRetainsFailedInputRetirement()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var rejectRelease = true;
        var expected = new IOException("Canceled conversion input could not be released.");
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            if (rejectRelease)
            {
                throw expected;
            }
        });
        var command = StderrOnly(fixture.Tree());
        var conversion = MediaProcessRunner.RunOwnedAsync(command, lease, cancellationToken: cancellation.Token);
        StreamingMediaProcess? retirement = null;
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            retirement = Assert.IsType<StreamingMediaProcess>(failure.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Same(expected, failure.Data["StreamingMediaProcess.CleanupFailure"]);
            fixture.AssertExited();
            Assert.Equal(0, lease.CompletedReleases);
            var failedAttempts = lease.Attempts;
            Assert.True(failedAttempts >= 1);
            rejectRelease = false;

            await retirement.DisposeAsync();
            Assert.Equal(failedAttempts + 1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
            await retirement.DisposeAsync();
            Assert.Equal(failedAttempts + 1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            rejectRelease = false;
            await cancellation.CancelAsync();
            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }
            else
            {
                try
                {
                    await conversion;
                }
                catch (Exception failure)
                {
                    if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable retained)
                    {
                        await retained.DisposeAsync();
                    }
                }
            }
        }
    }

    /// <summary>Quiet conversion can exceed completion grace while the root and its diagnostic pipe are still active.</summary>
    [Fact]
    public async Task QuietExecutionHasNoWholeRunCompletionDeadline()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var command = StderrOnly(fixture.Command(
            "[Threading.Thread]::Sleep(600); [Console]::Error.Write('completed');",
            "sleep 0.6; printf completed >&2"));

        var result = await MediaProcessRunner.RunOwnedAsync(command, lease,
            completionGrace: TimeSpan.FromMilliseconds(200), cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("completed", result.StandardError);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Successful Windows conversion retires an exited root's live child before releasing the input.</summary>
    [Fact]
    public async Task ExitedWindowsRootRetiresAssignedChildBeforeInputRelease()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object descendant ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease(fixture.AssertExitedWithoutWaiting);
        var command = StderrOnly(fixture.Tree(exitParent: true));
        var conversion = MediaProcessRunner.RunOwnedAsync(command, lease, cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        fixture.AssertAlive();
        fixture.Release();

        var result = await conversion.WaitAsync(TimeSpan.FromSeconds(8), cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        fixture.AssertExitedWithoutWaiting();
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Adapts the existing fixture launch settings to the conversion runner's stderr-only profile.</summary>
    /// <param name="command">The caller-owned fixture configuration.</param>
    /// <returns>The same configuration without stdout redirection.</returns>
    private static ProcessStartInfo StderrOnly(ProcessStartInfo command)
    {
        command.RedirectStandardOutput = false;
        return command;
    }

    /// <summary>Bounds test execution independently of demand-driven conversion completion grace.</summary>
    /// <returns>A caller-owned cancellation source linked to the test runner.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
