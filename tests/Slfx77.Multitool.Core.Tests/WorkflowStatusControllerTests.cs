// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies active projection without changing admitted work, source ownership or independent job progress.</summary>
public sealed class WorkflowStatusControllerTests
{
    private static readonly string[] ModelPane = ["Models"];
    private static readonly string[] ModelAudioPanes = ["Models", "Audio"];
    private static readonly string[] DuplicateModelPanes = ["Models", "Models"];

    [Fact]
    public void LoadingSummaryYieldsOnlyToCurrentProgressAndCannotClearNewerStatus()
    {
        var host = new WorkflowStatusTestHost();
        var models = host.Controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        var audio = host.Controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        host.Controller.SetTransientMessage(WorkflowStatusMessage.Raw("Opening"));
        audio.SetStatus("Audio complete");
        host.Drain();
        Assert.Equal("Opening", host.Last!.Text);
        models.SetStatus("12 of 35");
        host.Drain();
        Assert.Equal("12 of 35", host.Last!.Text);
        host.Controller.SetTransientMessage(WorkflowStatusMessage.Raw("Loading"));
        host.Controller.SetActivePane("Audio");
        host.Drain();
        Assert.Equal("Audio complete", host.Last!.Text);
        host.Controller.SetWindowMessage(WorkflowStatusMessage.Raw("Save failed"));
        host.Controller.SetTransientMessage(null);
        audio.SetStatus("Updated");
        host.Drain();
        Assert.Equal("Save failed", host.Last!.Text);
    }

    /// <summary>An inactive catalog completion remains available on return without replacing another pane's visible status.</summary>
    [Fact]
    public void InactiveCompletionIsRetainedWithoutReplacingActiveStatus()
    {
        var host = new WorkflowStatusTestHost();
        var models = host.Controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        var audio = host.Controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        models.SetStatus("Models loading");
        host.Drain();
        host.Controller.SetActivePane("Audio");
        audio.SetStatus("Audio ready");
        host.Drain();
        var count = host.Published.Count;
        models.SetStatus("Models complete");
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        Assert.Equal("Audio ready", host.Last!.Text);
        host.Controller.SetActivePane("Models");
        host.Drain();
        Assert.Equal("Models complete", host.Last!.Text);
    }

    /// <summary>Settings hides pane status while preserving the original keyed message and idempotent return projection.</summary>
    [Fact]
    public void InactiveHostRetainsKeyedMessageAndRepeatedSelectionIsIdempotent()
    {
        var host = new WorkflowStatusTestHost();
        var message = WorkflowStatusMessage.Resource("Audio.Catalog", 3, "bank.sbv");
        var audio = host.Controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Audio");
        audio.SetMessage(message);
        host.Drain();
        host.Controller.SetActivePane(null);
        host.Drain();
        Assert.Null(host.Last);
        host.Controller.SetActivePane("Audio");
        host.Drain();
        Assert.Same(message, host.Last);
        var count = host.Published.Count;
        host.Controller.SetActivePane("Audio");
        host.Controller.RefreshValidity();
        host.Drain();
        Assert.Equal(count, host.Published.Count);
    }

    /// <summary>Replacing the actual BrowserSession before dispatcher execution rejects an already queued old-source message.</summary>
    [Fact]
    public async Task QueuedOldSnapshotCannotPublishAfterReplacement()
    {
        await using var session = new BrowserSession();
        var source = new BrowserSourceLoadTestSource();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var original = session.Current!;
        var host = new WorkflowStatusTestHost();
        var old = host.Controller.CreateReporter("Models", () => session.IsCurrent(original),
            original.CancellationToken);
        host.Controller.SetActivePane("Models");
        old.SetStatus("Obsolete model count");
        await session.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        Assert.Equal(1, source.DisposalCalls);
        host.Drain();
        Assert.DoesNotContain(host.Published, message => message?.Text == "Obsolete model count");
        Assert.Null(host.Last);
    }

