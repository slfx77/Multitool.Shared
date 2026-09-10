namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>One UI-thread native frame request with a bounded movement interval.</summary>
/// <param name="Generation">Exact scene/presentation generation captured before rendering.</param>
/// <param name="Timestamp">Stopwatch timestamp for this frame.</param>
/// <param name="DeltaSeconds">Elapsed movement interval, clamped to zero through one tenth second.</param>
public readonly record struct NativeViewportFrame(long Generation, long Timestamp, float DeltaSeconds);
