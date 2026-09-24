using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one instrumented managed source lease acquired only by its actual input factory.</summary>
internal sealed class SceneViewProbeSource : IAsyncDisposable
{
    private readonly TaskCompletionSource _acquisition = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<ModelDocument> _documentFactory;
    private Task? _disposal;

    /// <summary>Configures explicit latches without acquiring any source or native resource.</summary>
    /// <param name="name">Unique fixture identity, separate from duplicate document labels.</param>
    /// <param name="holdAcquisition">Whether the actual factory waits even after cancellation.</param>
    /// <param name="holdRelease">Whether actual source disposal must wait for explicit release.</param>
    /// <param name="failure">Exact expected managed cleanup failure, or null for successful release.</param>
    /// <param name="documentFactory">Optional fresh document producer invoked inside the real acquisition.</param>
    internal SceneViewProbeSource(string name, bool holdAcquisition = false,
        bool holdRelease = false, Exception? failure = null, Func<ModelDocument>? documentFactory = null)
    {
        Name = name; ExpectedFailure = failure;
        _documentFactory = documentFactory ?? (() => SceneAtomicProbeInputs.Create(false));
        if (!holdAcquisition) _acquisition.SetResult();
        if (!holdRelease) _release.SetResult();
    }

    /// <summary>Gets this source's unique fixture identity.</summary>
    internal string Name { get; }
    /// <summary>Gets the exact immutable document created inside the real factory.</summary>
    internal ModelDocument? Document { get; private set; }
    /// <summary>Gets the exact request token supplied to the real input factory.</summary>
    internal CancellationToken AcquisitionToken { get; private set; }
    /// <summary>Gets actual input factory invocation count.</summary>
    internal int Acquisitions { get; private set; }
    /// <summary>Gets actual source-disposal callback count.</summary>
    internal int Releases { get; private set; }
    /// <summary>Gets whether that callback completed successfully.</summary>
    internal bool Released { get; private set; }
    /// <summary>Gets the exact deliberately retained source failure.</summary>
    internal Exception? ExpectedFailure { get; }
    /// <summary>Gets a phase marker published by actual source disposal before its latch wait.</summary>
    internal Task ReleaseEntered => _entered.Task;

    /// <summary>Acquires one fresh normalized input in its actual invocation, deliberately allowing a late-factory case.</summary>
    /// <param name="token">Actual source request token, recorded rather than manufactured.</param>
    /// <returns>The exact once-owned input after the explicit acquisition latch opens.</returns>
    internal async Task<NativeSceneInput> AcquireAsync(CancellationToken token)
    {
        AcquisitionToken = token;
        Acquisitions++;
        if (Acquisitions != 1) throw new InvalidOperationException("Fixture input was acquired twice.");
        Document = _documentFactory();
        await _acquisition.Task;
        return new NativeSceneInput(Document, 0, this);
    }

    /// <summary>Allows a deliberately held real input factory to complete.</summary>
    internal void ReleaseAcquisition() => _acquisition.TrySetResult();
    /// <summary>Allows an already entered source-disposal callback to complete or throw its exact fixture failure.</summary>
    internal void ReleaseDisposal() => _release.TrySetResult();

    /// <summary>Publishes one source-retirement marker before callbacks or awaits.</summary>
    /// <returns>The same complete source-release operation for all callers.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = CompleteAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Records the actual release phase and preserves expected failure identity without claiming success.</summary>
    /// <param name="completion">Already published source completion.</param>
    private async Task CompleteAsync(TaskCompletionSource completion)
    {
        Releases++;
        _entered.TrySetResult();
        try
        {
            await _release.Task;
            if (ExpectedFailure is not null) throw ExpectedFailure;
            Released = true;
            completion.SetResult();
        }
        catch (Exception failure)
        {
            completion.SetException(failure);
        }
    }
}
