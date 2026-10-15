// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Exercises complete binary capture and transferred input lifetime through actual owned child processes.</summary>
public sealed class MediaProcessOwnedCaptureTests
{
    private static readonly byte[] BinarySignature = [0, 255, 128, 13, 10, 65];

    /// <summary>Binary input and output exceed the diagnostic budget without truncation while oversized stderr drains.</summary>
    [Fact]
    public async Task FullBinaryRoundTripRemainsCompleteWhileDiagnosticsAreTruncated()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var expected = new byte[2 * MediaProcessRunner.MaximumRetainedErrorCharacters + 37];
        for (var index = 0; index < expected.Length; index++)
        {
            expected[index] = (byte)(index * 37);
        }

        var command = WithInput(fixture.Command(
            "[Console]::Error.Write('x' * 2097152); [Console]::Error.Write('diagnostic-tail'); [Console]::Error.Flush(); " +
            "$inputPipe = [Console]::OpenStandardInput(); $outputPipe = [Console]::OpenStandardOutput(); " +
            "$bytes = New-Object byte[] 4096; " +
            "while (($count = $inputPipe.Read($bytes, 0, $bytes.Length)) -ne 0) " +
            "{ $outputPipe.Write($bytes, 0, $count); $outputPipe.Flush() };",
            "head -c 2097152 /dev/zero | tr '\\000' x >&2; printf diagnostic-tail >&2; cat"));
        var producerCalls = 0;
        var producerFinished = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() => Assert.True(producerFinished));

        var result = await MediaProcessRunner.RunOwnedCaptureAsync(command, expected.Length,
            async (input, token) =>
            {
                Interlocked.Increment(ref producerCalls);
                for (var offset = 0; offset < expected.Length; offset += 65536)
                {
                    var count = Math.Min(65536, expected.Length - offset);
                    await input.WriteAsync(expected.AsMemory(offset, count), token);
                }

                producerFinished = true;
            }, lease, cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, result.StandardOutput.ToArray());
        Assert.Empty(result.StandardOutputText);
        Assert.Contains("stderr truncated", result.StandardError, StringComparison.Ordinal);
        Assert.EndsWith("diagnostic-tail", result.StandardError, StringComparison.Ordinal);
        Assert.InRange(result.StandardError.Length, MediaProcessRunner.MaximumRetainedErrorCharacters,
            MediaProcessRunner.MaximumRetainedErrorCharacters + 256);
        Assert.Equal(1, producerCalls);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>The inclusive byte cap returns all admitted bytes and refuses overflow instead of a truncated result.</summary>
    /// <param name="overflow">Whether the child writes one byte beyond the admitted capture.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExactCaptureCapIsInclusiveAndOverflowRetiresInput(bool overflow)
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        const int maximum = 65536;
        var count = maximum + (overflow ? 1 : 0);
        var command = fixture.Command(
            $"$bytes = New-Object byte[] {count}; $out = [Console]::OpenStandardOutput(); " +
            "$out.Write($bytes, 0, $bytes.Length); $out.Flush();",
            $"head -c {count} /dev/zero");
        var lease = new MediaProcessOwnedRunnerTestLease();

        var capture = MediaProcessRunner.RunOwnedCaptureAsync(command, maximum, inputOwner: lease,
            diagnosticName: "Capture boundary", cancellationToken: cancellation.Token);
        if (overflow)
        {
            var failure = await Assert.ThrowsAsync<InvalidDataException>(() => capture);
            Assert.Contains("Capture boundary process stdout exceeded the configured byte limit", failure.Message,
                StringComparison.Ordinal);
        }
        else
        {
            var result = await capture;
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(new byte[maximum], result.StandardOutput.ToArray());
        }

        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>A complete binary payload cannot turn an unsuccessful child exit into a successful capture.</summary>
    [Fact]
    public async Task NonzeroExitRejectsBinaryOutputAfterReleasingInput()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var command = fixture.Command(
            "$bytes = [byte[]](0, 255, 128, 13, 10, 65); $out = [Console]::OpenStandardOutput(); " +
            "$out.Write($bytes, 0, $bytes.Length); $out.Flush(); [Console]::Error.Write('bad packet'); exit 17;",
            "printf '\\000\\377\\200\\015\\012A'; printf 'bad packet' >&2; exit 17");
        var lease = new MediaProcessOwnedRunnerTestLease();

        var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
            MediaProcessRunner.RunOwnedCaptureAsync(command, BinarySignature.Length, inputOwner: lease,
                diagnosticName: "Capture exit", cancellationToken: cancellation.Token));

        Assert.Contains("Capture exit process exited with code 17", failure.Message, StringComparison.Ordinal);
        Assert.Contains("bad packet", failure.Message, StringComparison.Ordinal);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>A producer can explicitly tolerate broken stdin when the child has already produced a valid result.</summary>
    [Fact]
    public async Task ExplicitlyToleratedEarlyInputClosureStillReturnsCompleteOutput()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var command = WithInput(fixture.Command(
            "$bytes = [byte[]](0, 255, 128, 13, 10, 65); $out = [Console]::OpenStandardOutput(); " +
            "$out.Write($bytes, 0, $bytes.Length); $out.Flush(); exit 0;",
            "printf '\\000\\377\\200\\015\\012A'; exit 0"));
        var toleratedClosures = 0;
        var producerFinished = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() => Assert.True(producerFinished));

        var result = await MediaProcessRunner.RunOwnedCaptureAsync(command, BinarySignature.Length,
            async (input, token) =>
            {
                var block = new byte[65536];
                try
                {
                    for (var index = 0; index < 256; index++)
                    {
                        await input.WriteAsync(block, token);
                    }
                }
                catch (IOException)
                {
                    Interlocked.Increment(ref toleratedClosures);
                }
                finally
                {
                    producerFinished = true;
                }
            }, lease, cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(BinarySignature, result.StandardOutput.ToArray());
        Assert.Equal(1, toleratedClosures);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Failed input retirement preserves its original exception and the actual owner for explicit idempotent retry.</summary>
    [Fact]
    public async Task FailedInputReleaseRetainsExactFailureAndRetryableOwner()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var rejectRelease = true;
        var expected = new IOException("Captured input is still held.");
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            if (rejectRelease)
            {
                throw expected;
            }
        });

        var failure = await Assert.ThrowsAsync<IOException>(() =>
            MediaProcessRunner.RunOwnedCaptureAsync(fixture.Command("exit 0;", "exit 0"), 1, inputOwner: lease,
                cancellationToken: cancellation.Token));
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

    /// <summary>Pre-cancellation preserves the original token without starting a child or transferring its input.</summary>
    [Fact]
    public async Task PreCancellationLeavesInputCallerOwned()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var lease = new MediaProcessOwnedRunnerTestLease();

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MediaProcessRunner.RunOwnedCaptureAsync(fixture.Command("exit 0;", "exit 0"), 1, inputOwner: lease,
                cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.False(fixture.IsReady);
        Assert.Equal(0, lease.Attempts);
        Assert.Equal(0, lease.CompletedReleases);
        await lease.DisposeAsync();
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Cancellation ends the live process tree before releasing input and keeps the caller's original token.</summary>
    [Fact]
    public async Task CancellationRetiresTheLiveTreeBeforeReleasingInput()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease(fixture.AssertExited);
        var capture = MediaProcessRunner.RunOwnedCaptureAsync(fixture.Tree(), 1, inputOwner: lease,
            cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            await cancellation.CancelAsync();

            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                capture.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));

            Assert.Equal(cancellation.Token, failure.CancellationToken);
            fixture.AssertExited();
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await cancellation.CancelAsync();
            try
            {
                await capture.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            }
            catch (Exception failure)
            {
                if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable retirement)
                {
                    await retirement.DisposeAsync();
                }
            }
        }
    }

    /// <summary>Enables stdin only for a command that is paired with a borrowed producer.</summary>
    /// <param name="command">The fixture-owned launch configuration.</param>
    /// <returns>The same launch configuration with stdin redirected.</returns>
    private static ProcessStartInfo WithInput(ProcessStartInfo command)
    {
        command.RedirectStandardInput = true;
        return command;
    }

    /// <summary>Bounds real process tests without changing the production completion policy.</summary>
    /// <returns>A caller-owned cancellation source linked to the test runner.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
