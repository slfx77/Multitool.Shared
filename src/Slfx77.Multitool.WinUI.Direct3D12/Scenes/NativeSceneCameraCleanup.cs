namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The action camera-input cleanup must take for one exact observed owner state.</summary>
internal enum NativeSceneCameraCleanupAction
{
    /// <summary>An installation or native callback is already executing; this caller performs no cleanup.</summary>
    Busy,

    /// <summary>A platform callback is on the stack; revoke state now and release native capture later.</summary>
    Defer,

    /// <summary>No platform callback is on the stack; release native capture on this call.</summary>
    Release,
}

/// <summary>Decides when camera-input cleanup may touch native pointer capture.</summary>
/// <remarks>Separated from <see cref="NativeSceneCameraInput"/> so the decision is exercised without a
/// SwapChainPanel, a Pointer or a dispatcher. This is the decision only: ordering, retention, failure
/// containment and the release itself remain in the owner, and their behavior still needs the native gate.</remarks>
internal static class NativeSceneCameraCleanup
{
    /// <summary>Chooses the cleanup action for one observed owner state.</summary>
    /// <param name="cleaning">Whether a cleanup pass is already executing.</param>
    /// <param name="installing">Nested native subscription installations in progress.</param>
    /// <param name="acquiringCapture">Whether native capture acquisition is executing.</param>
    /// <param name="releasingCapture">Whether a native capture release is already executing.</param>
    /// <param name="platformCallbackDepth">Nested platform layout, scale, suspension or view callbacks.</param>
    /// <param name="releaseRequested">Whether a gesture cancellation has requested capture release.</param>
    /// <param name="hasCapturePointer">Whether this owner still holds an actual native pointer capture.</param>
    /// <returns>The action for this exact state.</returns>
    /// <remarks>Mutating pointer capture while a platform layout or input pass is on the stack raises a
    /// WinUI fail-fast, which bypasses both the application and the domain unhandled-exception handlers
    /// and terminates the process without a managed record. Deferral exists only to avoid that; every
    /// other state keeps its original synchronous behavior so explicit commands remain unchanged.</remarks>
    internal static NativeSceneCameraCleanupAction Decide(bool cleaning, int installing, bool acquiringCapture,
        bool releasingCapture, int platformCallbackDepth, bool releaseRequested, bool hasCapturePointer)
    {
        if (cleaning || installing != 0 || acquiringCapture || releasingCapture)
            return NativeSceneCameraCleanupAction.Busy;
        return platformCallbackDepth != 0 && releaseRequested && hasCapturePointer
            ? NativeSceneCameraCleanupAction.Defer
            : NativeSceneCameraCleanupAction.Release;
    }
}
