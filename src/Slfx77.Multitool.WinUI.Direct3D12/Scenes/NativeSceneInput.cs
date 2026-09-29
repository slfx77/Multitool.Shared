using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An owned normalized scene and optional source retention created for one preparation request.</summary>
/// <remarks>
///     Create this input inside the invoked preparation factory, after acquiring its exact source lease.
///     A canceled request can skip its factory entirely. Do not capture an already acquired lease in an untracked
///     closure. A successful preparation claim transfers this handle's release responsibility to the prepared
///     result; disposing the original handle afterward cannot release that result's source prematurely.
/// </remarks>
public sealed class NativeSceneInput : IAsyncDisposable
{
    private readonly object _gate = new();
    private bool _claimed;
    private Task? _disposal;
    private IAsyncDisposable? _sourceOwner;

    /// <summary>Owns the supplied source retention only after document and scene-index validation succeeds.</summary>
    /// <param name="document">Exact immutable normalized source, already owning its scene/image data.</param>
    /// <param name="sceneIndex">Original source scene index; names do not identify a scene.</param>
    /// <param name="sourceOwner">
    ///     Optional explicit source lease or composite owner retained until prepared-scene retirement;
    ///     owners requiring thread affinity must marshal their own asynchronous release.
    /// </param>
    /// <exception cref="ArgumentNullException">The document is null; source ownership remains with the caller.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is invalid; source ownership remains with the caller.</exception>
    public NativeSceneInput(ModelDocument document, int sceneIndex, IAsyncDisposable? sourceOwner = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        if ((uint)sceneIndex >= (uint)document.Scenes.Count) throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        Document = document;
        SceneIndex = sceneIndex;
        _sourceOwner = sourceOwner;
    }

    /// <summary>Gets the exact immutable document retained by this input, including after source release.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the exact original scene index, independently of names or display labels.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets the still-retained source owner for internal failure registration, never for duplicate release.</summary>
    internal IAsyncDisposable? RetainedSourceOwner
    {
        get
        {
            lock (_gate) return _sourceOwner;
        }
    }

    /// <summary>Releases an unclaimed input once; a transferred handle no longer controls its source lifetime.</summary>
    /// <returns>The same release operation for repeated unclaimed disposal, or completion after ownership transfer.</returns>
    /// <exception cref="NativeSceneCleanupException">Source cleanup failed; the exception retains this input and source owner.</exception>
    /// <remarks>
    ///     Source cleanup exceptions remain observable. A failed owner is retained by this handle;
    ///     it is not called a second time. Prepared results use their own internal release route after GPU retirement.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return StartDisposal(false);
    }

    /// <summary>Admits this exact input to one preparation without invoking any external callback.</summary>
    /// <exception cref="ObjectDisposedException">Unclaimed input disposal has started.</exception>
    /// <exception cref="InvalidOperationException">This input already belongs to another preparation or result.</exception>
    internal void Claim()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            if (_claimed) throw new InvalidOperationException("A native scene input can be transferred only once.");
            _claimed = true;
        }
    }

    /// <summary>Releases the claimed input after preparation failure or the caller's complete GPU retirement.</summary>
    /// <returns>One shared release task whose success or failure is preserved for repeated calls.</returns>
    internal ValueTask ReleaseAsync()
    {
        return StartDisposal(true);
    }

    /// <summary>Publishes a single release marker before invoking a potentially reentrant source owner.</summary>
    /// <param name="allowClaimed">True only for the internal owner that claimed the input.</param>
    /// <returns>The existing or newly registered source-release operation.</returns>
    private ValueTask StartDisposal(bool allowClaimed)
    {
        TaskCompletionSource completion;
        IAsyncDisposable? owner;
        lock (_gate)
        {
            if (_claimed && !allowClaimed) return ValueTask.CompletedTask;
            if (_disposal is not null) return new ValueTask(_disposal);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            owner = _sourceOwner;
        }

        _ = CompleteDisposalAsync(owner, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Observes the sole owner callback and preserves a failed owner without duplicate release attempts.</summary>
    /// <param name="owner">Registered optional source owner; no borrowed document data is disposed.</param>
    /// <param name="completion">Already published release marker seen by concurrent or reentrant callers.</param>
    private async Task CompleteDisposalAsync(IAsyncDisposable? owner, TaskCompletionSource completion)
    {
        try
        {
            if (owner is not null) await owner.DisposeAsync().ConfigureAwait(false);
            lock (_gate) _sourceOwner = null;
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(new NativeSceneCleanupException(this, exception));
        }
    }
}
