using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     An owned scene with explicit coordinate interpretation and optional source retention for one preparation
///     request.
/// </summary>
/// <remarks>
///     Create this input inside the invoked preparation factory, after acquiring its exact source lease.
///     A canceled request can skip its factory entirely. Do not capture an already acquired lease in an untracked
///     closure. A successful preparation claim transfers this handle's release responsibility to the prepared
///     result; disposing the original handle afterward cannot release that result's source prematurely.
/// </remarks>
public sealed class NativeSceneInput : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly IReadOnlyDictionary<string, bool>? _layerVisibility;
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

    /// <summary>Shares exact source ownership while recording an explicit coordinate policy.</summary>
    /// <param name="document">The immutable source retained by identity.</param>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="sourceOwner">The optional source lease adopted after validation.</param>
    /// <param name="useSourceCoordinates">Whether preparation preserves source unit and basis interpretation.</param>
    private NativeSceneInput(ModelDocument document, int sceneIndex, IAsyncDisposable? sourceOwner,
        bool useSourceCoordinates)
    {
        ArgumentNullException.ThrowIfNull(document);
        if ((uint)sceneIndex >= (uint)document.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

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

    /// <summary>Gets an optional application route factory for this exact input and its retained source lifetime.</summary>
    /// <remarks>
    ///     CPU preparation never invokes this factory. The native owner calls it to obtain a fresh resource-free,
    ///     uninitialized owner, retains that owner before initialization, and disposes it after GPU retirement.
    ///     A factory opts into structurally validated source-geometry retention, not additional renderer capabilities.
    /// </remarks>
    public Func<INativeSceneDrawRoute>? DrawRouteFactory { get; init; }

    /// <summary>Optional source surface animation sampled with the pose during live or offscreen vertex upload.</summary>
    public NativeSceneSurfaceAnimation? SurfaceAnimation { get; init; }

    /// <summary>Gets the immutable whole-scene color contract; existing inputs retain linear-light sRGB behavior.</summary>
    /// <remarks>Display-space output requires complete application route coverage and opaque presentation/capture.</remarks>
    public NativeSceneColorDomain ColorDomain { get; init; }

    /// <summary>Gets the immutable depth representation shared by color rendering and integer inspection.</summary>
    public NativeSceneDepthFormat DepthFormat { get; init; }

    /// <summary>Gets an optional immutable schedule bound to this exact static placement domain.</summary>
    /// <remarks>
    ///     Admission validates complete transparent coverage before native allocation; initialization alone grants no
    ///     support.
    /// </remarks>
    public NativeSceneDrawSchedule? DrawSchedule { get; init; }

    /// <summary>Gets exact additional image/sampler uses for application-owned selected primitives.</summary>
    public NativeSceneTextureDeclarations? ApplicationTextures { get; init; }

    /// <summary>Gets optional stock display-blend materials bound to this exact source and scene.</summary>
    public NativeSceneDisplayBlends? DisplayBlends { get; init; }

    /// <summary>Gets the optional collision wireframe for interactive presentation of this scene.</summary>
    public NativeSceneCollisionOverlay? CollisionOverlay { get; init; }

    /// <summary>Gets the initial state of named layer sets, applied over the source defaults when the scene is prepared.</summary>
    /// <remarks>
    ///     Null keeps every set at its default. An identity the document does not declare is ignored. The table is
    ///     copied when it is set.
    /// </remarks>
    public IReadOnlyDictionary<string, bool>? LayerVisibility
    {
        get => _layerVisibility;
        init => _layerVisibility = value is null
            ? null
            : new Dictionary<string, bool>(value, StringComparer.Ordinal).AsReadOnly();
    }

    /// <summary>Gets the still-retained source owner for internal failure registration, never for duplicate release.</summary>
    internal IAsyncDisposable? RetainedSourceOwner
    {
        get
        {
            lock (_gate)
            {
                return _sourceOwner;
            }
        }
    }

    /// <summary>Gets actual successful claimant release, independently of an earlier retained cleanup exception.</summary>
    /// <remarks>This monotonic diagnostic does not grant native retirement or permission to dispose another owner.</remarks>
    internal bool IsSourceReleaseComplete
    {
        get
        {
            lock (_gate)
            {
                return _claimed && _disposal?.IsCompletedSuccessfully == true && _sourceOwner is null;
            }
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

    /// <summary>Acquires the exact browser source only inside an invoked scene-preparation factory.</summary>
    /// <param name="document">The admitted immutable document; rejected inputs leave no untracked source lease.</param>
    /// <param name="sceneIndex">The exact original scene ordinal.</param>
    /// <param name="snapshot">The borrowed browser snapshot, or null for independently prepared arrays.</param>
    /// <param name="failedAcquisitionCleanup">
    ///     The presenter's existing collection retaining rejected-input cleanup for
    ///     explicit retry.
    /// </param>
    /// <param name="trace">Optional ownership observations; observation failures preserve their original cause.</param>
    /// <param name="token">Cancellation checked before acquiring a source lease.</param>
    /// <param name="drawRouteFactory">Optional resource-free route factory retained without invoking it during acquisition.</param>
    /// <param name="colorDomain">Immutable scene-wide target arithmetic, validated before acquiring a source lease.</param>
    /// <param name="drawSchedule">Optional immutable schedule bound to this exact document and scene.</param>
    /// <param name="depthFormat">Exact depth storage validated before acquiring a source lease.</param>
    /// <param name="applicationTextures">Resource-free source texture uses bound to the exact selected scene.</param>
    /// <param name="displayBlends">Optional stock display-blend declaration for the exact scene.</param>
    /// <param name="layerVisibility">Optional initial layer-set states, carried to preparation unchanged.</param>
    /// <param name="surfaceAnimation">Optional vertex surface sampler for this exact input.</param>
    /// <returns>An input owning its observed lease after successful validation; direct arrays acquire no lease.</returns>
    /// <exception cref="AggregateException">Input construction and its first source-cleanup attempt both failed.</exception>
    /// <remarks>
    ///     Only failed acquisition cleanup enters the collection. Successful inputs retain their ordinary
    ///     preparation/native ownership chain. The caller drains preparation before explicitly retrying the collection.
    /// </remarks>
    [SuppressMessage("Design", "CA1068:CancellationToken parameters must come last",
        Justification =
            "Existing internal positional callers retain their token position; optional program and color declarations are appended.")]
    internal static async Task<NativeSceneInput> AcquireAsync(ModelDocument document, int sceneIndex,
        BrowserSnapshot? snapshot, RetainedAsyncDisposal failedAcquisitionCleanup,
        Action<string, object>? trace, CancellationToken token, Func<INativeSceneDrawRoute>? drawRouteFactory = null,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
        NativeSceneDrawSchedule? drawSchedule = null,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
        NativeSceneTextureDeclarations? applicationTextures = null, NativeSceneDisplayBlends? displayBlends = null,
        IReadOnlyDictionary<string, bool>? layerVisibility = null, NativeSceneSurfaceAnimation? surfaceAnimation = null)
    {
        token.ThrowIfCancellationRequested();
        _ = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        drawSchedule?.ValidateBinding(document, sceneIndex);
        applicationTextures?.ValidateBinding(document, sceneIndex);
        displayBlends?.ValidateBinding(document, sceneIndex);
        if ((drawSchedule is not null || applicationTextures is not null) && drawRouteFactory is null)
        {
            throw new NotSupportedException("Application scheduling or textures require an application route.");
        }

        ArgumentNullException.ThrowIfNull(failedAcquisitionCleanup);
        NativeSceneColorPolicy.ValidateProgram(colorDomain, drawRouteFactory is not null);
        if (snapshot is null)
        {
            return new NativeSceneInput(document, sceneIndex)
            {
                DrawRouteFactory = drawRouteFactory, ColorDomain = colorDomain, DrawSchedule = drawSchedule,
                DepthFormat = depthFormat, ApplicationTextures = applicationTextures, DisplayBlends = displayBlends,
                LayerVisibility = layerVisibility, SurfaceAnimation = surfaceAnimation
            };
        }

        var lease = snapshot.AcquireLease();
        ObservedBrowserLease? observed = null;
        try
        {
            observed = new ObservedBrowserLease(lease, trace);
            return new NativeSceneInput(document, sceneIndex, observed)
            {
                DrawRouteFactory = drawRouteFactory, ColorDomain = colorDomain, DrawSchedule = drawSchedule,
                DepthFormat = depthFormat, ApplicationTextures = applicationTextures, DisplayBlends = displayBlends,
                LayerVisibility = layerVisibility, SurfaceAnimation = surfaceAnimation
            };
        }
        catch (Exception failure)
        {
            await failedAcquisitionCleanup.RunOwnedAsync(() => Task.FromException(failure),
                (IAsyncDisposable?)observed ?? lease);
            throw;
        }
    }

    /// <summary>Retains exact source coordinates for a native scene whose cameras and queries use the same domain.</summary>
    /// <param name="document">The original immutable source; units, basis and geometry are never rewritten.</param>
    /// <param name="sceneIndex">The exact source scene to prepare.</param>
    /// <param name="sourceOwner">Optional source retention transferred only after input validation succeeds.</param>
    /// <param name="depthFormat">Exact depth storage for color and inspection rendering.</param>
    /// <param name="displayBlends">Optional stock display-blend declaration for the exact scene.</param>
    /// <returns>A fresh input preserving ordinary material, animation and skin admission during preparation.</returns>
    /// <exception cref="ArgumentNullException">The document is null; ownership remains with the caller.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is invalid; ownership remains with the caller.</exception>
    /// <remarks>
    ///     This defers only unit and basis interpretation. It does not normalize coordinates, admit additional source
    ///     skin modes or establish renderer support. Supply all camera, picking and collision values in this domain.
    /// </remarks>
    public static NativeSceneInput CreateInSourceCoordinates(ModelDocument document, int sceneIndex,
        IAsyncDisposable? sourceOwner = null, NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
        NativeSceneDisplayBlends? displayBlends = null)
    {
        _ = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        displayBlends?.ValidateBinding(document, sceneIndex);
        return new NativeSceneInput(document, sceneIndex, sourceOwner, true)
            { DepthFormat = depthFormat, DisplayBlends = displayBlends };
    }

    /// <summary>Retains unchanged source coordinates with an explicitly supplied application draw-route factory.</summary>
    /// <param name="document">The exact immutable source retained without coordinate or attribute rewriting.</param>
    /// <param name="drawRouteFactory">Creates a fresh uninitialized owner only when the native host invokes it.</param>
    /// <param name="sceneIndex">The original selected source scene.</param>
    /// <param name="sourceOwner">Optional source ownership transferred only after input validation succeeds.</param>
    /// <returns>A fresh source-coordinate input retaining the factory without invoking it.</returns>
    /// <exception cref="ArgumentNullException">The document or factory is null; source ownership remains with the caller.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The selected scene is invalid; source ownership remains with the caller.</exception>
    public static NativeSceneInput CreateInSourceCoordinates(ModelDocument document,
        Func<INativeSceneDrawRoute> drawRouteFactory, int sceneIndex, IAsyncDisposable? sourceOwner = null)
    {
        ArgumentNullException.ThrowIfNull(drawRouteFactory);
        return new NativeSceneInput(document, sceneIndex, sourceOwner, true) { DrawRouteFactory = drawRouteFactory };
    }

    /// <summary>Retains a complete application program and explicit color contract in unchanged source coordinates.</summary>
    /// <param name="document">The exact immutable document retained through preparation and native retirement.</param>
    /// <param name="drawRouteFactory">Creates a fresh resource-free route on the native owner thread.</param>
    /// <param name="sceneIndex">The original selected scene.</param>
    /// <param name="colorDomain">The immutable scene-wide color arithmetic and output contract.</param>
    /// <param name="sourceOwner">Optional ownership transferred only after argument validation succeeds.</param>
    /// <returns>A fresh owned input; this method never invokes the route factory.</returns>
    /// <exception cref="ArgumentNullException">The document or factory is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index or color domain is invalid.</exception>
    public static NativeSceneInput CreateInSourceCoordinates(ModelDocument document,
        Func<INativeSceneDrawRoute> drawRouteFactory, int sceneIndex, NativeSceneColorDomain colorDomain,
        IAsyncDisposable? sourceOwner = null)
    {
        return CreateInSourceCoordinates(document, drawRouteFactory, sceneIndex, colorDomain, sourceOwner, null);
    }

    /// <summary>Retains an application route and a bound immutable schedule in unchanged source coordinates.</summary>
    /// <param name="document">Exact immutable source document.</param>
    /// <param name="drawRouteFactory">Resource-free factory retained until native initialization.</param>
    /// <param name="sceneIndex">Original selected scene.</param>
    /// <param name="colorDomain">Complete target arithmetic.</param>
    /// <param name="sourceOwner">Optional source owner, transferred only after argument validation.</param>
    /// <param name="drawSchedule">Optional static scheduling declaration for this exact source domain.</param>
    /// <param name="depthFormat">Exact depth storage; changing it requires a new prepared scene.</param>
    /// <param name="applicationTextures">Optional exact application image/sampler uses, requiring declared filtering.</param>
    /// <param name="displayBlends">Optional stock display-blend declaration for the exact scene.</param>
    /// <returns>A fresh input retaining the existing source and native ownership chain.</returns>
    /// <exception cref="ArgumentNullException">The document or factory is absent.</exception>
    /// <exception cref="ArgumentException">The schedule belongs to another exact source scene.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene or color domain is invalid.</exception>
    public static NativeSceneInput CreateInSourceCoordinates(ModelDocument document,
        Func<INativeSceneDrawRoute> drawRouteFactory, int sceneIndex, NativeSceneColorDomain colorDomain,
        IAsyncDisposable? sourceOwner, NativeSceneDrawSchedule? drawSchedule,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
        NativeSceneTextureDeclarations? applicationTextures = null, NativeSceneDisplayBlends? displayBlends = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(drawRouteFactory);
        NativeSceneColorPolicy.Validate(colorDomain);
        _ = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        drawSchedule?.ValidateBinding(document, sceneIndex);
        applicationTextures?.ValidateBinding(document, sceneIndex);
        displayBlends?.ValidateBinding(document, sceneIndex);
        return new NativeSceneInput(document, sceneIndex, sourceOwner, true)
        {
            DrawRouteFactory = drawRouteFactory, ColorDomain = colorDomain, DrawSchedule = drawSchedule,
            DepthFormat = depthFormat, ApplicationTextures = applicationTextures, DisplayBlends = displayBlends
        };
    }

    /// <summary>Creates the one layer state a preparation of this input shares with every consumer.</summary>
    /// <param name="states">
    ///     States named by a capture request, which replace <see cref="LayerVisibility" /> when not null.
    /// </param>
    /// <returns>A new layer state, or null when the document declares no layer set.</returns>
    /// <exception cref="ArgumentException">The states show two sets of one exclusive group.</exception>
    internal SceneLayerVisibility? CreateLayerVisibility(IReadOnlyDictionary<string, bool>? states)
    {
        return Document.LayerSets.Count == 0 ? null : new SceneLayerVisibility(Document, states ?? LayerVisibility);
    }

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
        NativeSceneColorPolicy.ValidateProgram(ColorDomain, DrawRouteFactory is not null);
        _ = NativeSceneDepthPolicy.TargetFormat(DepthFormat);
        DrawSchedule?.ValidateBinding(Document, SceneIndex);
        ApplicationTextures?.ValidateBinding(Document, SceneIndex);
        DisplayBlends?.ValidateBinding(Document, SceneIndex);
        if ((DrawSchedule is not null || ApplicationTextures is not null) && DrawRouteFactory is null)
        {
            throw new NotSupportedException("Application scheduling or textures require an application route.");
        }

        if (DrawRouteFactory is not null)
        {
            return SceneSampleEvaluator.CreateRetainingSourceGeometry(Document, UsesSourceCoordinates,
                minimumReciprocalCondition, cancellationToken);
        }

        if (UsesSourceCoordinates)
        {
            return SceneSampleEvaluator.CreateInSourceCoordinates(Document, retainSourceMaterials,
                minimumReciprocalCondition, cancellationToken);
        }

        return retainSourceMaterials
            ? SceneSampleEvaluator.CreateRetainingSourceMaterials(Document, minimumReciprocalCondition,
                cancellationToken)
            : new SceneSampleEvaluator(Document, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Admits this exact input to one preparation without invoking any external callback.</summary>
    /// <exception cref="ObjectDisposedException">Unclaimed input disposal has started.</exception>
    /// <exception cref="InvalidOperationException">This input already belongs to another preparation or result.</exception>
    internal void Claim()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            if (_claimed)
            {
                throw new InvalidOperationException("A native scene input can be transferred only once.");
            }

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
            if (_claimed && !allowClaimed)
            {
                return ValueTask.CompletedTask;
            }

            if (_disposal is not null &&
                (!allowClaimed || !_claimed || (!_disposal.IsFaulted && !_disposal.IsCanceled) ||
                 _sourceOwner is not (MediaInputOwner or MediaInputLease)))
            {
                return new ValueTask(_disposal);
            }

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
            if (owner is not null)
            {
                await owner.DisposeAsync().ConfigureAwait(false);
            }

            lock (_gate)
            {
                _sourceOwner = null;
            }

            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(new NativeSceneCleanupException(this, exception));
        }
    }
}
