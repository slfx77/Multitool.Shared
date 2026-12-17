using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one explicitly interpreted input, a coherent initial rest sample and exact prepared image bindings.</summary>
/// <remarks>
///     No GPU owner is created here. The adopting controller must retain this result until every
///     GPU dependent has retired, including failed-retirement retries, and only then call DisposeAsync.
///     Sample and image references are internal borrows; read and sample sequentially as their owners require.
///     A scene that declares layer sets has exactly one <see cref="SceneLayerVisibility" />, created here from the
///     document and the initial states and handed by reference to the renderer's presentation, inspection, walk
///     collision and capture, so one toggle reaches both alternating sample pairs and every consumer.
/// </remarks>
internal sealed class PreparedScene : IAsyncDisposable
{
    private readonly SceneSampleEvaluator _evaluator;
    private readonly NativeSceneInput _input;
    private readonly SceneLayerVisibility? _layers;
    private readonly SceneTexturePixels _pixels;
    private readonly Bounds3? _previewBounds;
    private readonly bool _previewBoundsMeasured;
    private readonly SceneSampleWorkspace _samples;
    private int _disposed;

    /// <summary>Retains a claimed source only after its complete CPU preparation succeeded.</summary>
    /// <param name="input">The exact claimed input whose owner remains live.</param>
    /// <param name="evaluator">Private-to-controller evaluator for subsequent coherent samples.</param>
    /// <param name="samples">Actual complete paired workspace with a published rest sample.</param>
    /// <param name="pixels">Prepared exact source image bindings retaining the initial pose domain.</param>
    /// <param name="previewBoundsMeasured">Whether staged preview preparation requested rest framing.</param>
    /// <param name="previewBounds">Owned rest bounds, or null for unframeable geometry or an unrequested measurement.</param>
    /// <param name="layers">The one layer state of this preparation, or null when the document declares no layer set.</param>
    private PreparedScene(NativeSceneInput input, SceneSampleEvaluator evaluator,
        SceneSampleWorkspace samples, SceneTexturePixels pixels, bool previewBoundsMeasured, Bounds3? previewBounds,
        SceneLayerVisibility? layers)
    {
        _input = input;
        _layers = layers;
        _evaluator = evaluator;
        _samples = samples;
        _pixels = pixels;
        _previewBoundsMeasured = previewBoundsMeasured;
        _previewBounds = previewBounds;
    }

    /// <summary>Gets exact immutable source identity for request and source-domain checks.</summary>
    internal ModelDocument Document => _input.Document;

    /// <summary>Gets the original selected scene index, never inferred from a display name.</summary>
    internal int SceneIndex => _input.SceneIndex;

    /// <summary>Gets the exact immutable color arithmetic retained by this source.</summary>
    internal NativeSceneColorDomain ColorDomain => _input.ColorDomain;

    /// <summary>Gets the depth representation retained by the exact acquired source.</summary>
    internal NativeSceneDepthFormat DepthFormat => _input.DepthFormat;

    /// <summary>Gets the same immutable scheduling declaration retained by the source owner.</summary>
    internal NativeSceneDrawSchedule? DrawSchedule => _input.DrawSchedule;

    /// <summary>Gets the exact application texture declaration retained with the source owner.</summary>
    internal NativeSceneTextureDeclarations? ApplicationTextures => _input.ApplicationTextures;

    /// <summary>Gets the exact stock display-blend declaration retained by the prepared input.</summary>
    internal NativeSceneDisplayBlends? DisplayBlends => _input.DisplayBlends;

    /// <summary>Gets the optional collision wireframe retained with the interactive input.</summary>
    internal NativeSceneCollisionOverlay? CollisionOverlay => _input.CollisionOverlay;

    /// <summary>
    ///     Gets the one layer state of this preparation, shared by reference with every consumer, or null when the
    ///     document declares no layer set.
    /// </summary>
    /// <remarks>It is changed on the owning UI thread and may be read from a render or capture thread.</remarks>
    internal SceneLayerVisibility? Layers => _layers;

    /// <summary>Gets the input's resource-free route factory, borrowed until native and source retirement completes.</summary>
    /// <remarks>CPU preparation preserves this delegate without invoking it or constructing native route ownership.</remarks>
    internal Func<INativeSceneDrawRoute>? DrawRouteFactory
    {
        get
        {
            VerifyAlive();
            return _input.DrawRouteFactory;
        }
    }

    /// <summary>Gets the sampler borrowed from this input for live display and capture.</summary>
    internal NativeSceneSurfaceAnimation? SurfaceAnimation
    {
        get
        {
            VerifyAlive();
            return _input.SurfaceAnimation;
        }
    }

    /// <summary>Gets the evaluator borrowed by the controller until this result retires.</summary>
    internal SceneSampleEvaluator Evaluator
    {
        get
        {
            VerifyAlive();
            return _evaluator;
        }
    }

