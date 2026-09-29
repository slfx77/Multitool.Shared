namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Synchronously prepares caller-owned graphics resources after earlier shared submissions have retired.</summary>
/// <typeparam name="TState">Caller state supplied without allocating a per-invocation closure.</typeparam>
/// <param name="context">Borrowed native device access valid only for this invocation.</param>
/// <param name="state">Caller-owned preparation state.</param>
/// <remarks>
///     The callback must retain newly created resources through their last GPU use. It must not dispose
///     borrowed native handles, submit work independently, or reenter viewport ownership operations.
///     Resource owners may retain the borrowed device only within the enclosing graphics lease's lifetime.
/// </remarks>
public delegate void Direct3D12PreparationAction<TState>(in Direct3D12PreparationContext context, TState state);
