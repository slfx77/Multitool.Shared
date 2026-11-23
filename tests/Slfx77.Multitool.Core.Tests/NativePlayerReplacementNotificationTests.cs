using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks actual post-adoption notifications without constructing a substitute player.</summary>
public sealed class NativePlayerReplacementNotificationTests
{
    /// <summary>A failing subscriber cannot turn an adopted decoder into failed preparation or skip later observers.</summary>
    [Fact]
    public void SubscriberFailureIsReportedAndLaterObserversContinue()
    {
        var failure = new IOException("Subscriber failed.");
        var owner = new object();
        var calls = 0;
        var reported = new List<Exception>();
        EventHandler observers = (_, _) => throw failure;
        observers += (sender, args) =>
        {
            Assert.Same(owner, sender);
            Assert.Same(EventArgs.Empty, args);
            calls++;
        };
        NativePlayerReplacementNotification.Publish(observers, owner, () => true, reported.Add);
        Assert.Same(failure, Assert.Single(reported));
        Assert.Equal(1, calls);
    }

    /// <summary>Retirement from either a normal subscriber or its failure reporter stops stale notifications.</summary>
    /// <param name="failure">Whether retirement occurs through the diagnostic path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentrantRetirementStopsRemainingObservers(bool failure)
    {
        var current = true;
        var calls = 0;
        EventHandler observers = (_, _) =>
        {
            if (failure)
            {
                throw new IOException("Subscriber failed.");
            }

            current = false;
        };
        observers += (_, _) => calls++;
        NativePlayerReplacementNotification.Publish(observers, this, () => current, _ => current = false);
        Assert.Equal(0, calls);
    }

    /// <summary>A failed diagnostics subscriber cannot escape into resource-adoption cleanup.</summary>
    [Fact]
    public void DiagnosticFailureIsContained()
    {
        var calls = 0;
        EventHandler observers = (_, _) => throw new IOException("Subscriber failed.");
        observers += (_, _) => calls++;
        NativePlayerReplacementNotification.Publish(observers, this, () => true,
            _ => throw new IOException("Diagnostic subscriber failed."));
        Assert.Equal(1, calls);
    }

    /// <summary>An already stale event and an empty event require no observer invocation.</summary>
    [Fact]
    public void StaleOrEmptyEventsDoNotNotify()
    {
        var calls = 0;
        NativePlayerReplacementNotification.Publish((_, _) => calls++, this, () => false, _ => calls++);
        NativePlayerReplacementNotification.Publish(null, this, () => true, _ => calls++);
        Assert.Equal(0, calls);
    }
}
