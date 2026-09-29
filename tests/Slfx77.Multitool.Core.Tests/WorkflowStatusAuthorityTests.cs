// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises narrowed status authority without a second source owner or mutable reporter identity.</summary>
public sealed class WorkflowStatusAuthorityTests
{
    /// <summary>A new catalog request invalidates the old child while the original source authority remains valid.</summary>
    [Fact]
    public void NarrowedRequestCannotOverwriteNewerRequestWithinSameSource()
    {
        var host = new WorkflowStatusTestHost();
        var sourceCurrent = true;
        var request = 1;
        var source =
            host.Controller.CreateReporter("Models", () => sourceCurrent, TestContext.Current.CancellationToken);
        var old = source.WithAuthority(() => request == 1, TestContext.Current.CancellationToken);
        var current = source.WithAuthority(() => request == 2, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        old.SetStatus("Old catalog");
        request = 2;
        current.SetStatus("New direct catalog");
        host.Controller.RefreshValidity();
        old.SetStatus("Late old catalog");
        host.Drain();
        Assert.Equal("New direct catalog", host.Last!.Text);
        Assert.DoesNotContain(host.Published, message => message?.Text is "Old catalog" or "Late old catalog");
        sourceCurrent = false;
        host.Controller.RefreshValidity();
        current.SetStatus("Expired source");
        host.Drain();
        Assert.Null(host.Last);
    }

    /// <summary>
    ///     A child's valid predicate cannot bypass expired parent authority, and failed parent authority short-circuits
    ///     the child.
    /// </summary>
    [Fact]
    public void ParentExpirationCannotBeBypassedByValidChild()
    {
        var host = new WorkflowStatusTestHost();
        var parentCurrent = true;
        var reads = 0;
        var parent =
            host.Controller.CreateReporter("Audio", () => parentCurrent, TestContext.Current.CancellationToken);
        var child = parent.WithAuthority(() =>
        {
            reads++;
            return true;
        }, TestContext.Current.CancellationToken);
        child.SetStatus("Expired parent");
        parentCurrent = false;
        host.Drain();
        Assert.Empty(host.Published);
        Assert.Equal(0, reads);
    }

    /// <summary>Canceling a child authority does not cancel or invalidate the parent or a sibling request.</summary>
    [Fact]
    public void ChildCancellationDoesNotMutateParentOrSiblingAuthority()
    {
        using var childCancellation = new CancellationTokenSource();
        var host = new WorkflowStatusTestHost();
        var parent = host.Controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        var child = parent.WithAuthority(static () => true, childCancellation.Token);
        var sibling = parent.WithAuthority(static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        child.SetStatus("Canceled child");
        childCancellation.Cancel();
        parent.SetStatus("Parent remains valid");
        host.Drain();
        Assert.Equal("Parent remains valid", host.Last!.Text);
        sibling.SetStatus("Sibling remains valid");
        host.Drain();
        Assert.Equal("Sibling remains valid", host.Last!.Text);
        Assert.DoesNotContain(host.Published, message => message?.Text == "Canceled child");
    }

    /// <summary>Canceling the parent's authority invalidates all previously captured descendants.</summary>
    [Fact]
    public void ParentCancellationInvalidatesDescendantAuthority()
    {
        using var parentCancellation = new CancellationTokenSource();
        var host = new WorkflowStatusTestHost();
        var parent = host.Controller.CreateReporter("Models", static () => true, parentCancellation.Token);
        var descendant = parent.WithAuthority(static () => true, TestContext.Current.CancellationToken)
            .WithAuthority(static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Models");
        descendant.SetStatus("Deep request complete");
        host.Drain();
        Assert.Equal("Deep request complete", host.Last!.Text);
        parentCancellation.Cancel();
        host.Controller.RefreshValidity();
        descendant.SetStatus("Late descendant");
        host.Drain();
        Assert.Null(host.Last);
    }

    /// <summary>Null narrowing predicates fail immediately and leave the original reporter usable.</summary>
    [Fact]
    public void InvalidNarrowingDoesNotChangeOriginalReporter()
    {
        var host = new WorkflowStatusTestHost();
        var reporter =
            host.Controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentNullException>(() =>
            reporter.WithAuthority(null!, TestContext.Current.CancellationToken));
        host.Controller.SetActivePane("Audio");
        reporter.SetStatus("Original authority");
        host.Drain();
        Assert.Equal("Original authority", host.Last!.Text);
    }
}
