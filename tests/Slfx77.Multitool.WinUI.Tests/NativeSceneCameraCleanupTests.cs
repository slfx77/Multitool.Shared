using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Covers when camera-input cleanup may touch native pointer capture.</summary>
/// <remarks>
///     Mutating pointer capture while a platform layout or input pass is on the stack raises a WinUI
///     fail-fast that bypasses both unhandled-exception handlers and kills the process with no managed record.
///     These cases pin the decision that prevents it. They do not cover ordering, retention, failure containment
///     or the release itself, which still require the native gate.
/// </remarks>
public sealed class NativeSceneCameraCleanupTests
{
    /// <summary>Evaluates the camera cleanup decision with independently selectable busy and pointer-capture state.</summary>
    /// <param name="cleaning">Whether cleanup is already executing.</param>
    /// <param name="installing">Active installation depth.</param>
    /// <param name="acquiringCapture">Whether pointer capture acquisition is executing.</param>
    /// <param name="releasingCapture">Whether pointer capture release is executing.</param>
    /// <param name="platformCallbackDepth">Active platform callback nesting depth.</param>
    /// <param name="releaseRequested">Whether native capture release has been requested.</param>
    /// <param name="hasCapturePointer">Whether this owner retains a captured pointer.</param>
    private static NativeSceneCameraCleanupAction Decide(bool cleaning = false, int installing = 0,
        bool acquiringCapture = false, bool releasingCapture = false, int platformCallbackDepth = 0,
        bool releaseRequested = false, bool hasCapturePointer = false)
    {
        return NativeSceneCameraCleanup.Decide(cleaning, installing, acquiringCapture, releasingCapture,
            platformCallbackDepth, releaseRequested, hasCapturePointer);
    }

    /// <summary>An idle owner with no callback or capture state selects immediate release.</summary>
    [Fact]
    public void AnIdleOwnerReleasesOnThisCall()
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Release, Decide());
    }

    /// <summary>Each busy owner state suppresses cleanup even when a platform callback holds requested capture.</summary>
    /// <param name="cleaning">Whether cleanup is active.</param>
    /// <param name="installing">Active installation depth.</param>
    /// <param name="acquiring">Whether capture acquisition is active.</param>
    /// <param name="releasing">Whether capture release is active.</param>
    [Theory]
    [InlineData(true, 0, false, false)]
    [InlineData(false, 1, false, false)]
    [InlineData(false, 0, true, false)]
    [InlineData(false, 0, false, true)]
    public void AnExecutingOwnerPerformsNoCleanup(bool cleaning, int installing, bool acquiring, bool releasing)
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Busy,
            Decide(cleaning, installing, acquiring, releasing, 1,
                true, true));
    }

    /// <summary>Requested capture release is deferred while a platform callback holds the captured pointer.</summary>
    [Fact]
    public void APlatformCallbackHoldingCaptureDefersOnlyTheNativeRelease()
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Defer,
            Decide(platformCallbackDepth: 1, releaseRequested: true, hasCapturePointer: true));
    }

    /// <summary>Nested platform callbacks also defer requested release of a captured pointer.</summary>
    /// <param name="depth">Positive platform callback nesting depth.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void NestedPlatformCallbacksStillDefer(int depth)
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Defer,
            Decide(platformCallbackDepth: depth, releaseRequested: true, hasCapturePointer: true));
    }

    /// <summary>Outside a platform callback, an idle owner selects immediate release of requested capture.</summary>
    [Fact]
    public void AnExplicitCommandHoldingCaptureStillReleasesSynchronously()
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 0, releaseRequested: true, hasCapturePointer: true));
    }

    /// <summary>A platform callback does not require deferral when the owner has no captured pointer.</summary>
    [Fact]
    public void APlatformCallbackWithNoCaptureDoesNotDefer()
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 1, releaseRequested: true, hasCapturePointer: false));
    }

    /// <summary>A platform callback does not require deferral when capture release was not requested.</summary>
    [Fact]
    public void APlatformCallbackWithNoRequestedReleaseDoesNotDefer()
    {
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 1, releaseRequested: false, hasCapturePointer: true));
    }

    /// <summary>The property the fix exists to guarantee, over the whole state space.</summary>
    /// <remarks>
    ///     Release is the only action that reaches ReleasePointerCapture, so no reachable state may
    ///     choose it while a platform callback is on the stack and this owner still holds a capture.
    /// </remarks>
    [Fact]
    public void NoStateReleasesNativeCaptureInsideAPlatformCallback()
    {
        var considered = 0;
        foreach (var cleaning in new[] { false, true })
        foreach (var installing in new[] { 0, 1, 2 })
        foreach (var acquiring in new[] { false, true })
        foreach (var releasing in new[] { false, true })
        foreach (var depth in new[] { 0, 1, 3 })
        foreach (var requested in new[] { false, true })
        foreach (var captured in new[] { false, true })
        {
            considered++;
            var action = NativeSceneCameraCleanup.Decide(cleaning, installing, acquiring,
                releasing, depth, requested, captured);
            if (depth != 0 && requested && captured)
            {
                Assert.NotEqual(NativeSceneCameraCleanupAction.Release, action);
            }
        }

        Assert.Equal(2 * 3 * 2 * 2 * 3 * 2 * 2, considered);
    }

    /// <summary>Outside a platform callback the decision matches the original synchronous behavior.</summary>
    /// <remarks>
    ///     Before the fix, a non-busy owner always released on the call. Deferral must not have changed
    ///     that for any state where no platform callback is on the stack.
    /// </remarks>
    [Fact]
    public void OutsideAPlatformCallbackTheDecisionIsUnchanged()
    {
        foreach (var cleaning in new[] { false, true })
        foreach (var installing in new[] { 0, 1 })
        foreach (var acquiring in new[] { false, true })
        foreach (var releasing in new[] { false, true })
        foreach (var requested in new[] { false, true })
        foreach (var captured in new[] { false, true })
        {
            var busy = cleaning || installing != 0 || acquiring || releasing;
            var expected = busy
                ? NativeSceneCameraCleanupAction.Busy
                : NativeSceneCameraCleanupAction.Release;
            Assert.Equal(expected, NativeSceneCameraCleanup.Decide(cleaning, installing,
                acquiring, releasing, 0, requested, captured));
        }
    }
}