    /// <summary>A source listener's new message survives a later validity refresh and an obsolete listener completion.</summary>
    [Fact]
    public async Task NewSourceListenerMessageSurvivesRefreshOrdering()
    {
        await using var session = new BrowserSession();
        await session.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        var original = session.Current!;
        var host = new WorkflowStatusTestHost();
        var old = host.Controller.CreateReporter("Textures", () => session.IsCurrent(original),
            TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Textures");
        old.SetStatus("Old images");
        host.Drain();
        await session.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        var replacement = session.Current!;
        var current = host.Controller.CreateReporter("Textures", () => session.IsCurrent(replacement),
            TestContext.Current.CancellationToken);
        current.SetStatus("New images loading");
        host.Controller.RefreshValidity();
        old.SetStatus("Late old image count");
        host.Drain();
        Assert.Equal("New images loading", host.Last!.Text);
        host.Controller.SetActivePane("Audio");
        current.SetStatus("New images complete");
        host.Controller.RefreshValidity();
        host.Controller.SetActivePane("Textures");
        host.Drain();
        Assert.Equal("New images complete", host.Last!.Text);
    }

    /// <summary>Equal numeric generations from different sessions do not grant a foreign snapshot publication authority.</summary>
    [Fact]
    public async Task CapturedSessionIdentityRejectsEqualForeignGeneration()
    {
        await using var owning = new BrowserSession();
        await using var foreign = new BrowserSession();
        await owning.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        await foreign.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        var foreignSnapshot = foreign.Current!;
        Assert.Equal(owning.Current!.Generation, foreignSnapshot.Generation);
        var host = new WorkflowStatusTestHost();
        host.Controller.SetActivePane("Models");
        host.Controller
            .CreateReporter("Models", () => owning.IsCurrent(foreignSnapshot), TestContext.Current.CancellationToken)
            .SetStatus("Foreign result");
        host.Drain();
        Assert.DoesNotContain(host.Published, message => message?.Text == "Foreign result");
    }

    /// <summary>Independent direct-file status survives folder replacement but expires when its actual request is superseded.</summary>
    [Fact]
    public async Task DirectRequestAuthorityIsIndependentOfExploreSource()
    {
        await using var session = new BrowserSession();
        await session.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        var request = new object();
        var admitted = request;
        var host = new WorkflowStatusTestHost();
        var direct = host.Controller.CreateReporter("Models", () => ReferenceEquals(request, admitted),
            TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        direct.SetStatus("Direct Jimmy model");
        host.Drain();
        await session.ReplaceAsync(new BrowserSourceLoadTestSource(), TestContext.Current.CancellationToken);
        host.Controller.RefreshValidity();
        host.Drain();
        Assert.Equal("Direct Jimmy model", host.Last!.Text);
        request = new object();
        host.Controller.RefreshValidity();
        direct.SetStatus("Obsolete direct model");
        host.Drain();
        Assert.Null(host.Last);
        Assert.DoesNotContain(host.Published, message => message?.Text == "Obsolete direct model");
    }

    /// <summary>Expiration while inactive is checked again before a pane's old status can reappear.</summary>
    [Fact]
    public void NavigationPrunesExpiredInactiveStatus()
    {
        var current = true;
        var host = new WorkflowStatusTestHost();
        host.Controller.SetActivePane("Audio");
        host.Controller.CreateReporter("Models", () => current, TestContext.Current.CancellationToken)
            .SetStatus("Old Models");
        host.Drain();
        current = false;
        host.Controller.SetActivePane("Models");
        host.Drain();
        Assert.Null(host.Last);
        Assert.DoesNotContain(host.Published, message => message?.Text == "Old Models");
    }

    /// <summary>A token canceled before dispatch rejects a message without invoking its now-unneeded authority predicate.</summary>
    [Fact]
    public void CancellationBeforeDispatchRejectsQueuedMessage()
    {
        using var cancellation = new CancellationTokenSource();
        var reads = 0;
        var host = new WorkflowStatusTestHost();
        var reporter = host.Controller.CreateReporter("Models", () =>
        {
            reads++;
            return true;
        }, cancellation.Token);
        reporter.SetStatus("Canceled");
        cancellation.Cancel();
        host.Drain();
        Assert.Empty(host.Published);
        Assert.Equal(0, reads);
    }

    /// <summary>Merely disposing an uncanceled lifetime-token owner does not erase a completed valid message.</summary>
    [Fact]
    public void DisposedUncanceledTokenDoesNotExpireRetainedResult()
    {
        var cancellation = new CancellationTokenSource();
        var host = new WorkflowStatusTestHost();
        var reporter = host.Controller.CreateReporter("Audio", static () => true, cancellation.Token);
        host.Controller.SetActivePane("Audio");
        reporter.SetStatus("Catalog complete");
        host.Drain();
        cancellation.Dispose();
        host.Controller.RefreshValidity();
        host.Drain();
        Assert.Equal("Catalog complete", host.Last!.Text);
    }

    /// <summary>The controller never cancels work when its pane is hidden or its status is refreshed.</summary>
    [Fact]
    public void NavigationDoesNotCancelAdmittedWork()
    {
        using var cancellation = new CancellationTokenSource();
        var host = new WorkflowStatusTestHost();
        var reporter = host.Controller.CreateReporter("Models", static () => true, cancellation.Token);
        host.Controller.SetActivePane("Models");
        host.Controller.SetActivePane(null);
        host.Controller.RefreshValidity();
        reporter.SetStatus("Completed while Settings is open");
        host.Drain();
        Assert.False(cancellation.IsCancellationRequested);
        host.Controller.SetActivePane("Models");
        host.Drain();
        Assert.Equal("Completed while Settings is open", host.Last!.Text);
    }

    /// <summary>Queued work checks actual closure before reading captured source state or publishing native display values.</summary>
    [Fact]
    public void ClosureSuppressesQueuedPublicationAndAuthorityAccess()
    {
        var host = new WorkflowStatusTestHost();
        var reporter = host.Controller.CreateReporter("Models",
            () => throw new InvalidOperationException("Closed source read."), TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        reporter.SetStatus("Late result");
        host.Controller.SetWindowMessage(WorkflowStatusMessage.Raw("Late window error"));
        host.Controller.RefreshValidity();
        host.Closing = true;
        host.Drain();
        Assert.Empty(host.Published);
    }

    /// <summary>
    ///     Window-owned errors retain explicit precedence until their owner clears them, without destroying pane
    ///     messages.
    /// </summary>
    [Fact]
    public void WindowMessageHasExplicitLifetimeAndDoesNotErasePaneStatus()
    {
        var host = new WorkflowStatusTestHost();
        var reporter =
            host.Controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        var error = WorkflowStatusMessage.Resource("Source.Error", "Unreadable archive");
        host.Controller.SetActivePane("Models");
        reporter.SetStatus("Models ready");
        host.Controller.SetWindowMessage(error);
        host.Controller.SetActivePane(null);
        host.Controller.RefreshValidity();
        reporter.SetStatus("Models complete");
        host.Drain();
        Assert.Same(error, host.Last);
        host.Controller.SetActivePane("Models");
        host.Controller.SetWindowMessage(null);
        host.Drain();
        Assert.Equal("Models complete", host.Last!.Text);
    }

    /// <summary>Reentrant display-driven navigation leaves the final pane's message projected without a stale outer overwrite.</summary>
    [Fact]
    public void ReentrantPublisherPreservesFinalProjection()
    {
        var displayed = new List<string?>();
        WorkflowStatusController? controller = null;
        controller = new WorkflowStatusController(ModelAudioPanes, static action => action(), message =>
        {
            displayed.Add(message?.Text);
            if (message?.Text == "Models ready")
            {
                controller!.SetActivePane("Audio");
            }
        }, static () => false);
        controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken)
            .SetStatus("Audio ready");
        controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken)
            .SetStatus("Models ready");
        controller.SetActivePane("Models");
        Assert.Equal("Audio ready", displayed[^1]);
        var count = displayed.Count;
        controller.RefreshValidity();
        Assert.Equal(count, displayed.Count);
    }

    /// <summary>A failed latest display callback remains retryable without rerunning source work or losing its message.</summary>
    [Fact]
    public void PublicationFailureCanRetryRetainedMessage()
    {
        var fail = true;
        WorkflowStatusMessage? displayed = null;
        var controller = new WorkflowStatusController(ModelPane, static action => action(), message =>
        {
            if (message is not null && fail)
            {
                throw new InvalidOperationException("Display failed.");
            }

            displayed = message;
        }, static () => false);
        controller.SetActivePane("Models");
        var reporter = controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => reporter.SetStatus("Retained result"));
        fail = false;
        controller.RefreshValidity();
        Assert.Equal("Retained result", displayed!.Text);
    }