    /// <summary>Gets the coherent sample workspace borrowed until this result retires.</summary>
    internal SceneSampleWorkspace Samples
    {
        get
        {
            VerifyAlive();
            return _samples;
        }
    }

    /// <summary>Gets immutable image bindings borrowed until this result retires.</summary>
    internal SceneTexturePixels Pixels
    {
        get
        {
            VerifyAlive();
            return _pixels;
        }
    }

    /// <summary>Retires CPU access and releases the claimed source after the caller's proven GPU retirement.</summary>
    /// <returns>The shared release attempt, or a retry of a settled failure owned by an existing ordered media owner.</returns>
    /// <exception cref="NativeSceneCleanupException">
    ///     Source cleanup failed; the exception retains the failed input and source
    ///     owner.
    /// </exception>
    /// <remarks>
    ///     This operation cannot establish GPU retirement itself. Cleanup failure remains observable;
    ///     retain the failed result until its source actually releases. Repeated disposal may retry only
    ///     MediaInputOwner or MediaInputLease after a settled failure; arbitrary owners remain one-shot.
    ///     The caller must preserve the same complete native-retirement proof on every attempt.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _disposed, 1);
        return _input.ReleaseAsync();
    }

    /// <summary>Returns the immutable rest bounds already measured by staged CPU preparation.</summary>
    /// <returns>Rest framing bounds, or null when no indexed non-sky geometry was frameable.</returns>
    /// <exception cref="InvalidOperationException">This preparation did not request rest framing.</exception>
    /// <exception cref="ObjectDisposedException">Source retirement has started.</exception>
    internal Bounds3? GetPreviewBounds()
    {
        VerifyAlive();
        if (!_previewBoundsMeasured)
        {
            throw new InvalidOperationException("This native scene preparation did not request preview bounds.");
        }

        return _previewBounds;
    }

    /// <summary>Acquires and claims one input, prepares both sample pairs, samples rest and admits actual PNG pixels.</summary>
    /// <param name="acquire">Invoked source factory; acquire/read/normalize and transfer a fresh input inside this callback.</param>
    /// <param name="options">Explicit CPU/image budgets and normal condition policy.</param>
    /// <param name="cancellationToken">Request/source cancellation preventing subsequent work and final publication.</param>
    /// <returns>One independently owned result suitable for OwnedPreparation adoption or stale-result disposal.</returns>
    /// <exception cref="ArgumentNullException">The factory or options are null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The factory returns null, reuses an input or a complete CPU budget is
    ///     exceeded.
    /// </exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled; any acquired claimed input has been released.</exception>
    /// <exception cref="NativeSceneCleanupException">
    ///     Source cleanup fails; exact input/owner and both failure contexts remain
    ///     retained.
    /// </exception>
    /// <remarks>
    ///     The source factory runs on the caller's context. CPU sample preparation runs once on the
    ///     thread pool; native image operations are awaited through actual completion before release. This
    ///     factory does not subscribe to source cancellation after return. The adopting view must retire the
    ///     matching request on later source cancellation and recheck request identity before publication.
    /// </remarks>
    internal static Task<PreparedScene> CreateAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options, CancellationToken cancellationToken)
    {
        return CreateAsync(acquire, options, false, null, cancellationToken);
    }

    /// <summary>Optionally measures rest framing on the existing CPU worker before image decoding or native ownership.</summary>
    /// <param name="acquire">Creates one newly owned input only when invoked.</param>
    /// <param name="options">Explicit sample, image and normal policies.</param>
    /// <param name="measurePreviewBounds">Requests preview bounds and typed CPU capability rejection for staged previews.</param>
    /// <param name="cancellationToken">The exact source/preparation lifetime drained before releasing the input.</param>
    /// <returns>One owned prepared scene containing the same rest sample used for admission and framing.</returns>
    /// <exception cref="NativeSceneCapabilityException">Staged CPU admission requires unsupported scene behavior.</exception>
    /// <exception cref="NativeSceneCleanupException">Input release fails, retaining both failure contexts.</exception>
    /// <remarks>The input's own <see cref="NativeSceneInput.LayerVisibility" /> sets the initial layer states.</remarks>
    internal static Task<PreparedScene> CreateAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options, bool measurePreviewBounds, CancellationToken cancellationToken)
    {
        return CreateAsync(acquire, options, measurePreviewBounds, null, cancellationToken);
    }

    /// <summary>Optionally measures rest framing on the existing CPU worker before image decoding or native ownership.</summary>
    /// <param name="acquire">Creates one newly owned input only when invoked.</param>
    /// <param name="options">Explicit sample, image and normal policies.</param>
    /// <param name="measurePreviewBounds">Requests preview bounds and typed CPU capability rejection for staged previews.</param>
    /// <param name="layerVisibility">
    ///     Initial layer-set states that replace the input's own, as a capture request names them; null keeps the
    ///     input's.
    /// </param>
    /// <param name="cancellationToken">The exact source/preparation lifetime drained before releasing the input.</param>
    /// <returns>One owned prepared scene containing the same rest sample used for admission and framing.</returns>
    /// <exception cref="NativeSceneCapabilityException">Staged CPU admission requires unsupported scene behavior.</exception>
    /// <exception cref="NativeSceneCleanupException">Input release fails, retaining both failure contexts.</exception>
    /// <remarks>Acquisition and native image-decoder failures are not classified as CPU capability rejection.</remarks>
    internal static async Task<PreparedScene> CreateAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options, bool measurePreviewBounds,
        IReadOnlyDictionary<string, bool>? layerVisibility, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        NativeSceneInput? input = null;
        var claimed = false;
        try
        {
            input = await acquire(cancellationToken).ConfigureAwait(false);
            if (input is null)
            {
                throw new InvalidOperationException("The native scene factory returned no owned input.");
            }

            input.Claim();
            claimed = true;
            cancellationToken.ThrowIfCancellationRequested();
            var prepared = await Task.Run(() => PrepareSamples(input, options, measurePreviewBounds,
                    layerVisibility, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var pixels = await SceneTexturePixels.PrepareAsync(prepared.Samples.Pose,
                options.MaximumEncodedImageBytes, options.MaximumPixelBytes, options.DisplayFiltering,
                input.ApplicationTextures, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedScene(input, prepared.Evaluator, prepared.Samples, pixels,
                measurePreviewBounds, prepared.PreviewBounds, prepared.Layers);
        }
        catch (Exception preparationFailure)
        {
            if (input is not null)
            {
                try
                {
                    if (claimed)
                    {
                        await input.ReleaseAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        await input.DisposeAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception cleanupFailure)
                {
                    throw new NativeSceneCleanupException(input, cleanupFailure, preparationFailure);
                }
            }

            throw;
        }
    }

    /// <summary>Creates and samples the exact two-pair CPU domain without native objects or callbacks.</summary>
    /// <param name="input">Claimed immutable document and exact scene index.</param>
    /// <param name="options">Explicit component budgets and existing normal policy.</param>
    /// <param name="measurePreviewBounds">Whether this worker must also measure the exact published rest sample.</param>
    /// <param name="layerVisibility">Initial layer-set states replacing the input's own, or null.</param>
    /// <param name="cancellationToken">Cancellation observed by each existing CPU preparation/evaluation stage.</param>
    /// <returns>
    ///     The evaluator, complete rest sample and layer state, created before any bounds are measured; partial managed
    ///     allocations do not escape.
    /// </returns>
    private static (SceneSampleEvaluator Evaluator, SceneSampleWorkspace Samples, Bounds3? PreviewBounds,
        SceneLayerVisibility? Layers) PrepareSamples(
            NativeSceneInput input, NativeScenePreparationOptions options, bool measurePreviewBounds,
            IReadOnlyDictionary<string, bool>? layerVisibility, CancellationToken cancellationToken)
    {
        try
        {
            if (measurePreviewBounds)
            {
                SceneValidation.RequirePreparedMaterials(input.Document, cancellationToken);
            }

            NativeSceneMaterialAdmission.Validate(input.Document, input.SceneIndex, cancellationToken);
            NativeSceneAnimationAdmission.Validate(input.Document, cancellationToken);
            var evaluator = input.CreateSampleEvaluator(options.MinimumReciprocalCondition, true, cancellationToken);
            var samples = evaluator.CreateWorkspace(input.SceneIndex, options.MaximumSampleBytes, cancellationToken);
            evaluator.EvaluateRest(samples, cancellationToken);
            NativeSceneColorPolicy.ValidateMaterials(input.ColorDomain, samples.Pose, input.DrawSchedule,
                cancellationToken);
            input.DisplayBlends?.ValidatePose(samples.Pose, input.ColorDomain, input.DrawSchedule, cancellationToken);
            var layers = input.CreateLayerVisibility(layerVisibility);
            Bounds3? previewBounds = null;
            if (measurePreviewBounds)
            {
                NativeSceneMaterialAdmission.Validate(samples.Pose, cancellationToken);
                previewBounds = ScenePresentationWorkspace.CreateForPose(samples.Pose, layers, cancellationToken)
                    .MeasurePreviewBounds(samples.Pose, cancellationToken);
            }
            // Typed declarations retain their existing pre-decoder check for explicit-camera capture and replacement.
            else if (input.Document.Nodes.Any(static node => node.Billboard is not null))
            {
                _ = ScenePresentationWorkspace.CreateForPose(samples.Pose, layers, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return (evaluator, samples, previewBounds, layers);
        }
        catch (NotSupportedException failure) when (measurePreviewBounds)
        {
            throw new NativeSceneCapabilityException(failure.Message, failure);
        }
    }

    /// <summary>Rejects new CPU/native borrowing after result retirement begins.</summary>
    /// <exception cref="ObjectDisposedException">Result disposal has started.</exception>
    private void VerifyAlive()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }
}
