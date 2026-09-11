using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one generated immutable source transferred through the real native input factory.</summary>
internal sealed class SceneAnimationGallerySource : IAsyncDisposable
{
    private int _acquisitions;
    private int _released;
    private int _transferred;
    private readonly TaskCompletionSource _admission = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Creates source data without acquiring graphics, starting playback or transferring its owner.</summary>
    /// <param name="number">Window-local source identity, independent of duplicate clip labels.</param>
    /// <param name="holdAcquisition">Whether a real source acquisition waits for explicit release or request cancellation.</param>
    internal SceneAnimationGallerySource(int number, bool holdAcquisition = false)
    {
        Name = "Animation source " + number;
        if (!holdAcquisition) _admission.SetResult();
        var geometry = SceneAtomicProbeInputs.Create(false);
        Document = new SceneDocument("native-animation-gallery", Name, geometry.Scenes, geometry.Nodes,
            geometry.Meshes, materials: geometry.Materials, sourceIdentity: Name,
            animations:
            [
                new SceneAnimation("Duplicate name", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, -1, 1, 1]),
                 new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .25f, 0, 0])],
                    durationSeconds: 1),
                new SceneAnimation("Duplicate name", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, .5f], [0, 0, 0, 0, .25f, 0])],
                    durationSeconds: .5f),
                new SceneAnimation("Unknown interval", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [.125f, 0, 0])]),
                new SceneAnimation("Zero interval", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [0, .125f, 0])], durationSeconds: 0),
                new SceneAnimation("Diagnostic overflow", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])],
                    durationSeconds: 1)
            ]);
        Clips = Array.AsReadOnly(new NativeSceneAnimationClip[]
            { new(0, 1), new(1, .5f), new(2, null), new(3, 0), new(4, 1) });
    }

    /// <summary>Gets the exact source label, never used as request identity.</summary>
    internal string Name { get; }
    /// <summary>Gets the exact immutable document supplied to the native preparation route.</summary>
    internal SceneDocument Document { get; }
    /// <summary>Gets original-index descriptors whose intervals are explicitly authored by this fixture.</summary>
    internal IReadOnlyList<NativeSceneAnimationClip> Clips { get; }
    /// <summary>Gets actual factory entries, including a canceled acquisition.</summary>
    internal int Acquisitions => Volatile.Read(ref _acquisitions);
    /// <summary>Gets whether the input handle transferred to the actual caller.</summary>
    internal bool Transferred => Volatile.Read(ref _transferred) != 0;
    /// <summary>Gets whether the actual source owner's disposal completed.</summary>
    internal bool Released => Volatile.Read(ref _released) != 0;

    /// <summary>Transfers a fresh input once, releasing any locally retained owner if admission fails first.</summary>
    /// <param name="cancellationToken">The real request token supplied by the view.</param>
    /// <returns>The complete input owned by actual native preparation.</returns>
    internal async Task<NativeSceneInput> AcquireAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _acquisitions) != 1)
            throw new InvalidOperationException("The fixture source cannot be acquired twice.");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _admission.Task.WaitAsync(cancellationToken);
            ObjectDisposedException.ThrowIf(Released, this);
            var input = new NativeSceneInput(Document, 0, this);
            Volatile.Write(ref _transferred, 1);
            return input;
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    /// <summary>Allows the deliberately held actual factory to continue without changing its cancellation or source identity.</summary>
    internal void ReleaseAcquisition() => _admission.TrySetResult();

    /// <summary>Completes this managed source's idempotent release; no GPU or borrowed owner is released here.</summary>
    /// <returns>Completed logical source retirement on whichever thread owns preparation cleanup.</returns>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _released, 1);
        return ValueTask.CompletedTask;
    }
}
