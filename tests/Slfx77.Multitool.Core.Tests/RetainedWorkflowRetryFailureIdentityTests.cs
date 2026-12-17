// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that an unhandled retry error keeps prior ownership separate from its replacement action's source.</summary>
public sealed class RetainedWorkflowRetryFailureIdentityTests
{
    private static readonly IReadOnlyList<IReadOnlyList<string>> Stages = [["RetryIdentity.Input"]];

    private static readonly RetainedWorkflowOperationMessages Messages = new(
        "No action.", "Action drained.", "Preparation failed.", "Action and cleanup failed.",
        "Reporting failed.", "Input retry failed.", "Retirement failed.");

    /// <summary>An uncaught marked retry failure is reported unchanged without projecting or retaining its old input twice.</summary>
    /// <param name="batchProjection">Whether complete-graph or existing immediate projection is selected.</param>
    /// <returns>Completion after the replacement source releases normally and the original source receives its own retry.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UncaughtOwnRetryDoesNotReprojectOldInputOrRetainReplacementSource(bool batchProjection)
    {
        var history = new List<string>();
        var original = new IOException("The original job retained its cursor.");
        var retryFailure = new IOException("The old cursor still cannot close.");
        var child = new MediaInputLeaseTestResource("old-child", history,
            attempt => attempt == 1 ? ValueTask.FromException(retryFailure) : ValueTask.CompletedTask);
        original.Data["RetryIdentity.Input"] = child;
        retryFailure.Data["RetryIdentity.Input"] = child;
        var oldResource = new MediaInputLeaseTestResource("old-source", history);
        var replacementResource = new MediaInputLeaseTestResource("replacement-source", history);
        var oldRoot = new MediaInputOwner(oldResource);
        var replacementRoot = new MediaInputOwner(replacementResource);
        var reports = new List<Exception>();
        var projections = 0;
        Func<Exception, IAsyncDisposable?> project = error =>
        {
            var result = MediaInputRetirement.GetRetirement(error, "RetryIdentity.Projected", Stages, [],
                static _ => throw new InvalidOperationException("No synchronous marker."));
            if (result is not null)
            {
                projections++;
            }

            return result;
        };
        var workflow = batchProjection
            ? RetainedWorkflowOperation.CreateBatchProjected(project, static () => { }, reports.Add, static () => { },
                Messages)
            : new RetainedWorkflowOperation(project, static () => { }, reports.Add, static () => { }, Messages);
        try
        {
            await workflow.RunAsync(oldRoot.AcquireLease, () =>
            {
                workflow.CaptureInputFailure()(original);
                return Task.CompletedTask;
            });
            await BeginDisposal(oldRoot);
            Assert.Equal(0, oldResource.Calls);
            Assert.Equal(1, projections);
            Exception? publicFailure = null;

            await workflow.RunAsync(replacementRoot.AcquireLease, async () =>
            {
                await BeginDisposal(replacementRoot);
                var retry = workflow.RetryRetainedInputsAsync();
                try
                {
                    await retry;
                }
                catch (Exception error)
                {
                    publicFailure = error;
                    throw;
                }
            });

            var reported = Assert.IsType<AggregateException>(Assert.Single(reports));
            Assert.Same(publicFailure, reported);
            Assert.Same(retryFailure, Assert.Single(reported.InnerExceptions));
            Assert.Equal(1, projections);
            Assert.Equal(1, child.Calls);
            Assert.Equal(0, oldResource.Calls);
            Assert.Equal(1, replacementResource.Calls);
            var foreignProjections = 0;
            var foreignReports = new List<Exception>();
            var foreign = new RetainedWorkflowOperation(error =>
            {
                Assert.Same(reported, error);
                foreignProjections++;
                return null;
            }, static () => { }, foreignReports.Add, static () => { }, Messages);
            await foreign.RunAsync(static () => MediaInputLease.Own(), () => throw reported);
            Assert.Equal(1, foreignProjections);
            Assert.Same(reported, Assert.Single(foreignReports));
            await BeginDisposal(foreign);
            await workflow.RetryRetainedInputsAsync();
            Assert.Equal(2, child.Calls);
            Assert.Equal(1, oldResource.Calls);
            Assert.Equal(1, replacementResource.Calls);
            Assert.Single(reports);
        }
        finally
        {
            await BeginDisposal(workflow);
            await BeginDisposal(oldRoot);
            await BeginDisposal(replacementRoot);
        }
    }

    /// <summary>Converts one fresh source-root disposal attempt once.</summary>
    /// <param name="owner">The original root retained by a workflow lease.</param>
    /// <returns>The current root retirement task.</returns>
    private static Task BeginDisposal(MediaInputOwner owner)
    {
        return owner.DisposeAsync().AsTask();
    }

    /// <summary>Converts one fresh workflow retirement attempt once.</summary>
    /// <param name="owner">The workflow whose explicit ordered cleanup is observed.</param>
    /// <returns>The current complete retirement task.</returns>
    private static Task BeginDisposal(RetainedWorkflowOperation owner)
    {
        return owner.DisposeAsync().AsTask();
    }
}
