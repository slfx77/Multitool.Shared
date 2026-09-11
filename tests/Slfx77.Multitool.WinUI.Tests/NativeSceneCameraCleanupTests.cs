using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Covers when camera-input cleanup may touch native pointer capture.</summary>
/// <remarks>Mutating pointer capture while a platform layout or input pass is on the stack raises a WinUI
/// fail-fast that bypasses both unhandled-exception handlers and kills the process with no managed record.
/// These cases pin the decision that prevents it. They do not cover ordering, retention, failure containment
/// or the release itself, which still require the native gate.</remarks>
public sealed class NativeSceneCameraCleanupTests
{
    private static NativeSceneCameraCleanupAction Decide(bool cleaning = false, int installing = 0,
        bool acquiringCapture = false, bool releasingCapture = false, int platformCallbackDepth = 0,
        bool releaseRequested = false, bool hasCapturePointer = false) =>
        NativeSceneCameraCleanup.Decide(cleaning, installing, acquiringCapture, releasingCapture,
            platformCallbackDepth, releaseRequested, hasCapturePointer);

    [Fact]
    public void AnIdleOwnerReleasesOnThisCall() => Assert.Equal(NativeSceneCameraCleanupAction.Release, Decide());

    [Theory]
    [InlineData(true, 0, false, false)]
    [InlineData(false, 1, false, false)]
    [InlineData(false, 0, true, false)]
    [InlineData(false, 0, false, true)]
    public void AnExecutingOwnerPerformsNoCleanup(bool cleaning, int installing, bool acquiring, bool releasing) =>
        Assert.Equal(NativeSceneCameraCleanupAction.Busy,
            Decide(cleaning, installing, acquiring, releasing, platformCallbackDepth: 1,
                releaseRequested: true, hasCapturePointer: true));

    [Fact]
    public void APlatformCallbackHoldingCaptureDefersOnlyTheNativeRelease() =>
        Assert.Equal(NativeSceneCameraCleanupAction.Defer,
            Decide(platformCallbackDepth: 1, releaseRequested: true, hasCapturePointer: true));

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void NestedPlatformCallbacksStillDefer(int depth) =>
        Assert.Equal(NativeSceneCameraCleanupAction.Defer,
            Decide(platformCallbackDepth: depth, releaseRequested: true, hasCapturePointer: true));

    [Fact]
    public void AnExplicitCommandHoldingCaptureStillReleasesSynchronously() =>
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 0, releaseRequested: true, hasCapturePointer: true));

    [Fact]
    public void APlatformCallbackWithNoCaptureDoesNotDefer() =>
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 1, releaseRequested: true, hasCapturePointer: false));

    [Fact]
    public void APlatformCallbackWithNoRequestedReleaseDoesNotDefer() =>
        Assert.Equal(NativeSceneCameraCleanupAction.Release,
            Decide(platformCallbackDepth: 1, releaseRequested: false, hasCapturePointer: true));

    /// <summary>The property the fix exists to guarantee, over the whole state space.</summary>
    /// <remarks>Release is the only action that reaches ReleasePointerCapture, so no reachable state may
    /// choose it while a platform callback is on the stack and this owner still holds a capture.</remarks>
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
                                        Assert.NotEqual(NativeSceneCameraCleanupAction.Release, action);
                                }
        Assert.Equal(2 * 3 * 2 * 2 * 3 * 2 * 2, considered);
    }

    /// <summary>Outside a platform callback the decision matches the original synchronous behavior.</summary>
    /// <remarks>Before the fix, a non-busy owner always released on the call. Deferral must not have changed
    /// that for any state where no platform callback is on the stack.</remarks>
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
                                    acquiring, releasing, platformCallbackDepth: 0, requested, captured));
                            }
    }
}
