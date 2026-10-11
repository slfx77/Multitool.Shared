using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An owned scene with explicit coordinate interpretation and optional source retention for one preparation request.</summary>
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
        : this(document, sceneIndex, sourceOwner, false)
    {
    }

    /// <summary>Retains exact source coordinates for a native scene whose cameras and queries use the same domain.</summary>
    /// <param name="document">The original immutable source; units, basis and geometry are never rewritten.</param>
    /// <param name="sceneIndex">The exact source scene to prepare.</param>
    /// <param name="sourceOwner">Optional source retention transferred only after input validation succeeds.</param>
    /// <returns>A fresh input preserving ordinary material, animation and skin admission during preparation.</returns>
    /// <exception cref="ArgumentNullException">The document is null; ownership remains with the caller.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is invalid; ownership remains with the caller.</exception>
    /// <remarks>
    ///     This defers only unit and basis interpretation. It does not normalize coordinates, admit additional source
    ///     skin modes or establish renderer support. Supply all camera, picking and collision values in this domain.
    /// </remarks>
    public static NativeSceneInput CreateInSourceCoordinates(ModelDocument document, int sceneIndex,
        IAsyncDisposable? sourceOwner = null)
    {
        return new NativeSceneInput(document, sceneIndex, sourceOwner, true);
    }

    /// <summary>Shares exact source ownership while recording an explicit coordinate policy.</summary>
    /// <param name="document">The immutable source retained by identity.</param>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="sourceOwner">The optional source lease adopted after validation.</param>
    /// <param name="useSourceCoordinates">Whether preparation preserves source unit and basis interpretation.</param>
    private NativeSceneInput(ModelDocument document, int sceneIndex, IAsyncDisposable? sourceOwner,
        bool useSourceCoordinates)
    {
        ArgumentNullException.ThrowIfNull(document);
        if ((uint)sceneIndex >= (uint)document.Scenes.Count) throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        Document = document;
        SceneIndex = sceneIndex;
        UsesSourceCoordinates = useSourceCoordinates;
        _sourceOwner = sourceOwner;
    }

    /// <summary>Gets the exact immutable document retained by this input, including after source release.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the exact original scene index, independently of names or display labels.</summary>
    public int SceneIndex { get; }

    /// <summary>Whether the owner explicitly supplies native camera and query values in unchanged source coordinates.</summary>
    public bool UsesSourceCoordinates { get; }

    /// <summary>Creates the coherent evaluator selected by this input without changing native capability admission.</summary>
    /// <param name="minimumReciprocalCondition">The preparation's explicit normal condition policy.</param>
    /// <param name="cancellationToken">Cancels ordinary pose validation and sample preparation.</param>
    /// <returns>An evaluator retaining the exact document and coordinate policy of this input.</returns>
    internal SceneSampleEvaluator CreateSampleEvaluator(double minimumReciprocalCondition,
        CancellationToken cancellationToken)
    {
        return CreateSampleEvaluator(minimumReciprocalCondition, false, cancellationToken);
    }

    /// <summary>Creates an evaluator after native admission has checked the selected source materials.</summary>
    /// <param name="minimumReciprocalCondition">The preparation's explicit normal condition policy.</param>
    /// <param name="retainSourceMaterials">Whether to retain structurally valid, separately admitted material declarations.</param>
    /// <param name="cancellationToken">Cancels validation and preparation.</param>
    /// <returns>An evaluator preserving this input's exact document, coordinate and ordinary skin policies.</returns>
    /// <remarks>Material retention does not establish renderer support; the caller must perform native capability admission.</remarks>
    internal SceneSampleEvaluator CreateSampleEvaluator(double minimumReciprocalCondition,
        bool retainSourceMaterials, CancellationToken cancellationToken)
    {
        if (UsesSourceCoordinates)
        {
            return SceneSampleEvaluator.CreateInSourceCoordinates(Document, retainSourceMaterials,
                minimumReciprocalCondition, cancellationToken);
        }
        return retainSourceMaterials
            ? SceneSampleEvaluator.CreateRetainingSourceMaterials(Document, minimumReciprocalCondition, cancellationToken)
            : new SceneSampleEvaluator(Document, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Gets the still-retained source owner for internal failure registration, never for duplicate release.</summary>
    internal IAsyncDisposable? RetainedSourceOwner
    {
        get
        {
            lock (_gate) return _sourceOwner;
        }
    }

    /// <summary>Gets actual successful claimant release, independently of an earlier retained cleanup exception.</summary>
    /// <remarks>This monotonic diagnostic does not grant native retirement or permission to dispose another owner.</remarks>
    internal bool IsSourceReleaseComplete
    {
        get
        {
            lock (_gate)
                return _claimed && _disposal?.IsCompletedSuccessfully == true && _sourceOwner is null;
        }
    }

    /// <summary>Releases an unclaimed input once; a transferred handle no longer controls its source lifetime.</summary>
    /// <returns>The same release operation for repeated unclaimed disposal, or completion after ownership transfer.</returns>
    /// <exception cref="NativeSceneCleanupException">Source cleanup failed; the exception retains this input and source owner.</exception>
    /// <remarks>
    ///     Source cleanup exceptions remain observable. A failed owner is retained by this handle;
    ///     public disposal does not retry it. Prepared results use their own internal release route after GPU retirement;
    ///     that route may retry the existing ordered media owners that explicitly support failed-release retries.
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
    /// <returns>The shared active or successful release, or an explicit retry of a failed ordered media owner.</returns>
    /// <remarks>
    ///     Only MediaInputOwner and MediaInputLease permit retries. Their existing contracts preserve released
    ///     prerequisite stages and final-reference authority. Other source owners retain their original failed task.
    ///     The claimant must establish complete preparation and native retirement before every invocation.
    /// </remarks>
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
            if (_disposal is not null &&
                (!allowClaimed || !_claimed || (!_disposal.IsFaulted && !_disposal.IsCanceled) ||
                 _sourceOwner is not (MediaInputOwner or MediaInputLease)))
                return new ValueTask(_disposal);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            owner = _sourceOwner;
        }

        _ = CompleteDisposalAsync(owner, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Observes one registered attempt and retains a failed owner without concurrent duplicate releases.</summary>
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