    /// <summary>A failing outer display callback cannot invalidate a newer projection completed by reentrant navigation.</summary>
    [Fact]
    public void FailingOuterPublisherDoesNotInvalidateNewerNestedProjection()
    {
        var displayed = new List<string?>();
        WorkflowStatusController? controller = null;
        controller = new WorkflowStatusController(ModelAudioPanes, static action => action(), message =>
        {
            displayed.Add(message?.Text);
            if (message?.Text != "Models ready")
            {
                return;
            }

            controller!.SetActivePane("Audio");
            throw new InvalidOperationException("Outer display observer failed after navigation.");
        }, static () => false);
        controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken)
            .SetStatus("Audio ready");
        controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken)
            .SetStatus("Models ready");
        Assert.Throws<InvalidOperationException>(() => controller.SetActivePane("Models"));
        Assert.Equal("Audio ready", displayed[^1]);
        var count = displayed.Count;
        controller.RefreshValidity();
        Assert.Equal(count, displayed.Count);
    }

    /// <summary>Foreign pane identities and duplicate registration cannot create extra retained slots.</summary>
    [Fact]
    public void RegistrationIsCopiedAndUnknownPaneCannotReport()
    {
        var registered = new List<string> { "Models" };
        var controller =
            new WorkflowStatusController(registered, static action => action(), static _ => { }, static () => false);
        registered.Add("Audio");
        Assert.Throws<ArgumentException>(() =>
            controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => controller.SetActivePane("Models "));
        Assert.Throws<ArgumentException>(() => new WorkflowStatusController(DuplicateModelPanes,
            static action => action(), static _ => { }, static () => false));
        Assert.Throws<ArgumentException>(() =>
            controller.CreateReporter(" ", static () => true, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            controller.CreateReporter("Models", null!, TestContext.Current.CancellationToken));
    }
}
