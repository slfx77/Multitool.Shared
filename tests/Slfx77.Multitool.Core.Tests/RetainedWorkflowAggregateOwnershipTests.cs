// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete failure-graph projection without acquiring the same raw prerequisite through multiple errors.</summary>
public sealed class RetainedWorkflowAggregateOwnershipTests
{
    private static readonly IReadOnlyList<IReadOnlyList<string>> RetirementStages =
        [["Batch.Process"], ["Batch.Prepared"]];

    private static readonly RetainedWorkflowOperationMessages Messages = new(
        "No action.", "Action drained.", "Input failed.", "Action and cleanup failed.",
        "Cleanup reporting failed.", "Input retry failed.", "Retirement failed.");

    /// <summary>Original and aggregate-owned prerequisites retire once in declared stage order before the exact source.</summary>
    /// <returns>Completion after the original action failure is observed once and its source-last cleanup completes.</returns>
    [Fact]
    public async Task WrappedOriginalAndAggregateMarkersShareOneOrderedProjection()
    {
        var history = new List<string>();
        var duplicateRelease = new IOException("A closed original cursor was disposed a second time.");
        var prepared = new MediaInputLeaseTestResource("prepared", history,
            attempt => attempt == 1 ? ValueTask.CompletedTask : ValueTask.FromException(duplicateRelease));
        var aggregateProcess = new MediaInputLeaseTestResource("process", history);
        var source = new MediaInputLeaseTestResource("source", history);
        var root = new MediaInputOwner(source);
        var original = new IOException("Original prepared-input retirement failed.");
        original.Data["Batch.Prepared"] = prepared;
        var terminal = new AggregateException(original, new InvalidOperationException("Native presentation failed."));
        terminal.Data["Batch.Process"] = aggregateProcess;
        var projections = 0;
        var actionFinished = false;
        var workflow = RetainedWorkflowOperation.CreateBatchProjected(error =>
        {
            projections++;
            Assert.True(actionFinished);
            return Project(error);
        }, static () => { }, static error => throw error, static () => { }, Messages);
        var action = workflow.RunTrackedAsync(root.AcquireLease, () =>
        {
            var capture = workflow.CaptureInputFailure();
            capture(original);
            capture(original);
            Assert.Equal(0, projections);
            actionFinished = true;
            throw terminal;
        });
        Assert.Same(terminal, await Assert.ThrowsAsync<AggregateException>(() => action));
        await BeginDisposal(root);
        Assert.Equal(0, source.Calls);
        Assert.Empty(history);

        var failure = await Assert.ThrowsAsync<AggregateException>(() => workflow.CancelAndDrainAsync());

        Assert.Same(terminal, failure);
        Assert.DoesNotContain(duplicateRelease, failure.Flatten().InnerExceptions);
        Assert.Equal(1, projections);
        Assert.Equal(1, prepared.Calls);
        Assert.Equal(1, aggregateProcess.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(3, history.Count);
        Assert.Equal("process", history[0]);
        Assert.Equal("prepared", history[1]);
        Assert.Equal("source", history[2]);
        await workflow.CancelAndDrainAsync();
        await BeginDisposal(workflow);
    }

    /// <summary>
    ///     Projection failure retains original errors and the source; later cleanup retries reuse a successful
    ///     projection.
    /// </summary>
    /// <returns>Completion after a projection retry, an independent child cleanup retry and source-last release.</returns>
    [Fact]
    public async Task FailedProjectionAndCleanupRetryBeforeSourceWithoutRepeatingProjection()
    {
        var history = new List<string>();
        var original = new IOException("The worker retained its prepared input.");
        var projectionFailure = new InvalidOperationException("Input ownership projection failed.");
        var cleanupFailure = new IOException("The prepared input remains in use.");
        var child = new MediaInputLeaseTestResource("child", history,
            attempt => attempt == 1 ? ValueTask.FromException(cleanupFailure) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        var root = new MediaInputOwner(source);
        var projections = 0;
        var actions = 0;
        var workflow = RetainedWorkflowOperation.CreateBatchProjected(error =>
        {
            Assert.Same(original, error);
            if (++projections == 1)
            {
                throw projectionFailure;
            }

            return new MediaInputOwner(child);
        }, static () => { }, static error => throw error, static () => { }, Messages);
        var action = workflow.RunTrackedAsync(root.AcquireLease, () =>
        {
            actions++;
            workflow.CaptureInputFailure()(original);
            return Task.CompletedTask;
        });
        var actionFailure = await Assert.ThrowsAsync<AggregateException>(() => action);
        Assert.Contains(original, actionFailure.InnerExceptions);
        Assert.Contains(projectionFailure, actionFailure.InnerExceptions);
        Assert.Equal(1, projections);
        Assert.Equal(0, child.Calls);
        await BeginDisposal(root);
        Assert.Equal(0, source.Calls);

        var drainFailure = await Assert.ThrowsAsync<AggregateException>(() => workflow.CancelAndDrainAsync());

        Assert.Contains(cleanupFailure, drainFailure.Flatten().InnerExceptions);
        Assert.Equal(2, projections);
        Assert.Equal(1, child.Calls);
        Assert.Equal(0, source.Calls);
        await workflow.CancelAndDrainAsync();
        await workflow.CancelAndDrainAsync();
        Assert.Equal(2, projections);
        Assert.Equal(2, child.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(1, actions);
        Assert.Equal(3, history.Count);
        Assert.Equal("child", history[0]);
        Assert.Equal("child", history[1]);
        Assert.Equal("source", history[2]);
        await BeginDisposal(workflow);
    }

    /// <summary>Unmarked normalized errors project once after action completion without retaining an empty cleanup owner.</summary>
    /// <returns>Completion after ordinary source release and empty successor drains.</returns>
    [Fact]
    public async Task NullProjectionReleasesOrdinarySourceWithoutDeferredRetry()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        var root = new MediaInputOwner(source);
        var original = new InvalidDataException("An ordinary failed row has no retained input.");
        var projections = 0;
        var actionFinished = false;
        var workflow = RetainedWorkflowOperation.CreateBatchProjected(error =>
        {
            projections++;
            Assert.Same(original, error);
            Assert.True(actionFinished);
            return null;
        }, static () => { }, static error => throw error, static () => { }, Messages);

        await workflow.RunTrackedAsync(root.AcquireLease, async () =>
        {
            var capture = workflow.CaptureInputFailure();
            capture(original);
            capture(original);
            Assert.Equal(0, projections);
            await BeginDisposal(root);
            Assert.Equal(0, source.Calls);
            actionFinished = true;
        });

        Assert.Equal(1, projections);
        Assert.Equal(1, source.Calls);
        await workflow.CancelAndDrainAsync();
        await BeginDisposal(workflow);
        Assert.Equal(1, projections);
        Assert.Equal(1, source.Calls);
    }

    /// <summary>The default-source route keeps live original-error reporting while sharing complete-graph input projection.</summary>
    /// <returns>Completion after ordinary legacy admission reports its failure and explicit retirement releases the source.</returns>
    [Fact]
    public async Task DefaultSourceBatchKeepsLegacyReportingAndSourceLastRetirement()
    {
        var history = new List<string>();
        var child = new MediaInputLeaseTestResource("child", history);
        var source = new MediaInputLeaseTestResource("source", history);
        var root = new MediaInputOwner(source);
        var original = new IOException("The worker retained its original cursor.");
        original.Data["Batch.Prepared"] = child;
        var terminal = new AggregateException(original, new InvalidOperationException("The result observer failed."));
        var reports = new List<Exception>();
        var projections = 0;
        var workflow = RetainedWorkflowOperation.CreateBatchProjected(root.AcquireLease, error =>
        {
            projections++;
            return Project(error);
        }, static () => { }, reports.Add, static () => { }, Messages);

        await workflow.RunAsync(() =>
        {
            workflow.CaptureInputFailure()(original);
            Assert.Equal(0, projections);
            throw terminal;
        });

        Assert.Same(terminal, Assert.Single(reports));
        Assert.Equal(1, projections);
        Assert.Empty(history);
        await BeginDisposal(root);
        Assert.Equal(0, source.Calls);
        await BeginDisposal(workflow);
        Assert.Equal(1, child.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(2, history.Count);
        Assert.Equal("child", history[0]);
        Assert.Equal("source", history[1]);
    }

    /// <summary>Projects original asynchronous markers once across their aggregate graph in declared stage order.</summary>
    /// <param name="error">The completed original failure graph.</param>
    /// <returns>The ordered owner, or null when the graph contains no recognized input.</returns>
    private static IAsyncDisposable? Project(Exception error)
    {
        return MediaInputRetirement.GetRetirement(error,
            "Batch.Projected", RetirementStages, [],
            static _ => throw new InvalidOperationException("No synchronous marker."));
    }

    /// <summary>Converts one fresh source-root disposal attempt once.</summary>
    /// <param name="owner">The original root whose retained lease can defer actual source cleanup.</param>
    /// <returns>The current source-root retirement task.</returns>
    private static Task BeginDisposal(MediaInputOwner owner)
    {
        return owner.DisposeAsync().AsTask();
    }

    /// <summary>Converts one fresh retained-workflow retirement attempt once.</summary>
    /// <param name="owner">The original workflow whose ordered retry is requested.</param>
    /// <returns>The current workflow retirement task.</returns>
    private static Task BeginDisposal(RetainedWorkflowOperation owner)
    {
        return owner.DisposeAsync().AsTask();
    }
}
