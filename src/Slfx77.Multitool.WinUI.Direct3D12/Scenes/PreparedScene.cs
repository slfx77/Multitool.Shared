using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one normalized input, a coherent initial rest sample and exact prepared image bindings.</summary>
/// <remarks>
///     No GPU owner is created here. The adopting controller must retain this result until every
///     GPU dependent has retired, including failed-retirement retries, and only then call DisposeAsync.
///     Sample and image references are internal borrows; read and sample sequentially as their owners require.
/// </remarks>
internal sealed class PreparedScene : IAsyncDisposable
{
    private readonly SceneSampleEvaluator _evaluator;
    private readonly NativeSceneInput _input;
    private readonly SceneTexturePixels _pixels;
    private readonly SceneSampleWorkspace _samples;
    private int _disposed;

    /// <summary>Retains a claimed source only after its complete CPU preparation succeeded.</summary>
    /// <param name="input">The exact claimed input whose owner remains live.</param>
    /// <param name="evaluator">Private-to-controller evaluator for subsequent coherent samples.</param>
    /// <param name="samples">Actual complete paired workspace with a published rest sample.</param>
    /// <param name="pixels">Prepared exact source image bindings retaining the initial pose domain.</param>
    private PreparedScene(NativeSceneInput input, SceneSampleEvaluator evaluator,
        SceneSampleWorkspace samples, SceneTexturePixels pixels)
    {
        _input = input;
        _evaluator = evaluator;
        _samples = samples;
        _pixels = pixels;
    }

    /// <summary>Gets exact immutable source identity for request and source-domain checks.</summary>
    internal ModelDocument Document => _input.Document;

    /// <summary>Gets the original selected scene index, never inferred from a display name.</summary>
    internal int SceneIndex => _input.SceneIndex;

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

    /// <summary>Retires CPU access and releases the claimed source once after the caller's proven GPU retirement.</summary>
    /// <returns>The same registered source-release operation for duplicate or reentrant disposal.</returns>
    /// <exception cref="NativeSceneCleanupException">
    ///     Source cleanup failed; the exception retains the failed input and source
    ///     owner.
    /// </exception>
    /// <remarks>
    ///     This operation cannot establish GPU retirement itself. Cleanup failure remains observable;
    ///     retain the failed result for diagnostics rather than reporting successful source cleanup.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _disposed, 1);
        return _input.ReleaseAsync();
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
    internal static async Task<PreparedScene> CreateAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        NativeSceneInput? input = null;
        var claimed = false;
        try
        {
            input = await acquire(cancellationToken).ConfigureAwait(false);
            if (input is null) throw new InvalidOperationException("The native scene factory returned no owned input.");
            input.Claim();
            claimed = true;
            cancellationToken.ThrowIfCancellationRequested();
            var prepared = await Task.Run(() => PrepareSamples(input, options, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var pixels = await SceneTexturePixels.PrepareAsync(prepared.Samples.Pose,
                options.MaximumEncodedImageBytes, options.MaximumPixelBytes, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedScene(input, prepared.Evaluator, prepared.Samples, pixels);
        }
        catch (Exception preparationFailure)
        {
            if (input is not null)
            {
                try
                {
                    if (claimed) await input.ReleaseAsync().ConfigureAwait(false);
                    else await input.DisposeAsync().ConfigureAwait(false);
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
    /// <param name="cancellationToken">Cancellation observed by each existing CPU preparation/evaluation stage.</param>
    /// <returns>The evaluator and complete rest sample; partial managed allocations do not escape.</returns>
    private static (SceneSampleEvaluator Evaluator, SceneSampleWorkspace Samples) PrepareSamples(
        NativeSceneInput input, NativeScenePreparationOptions options, CancellationToken cancellationToken)
    {
        NativeSceneMaterialAdmission.Validate(input.Document, input.SceneIndex, cancellationToken);
        NativeSceneAnimationAdmission.Validate(input.Document, cancellationToken);
        var evaluator = new SceneSampleEvaluator(input.Document, options.MinimumReciprocalCondition, cancellationToken);
        var samples = evaluator.CreateWorkspace(input.SceneIndex, options.MaximumSampleBytes, cancellationToken);
        evaluator.EvaluateRest(samples, cancellationToken);
        // Typed declarations need the same capability checks as the eventual renderer before image decoding begins.
        // This temporary layout borrows the existing document; later sampled bases are checked atomically on presentation updates.
        if (input.Document.Nodes.Any(static node => node.Billboard is not null))
            _ = new ScenePresentationWorkspace(input.Document, input.SceneIndex, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return (evaluator, samples);
    }

    /// <summary>Rejects new CPU/native borrowing after result retirement begins.</summary>
    /// <exception cref="ObjectDisposedException">Result disposal has started.</exception>
    private void VerifyAlive()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }
}
