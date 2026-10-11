// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Workflows;

/// <summary>Checks window-local progress projection, retirement and observable failures without native controls.</summary>
public sealed class WindowProgressControllerTests
{
    /// <summary>Last-begun scopes win, hidden reports remain available and retiring any older scope cannot hide the newest.</summary>
    [Fact]
    public void InterleavedScopesRestoreTheLatestRemainingState()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var first = controller.Begin("Archive");
        first.Report(1, 4);
        host.Drain();
        AssertSnapshot(host, "Archive", 0.25);
        using var second = controller.Begin("Audio");
        second.Report(1, 2);
        host.Drain();
        AssertSnapshot(host, "Audio", 0.5);
        var count = host.Published.Count;
        first.Report(3, 4);
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        AssertSnapshot(host, "Audio", 0.5);
        using var third = controller.Begin("Video");
        host.Drain();
        second.Dispose();
        host.Drain();
        AssertSnapshot(host, "Video", 0);
        third.Dispose();
        host.Drain();
        AssertSnapshot(host, "Archive", 0.75);
        first.Dispose();
        host.Drain();
        Assert.Null(host.Last);
        count = host.Published.Count;
        first.Report(4, 4);
        first.SetLabel("Late archive");
        first.SetIndeterminate(true);
        first.Dispose();
        host.Drain();
        Assert.Equal(count, host.Published.Count);
    }

    /// <summary>Changing totals may regress; fractional video reports retain per-mille resolution, coalesce and clamp.</summary>
    [Fact]
    public void CountsAndFractionalReportsKeepOriginalProgressSemantics()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var scope = controller.Begin("Convert");
        scope.Report(3, 4);
        host.Drain();
        AssertSnapshot(host, "Convert", 0.75);
        scope.Report(3, 8);
        host.Drain();
        AssertSnapshot(host, "Convert", 0.375);
        scope.Report(9, 0);
        host.Drain();
        AssertSnapshot(host, "Convert", 0);
        scope.Report(9, -1);
        host.Drain();
        AssertSnapshot(host, "Convert", 0);
        var frames = scope;
        ((IProgress<double>)frames).Report(0.2502);
        host.Drain();
        AssertSnapshot(host, "Convert", 0.25);
        var count = host.Published.Count;
        frames.Report(0.2509);
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        frames.Report(1.5);
        host.Drain();
        AssertSnapshot(host, "Convert", 1);
        frames.Report(-0.5);
        host.Drain();
        AssertSnapshot(host, "Convert", 0);
        frames.Report(double.PositiveInfinity);
        host.Drain();
        AssertSnapshot(host, "Convert", 1);
        frames.Report(double.NegativeInfinity);
        host.Drain();
        AssertSnapshot(host, "Convert", 0);
        frames.Report(0.5);
        host.Drain();
        AssertSnapshot(host, "Convert", 0.5);
        frames.Report(double.NaN);
        host.Drain();
        AssertSnapshot(host, "Convert", 0);
    }

    /// <summary>Live labels and indeterminate mode retain the last fraction and the existing status caption wording.</summary>
    [Fact]
    public void LabelsAndIndeterminateModePreserveFractionAndCaption()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var scope = controller.Begin("Extract", indeterminate: true);
        scope.Report(1, 4);
        host.Drain();
        Assert.Equal("Extract", AssertSnapshot(host, "Extract", 0.25, true).FormatCaption());
        scope.SetLabel("Extracting bank.pre");
        scope.SetIndeterminate(false);
        host.Drain();
        Assert.Equal("Extracting bank.pre — 25%",
            AssertSnapshot(host, "Extracting bank.pre", 0.25).FormatCaption());
        scope.SetIndeterminate(true);
        host.Drain();
        Assert.Equal("Extracting bank.pre",
            AssertSnapshot(host, "Extracting bank.pre", 0.25, true).FormatCaption());
    }

    /// <summary>Retiring one window neither clears nor takes admission away from another window's independent progress.</summary>
    [Fact]
    public void IndependentWindowsRetainIndependentScopesAndAdmission()
    {
        var first = new WindowProgressTestHost();
        var second = new WindowProgressTestHost();
        using var firstController = first.Controller;
        using var secondController = second.Controller;
        using var firstScope = firstController.Begin("First window");
        using var secondScope = secondController.Begin("Second window");
        firstScope.Report(1, 4);
        secondScope.Report(3, 4);
        first.Drain();
        second.Drain();
        firstController.Dispose();
        Assert.Null(first.Last);
        AssertSnapshot(second, "Second window", 0.75);
        using var next = secondController.Begin("Next export");
        second.Drain();
        AssertSnapshot(second, "Next export", 0);
        next.Dispose();
        second.Drain();
        AssertSnapshot(second, "Second window", 0.75);
    }

    /// <summary>A rejected dispatcher ticket is benign and does not prevent a later changed report from being displayed.</summary>
    [Fact]
    public void RejectedDispatchCanRecoverOnTheNextReport()
    {
        var host = new WindowProgressTestHost { RejectEnqueue = true };
        using var controller = host.Controller;
        using var scope = controller.Begin("Video");
        host.Drain();
        Assert.Empty(host.Published);
        Assert.Empty(host.Failures);
        host.RejectEnqueue = false;
        scope.Report(1, 2);
        host.Drain();
        AssertSnapshot(host, "Video", 0.5);
        Assert.Empty(host.Failures);
    }

    /// <summary>Worker scope retirement and already queued progress cannot republish after the window's synchronous clear.</summary>
    /// <returns>Completion after a worker retires its scope and the serialized host closes admission.</returns>
    [Fact]
    public async Task ControllerRetirementFencesQueuedAndLateScopeUpdates()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var first = controller.Begin("Archive");
        using var second = controller.Begin("Audio");
        host.Drain();
        AssertSnapshot(host, "Audio", 0);
        first.Report(1, 2);
        await Task.Run(second.Dispose, TestContext.Current.CancellationToken);
        controller.Dispose();
        Assert.Null(host.Last);
        var count = host.Published.Count;
        first.Report(1, 1);
        first.SetLabel("Late completion");
        first.SetIndeterminate(true);
        first.Dispose();
        var retirementCount = host.Published.Count;
        using var retired = controller.Begin("Too late");
        retired.Report(1, 1);
        ((IProgress<double>)retired).Report(0.5);
        retired.SetLabel("Retired progress");
        retired.SetIndeterminate(true);
        retired.Dispose();
        host.Drain();
        Assert.Equal(retirementCount, host.Published.Count);
        host.Drain();
        controller.Dispose();
        Assert.Equal(count, host.Published.Count);
        Assert.Equal(1, host.ClearAttempts);
    }

    /// <summary>A presenter that closes its window invalidates its own guard before any subsequent display side effect.</summary>
    [Fact]
    public void ReentrantRetirementInvalidatesTheOuterPresentationGuard()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        host.BeforePresent = (snapshot, isCurrent) =>
        {
            if (snapshot is null)
            {
                return;
            }
            Assert.True(isCurrent());
            controller.Dispose();
            Assert.False(isCurrent());
        };
        using var scope = controller.Begin("Reentrant export");
        host.Drain();
        Assert.Null(Assert.Single(host.Published));
        Assert.Equal(1, host.ClearAttempts);
        Assert.Empty(host.Failures);
    }

    /// <summary>Thrown dispatcher and presentation failures permit later display recovery but retain the exact original error.</summary>
    /// <param name="duringEnqueue">Whether dispatch admission rather than presentation throws the original error.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CallbackFailureRemainsObservableAfterPresentationRecovers(bool duringEnqueue)
    {
        var original = new IOException("Original progress failure.");
        var host = new WindowProgressTestHost
        {
            EnqueueFailure = duringEnqueue ? original : null,
            PresentationFailure = duringEnqueue ? null : original
        };
        var controller = host.Controller;
        using var scope = controller.Begin("Initial export");
        host.Drain();
        Assert.Same(original, Assert.Single(host.Failures));
        host.EnqueueFailure = null;
        host.PresentationFailure = null;
        scope.SetLabel("Recovered export");
        host.Drain();
        AssertSnapshot(host, "Recovered export", 0);
        Assert.Same(original, Assert.Throws<IOException>(controller.Dispose));
        Assert.Null(host.Last);
        Assert.Same(original, Assert.Throws<IOException>(controller.Dispose));
        Assert.Equal(1, host.ClearAttempts);
        Assert.Same(original, Assert.Single(host.Failures));
    }

    /// <summary>A failed final clear retries without reopening admission, preserving its original failure and failed observer.</summary>
    [Fact]
    public void FailedClearRetriesAndRetainsBothOriginalAndObserverFailures()
    {
        var original = new IOException("Final clear failed.");
        var observer = new InvalidOperationException("Failure observer failed.");
        var host = new WindowProgressTestHost { ObserverFailure = observer };
        var controller = host.Controller;
        host.BeforePresent = (snapshot, _) =>
        {
            if (snapshot is null && host.ClearAttempts == 1)
            {
                throw original;
            }
        };
        using var scope = controller.Begin("Still visible");
        host.Drain();
        AssertFailurePair(Assert.Throws<AggregateException>(controller.Dispose), original, observer);
        Assert.Same(original, Assert.Single(host.Failures));
        var retirementCount = host.Published.Count;
        using var retired = controller.Begin("Too late");
        retired.Report(1, 1);
        ((IProgress<double>)retired).Report(0.5);
        retired.SetLabel("Retired progress");
        retired.SetIndeterminate(true);
        retired.Dispose();
        host.Drain();
        Assert.Equal(retirementCount, host.Published.Count);
        scope.Report(1, 1);
        host.Drain();
        AssertSnapshot(host, "Still visible", 0);
        host.ObserverFailure = null;
        AssertFailurePair(Assert.Throws<AggregateException>(controller.Dispose), original, observer);
        Assert.Null(host.Last);
        AssertFailurePair(Assert.Throws<AggregateException>(controller.Dispose), original, observer);
        Assert.Equal(2, host.ClearAttempts);
        Assert.Same(original, Assert.Single(host.Failures));
    }

    /// <summary>Checks the committed display state and returns it for caption assertions.</summary>
    /// <param name="host">The serialized presentation host whose last committed snapshot is checked.</param>
    /// <param name="label">The expected live operation label.</param>
    /// <param name="fraction">The expected normalized fraction.</param>
    /// <param name="indeterminate">Whether the display should hide its numeric percentage.</param>
    /// <returns>The committed production snapshot.</returns>
    private static WindowProgressSnapshot AssertSnapshot(WindowProgressTestHost host, string label, double fraction,
        bool indeterminate = false)
    {
        var snapshot = Assert.IsType<WindowProgressSnapshot>(host.Last);
        Assert.Equal(label, snapshot.Label);
        Assert.Equal(fraction, snapshot.Fraction);
        Assert.Equal(indeterminate, snapshot.Indeterminate);
        return snapshot;
    }

    /// <summary>Checks exact original exception identity without imposing aggregate ordering.</summary>
    /// <param name="aggregate">The failure retained by controller retirement.</param>
    /// <param name="original">The original presentation failure.</param>
    /// <param name="observer">The failure raised while observing that original error.</param>
    private static void AssertFailurePair(AggregateException aggregate, Exception original, Exception observer)
    {
        var failures = aggregate.Flatten().InnerExceptions;
        Assert.Equal(2, failures.Count);
        Assert.Contains(failures, error => ReferenceEquals(original, error));
        Assert.Contains(failures, error => ReferenceEquals(observer, error));
    }
}
