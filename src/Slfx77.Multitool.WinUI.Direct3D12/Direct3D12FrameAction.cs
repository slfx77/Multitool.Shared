namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Synchronously records caller rendering into the shared owner's current frame.</summary>
/// <typeparam name="TState">Caller state supplied without allocating a per-frame closure.</typeparam>
/// <param name="context">Borrowed recorder and target access valid only for this invocation.</param>
/// <param name="state">Caller-owned rendering state.</param>
/// <remarks>
///     The callback must return the color resource to its render-target state. It must not close,
///     reset or submit the recorder, retain recorder/target handles, dispose borrowed native handles, or
///     reenter viewport ownership operations. Resource owners may retain the borrowed device within the
///     enclosing graphics lease's lifetime. Referenced resources remain caller-owned through GPU retirement.
/// </remarks>
public delegate void Direct3D12FrameAction<TState>(in Direct3D12FrameContext context, TState state);
