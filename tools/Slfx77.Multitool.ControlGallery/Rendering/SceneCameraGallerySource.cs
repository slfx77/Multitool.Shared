using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one independently constructed analytic document through the actual native input factory.</summary>
internal sealed class SceneCameraGallerySource : IAsyncDisposable
{
    private int _acquisitions;
    private int _transferred;
    private int _released;
    private int _disposeCalls;
    private readonly object _releaseLock = new();
    private readonly TaskCompletionSource? _releaseGate;
    private readonly TaskCompletionSource? _releaseEntered;
    private Task? _retirement;

    /// <summary>Creates distinct source/document objects with the accepted small fixture and its actual nine-second clip.</summary>
    /// <param name="name">Development ledger label; this never substitutes for reference identity.</param>
    internal SceneCameraGallerySource(string name) : this(name, SceneAtomicProbeInputs.Create(false)) { }

    /// <summary>Owns one independently transferred input while optionally sharing only its immutable document.</summary>
    /// <param name="name">Development ledger label, never source identity.</param>
    /// <param name="document">Exact immutable source supplied by the opt-in inspection fixture.</param>
    /// <param name="holdRelease">Whether normal source retirement waits for an explicit prepublished fixture gate.</param>
    internal SceneCameraGallerySource(string name, ModelDocument document, bool holdRelease = false)
    {
        Name = name;
        Document = document;
        if (holdRelease)
        {
            _releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _releaseEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Gets the stable development label.</summary>
    internal string Name { get; }
    /// <summary>Gets the exact original fixture document owned by this factory.</summary>
    internal ModelDocument Document { get; }
    /// <summary>Gets actual factory entry count.</summary>
    internal int Acquisitions => Volatile.Read(ref _acquisitions);
    /// <summary>Gets whether an actual NativeSceneInput transferred to the production preparation route.</summary>
    internal bool Transferred => Volatile.Read(ref _transferred) != 0;
    /// <summary>Gets whether the managed source has retired.</summary>
    internal bool Released => Volatile.Read(ref _released) != 0;
    /// <summary>Gets actual disposal invocations, separately from idempotent logical release.</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);
    /// <summary>Gets actual entry into the optional held source release, never inferred from a delay.</summary>
    internal Task ReleaseEntered => _releaseEntered?.Task ?? throw new InvalidOperationException("This source has no held release.");
    /// <summary>Gets whether the explicitly configured release latch still prevents completion.</summary>
    internal bool ReleaseHeld => _releaseGate is not null && !_releaseGate.Task.IsCompleted;
    /// <summary>Allows an already registered held release to finish; cleanup also calls this after a failed scenario.</summary>
    internal void AllowRelease() => _releaseGate?.TrySetResult();

    /// <summary>Transfers a fresh native input once or releases this locally retained owner on pre-transfer failure.</summary>
    /// <param name="token">The actual production request's factory cancellation token.</param>
    /// <returns>The input consumed by real paired-sample and PNG preparation.</returns>
    internal Task<NativeSceneInput> AcquireAsync(CancellationToken token)
    {
        if (Interlocked.Increment(ref _acquisitions) != 1) throw new InvalidOperationException("A camera source was acquired twice.");
        try
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(Released, this);
            var input = new NativeSceneInput(Document, 0, this);
            Volatile.Write(ref _transferred, 1);
            return Task.FromResult(input);
        }
        catch
        {
            // The held gate tests retirement after transfer; local factory failure must still drain synchronously.
            if (!Transferred) AllowRelease();
            DisposeAsync().AsTask().GetAwaiter().GetResult();
            throw;
        }
    }

    /// <summary>Retires only this managed source; GPU ownership remains with the actual scene view.</summary>
    /// <returns>Completed logical source retirement, with every invocation counted.</returns>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposeCalls);
        if (_releaseGate is not null)
        {
            lock (_releaseLock) return new ValueTask(_retirement ??= CompleteHeldReleaseAsync());
        }
        Interlocked.Exchange(ref _released, 1);
        return ValueTask.CompletedTask;
    }

    /// <summary>Records actual source-retirement entry before awaiting the one explicit diagnostic latch.</summary>
    /// <returns>Completion after this same managed owner is logically released.</returns>
    private async Task CompleteHeldReleaseAsync()
    {
        _releaseEntered!.TrySetResult();
        await _releaseGate!.Task.ConfigureAwait(false);
        Interlocked.Exchange(ref _released, 1);
    }
}
