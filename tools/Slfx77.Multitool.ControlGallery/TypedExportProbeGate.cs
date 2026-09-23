namespace Slfx77.Multitool.ControlGallery;

/// <summary>Pauses one synthetic item or owner until the native probe explicitly releases it.</summary>
internal sealed class TypedExportProbeGate
{
    /// <summary>Signals that actual execution reached the controlled boundary.</summary>
    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Allows the held operation to continue without a timer standing in for completion.</summary>
    internal TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Releases the boundary idempotently during normal observation or window shutdown.</summary>
    internal void Release() => Released.TrySetResult();
}
