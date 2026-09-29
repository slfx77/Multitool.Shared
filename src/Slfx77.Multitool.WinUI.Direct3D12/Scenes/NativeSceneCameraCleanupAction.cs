namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes
{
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
}
