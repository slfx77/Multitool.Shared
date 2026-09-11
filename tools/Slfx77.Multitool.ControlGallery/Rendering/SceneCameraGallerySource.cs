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

    /// <summary>Creates distinct source/document objects with the accepted small fixture and its actual nine-second clip.</summary>
    /// <param name="name">Development ledger label; this never substitutes for reference identity.</param>
    internal SceneCameraGallerySource(string name)
    {
        Name = name;
        Document = SceneAtomicProbeInputs.Create(false);
    }

    /// <summary>Gets the stable development label.</summary>
    internal string Name { get; }
    /// <summary>Gets the exact original fixture document owned by this factory.</summary>
    internal SceneDocument Document { get; }
    /// <summary>Gets actual factory entry count.</summary>
    internal int Acquisitions => Volatile.Read(ref _acquisitions);
    /// <summary>Gets whether an actual NativeSceneInput transferred to the production preparation route.</summary>
    internal bool Transferred => Volatile.Read(ref _transferred) != 0;
    /// <summary>Gets whether the managed source has retired.</summary>
    internal bool Released => Volatile.Read(ref _released) != 0;
    /// <summary>Gets actual disposal invocations, separately from idempotent logical release.</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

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
        catch { DisposeAsync().AsTask().GetAwaiter().GetResult(); throw; }
    }

    /// <summary>Retires only this managed source; GPU ownership remains with the actual scene view.</summary>
    /// <returns>Completed logical source retirement, with every invocation counted.</returns>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposeCalls);
        Interlocked.Exchange(ref _released, 1);
        return ValueTask.CompletedTask;
    }
}
