using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Publishes absolute scene positions and their corresponding normal results as one complete sample.</summary>
/// <remarks>
///     The owned evaluators are private so exposed result workspaces cannot be resampled independently.
///     Use each workspace sequentially, including all reads. Interpolation and layer blending belong
///     to the pose evaluator; this owner adds coherent normal publication without looping or rendering.
/// </remarks>
public sealed class SceneSampleEvaluator
{
    /// <summary>The default combined payload limit for both complete pose/normal pairs: 512 MiB.</summary>
    public const long DefaultMaxBufferBytes = 512L * 1024 * 1024;

    private readonly SceneNormalEvaluator _normals;
    private readonly ScenePoseEvaluator _poses;

    /// <summary>Validates the retained document and prepares private evaluators with an explicit normal policy.</summary>
    /// <param name="document">Owned immutable source with exact node, scene, primitive and clip indices.</param>
    /// <param name="minimumReciprocalCondition">Normal evaluator admission threshold, finite in [0,1).</param>
    /// <param name="cancellationToken">Cancellation observed during source validation and preparation.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The normal condition threshold is invalid.</exception>
    /// <exception cref="InvalidDataException">The source fails scene validation.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public SceneSampleEvaluator(ModelDocument document,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
        : this(document, minimumReciprocalCondition, false, false, cancellationToken)
    {
    }

    /// <summary>Shares normal preparation while selecting the explicit numerical pose interpretation.</summary>
    /// <param name="document">The exact retained source document.</param>
    /// <param name="minimumReciprocalCondition">The unchanged normal condition policy.</param>
    /// <param name="useSourceCoordinates">Whether only source units and basis remain uninterpreted.</param>
    /// <param name="retainSourceMaterials">Whether material interpretation alone remains with a separate consumer.</param>
    /// <param name="cancellationToken">Cancels validation and preparation.</param>
    /// <param name="retainSourceGeometry">Whether source geometry remains structurally validated auxiliary data.</param>
    private SceneSampleEvaluator(ModelDocument document, double minimumReciprocalCondition,
        bool useSourceCoordinates, bool retainSourceMaterials, CancellationToken cancellationToken,
        bool retainSourceGeometry = false)
    {
        _normals = new SceneNormalEvaluator(document, minimumReciprocalCondition, cancellationToken);
        if (retainSourceGeometry)
        {
            _poses = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, useSourceCoordinates,
                cancellationToken);
        }
        else if (useSourceCoordinates)
        {
            _poses = ScenePoseEvaluator.CreateInSourceCoordinates(document, retainSourceMaterials, cancellationToken);
        }
        else if (retainSourceMaterials)
        {
            _poses = ScenePoseEvaluator.CreateRetainingSourceMaterials(document, cancellationToken);
        }
        else
        {
            _poses = new ScenePoseEvaluator(document, cancellationToken);
        }
    }

    /// <summary>Gets the exact retained immutable source document.</summary>
    public ModelDocument Document => _poses.Document;

    /// <summary>Gets the explicit normal condition policy retained by every sample workspace.</summary>
    public double MinimumReciprocalCondition => _normals.MinimumReciprocalCondition;

    /// <summary>Prepares ordinary positions and normals while retaining structurally valid source materials.</summary>
    /// <param name="document">The immutable source retained by identity, including its material declarations.</param>
    /// <param name="minimumReciprocalCondition">Normal evaluator admission threshold, finite in [0,1).</param>
    /// <param name="cancellationToken">Cancels validation and preparation.</param>
    /// <returns>An evaluator whose material interpretation remains with a separate rendering or export consumer.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The normal condition threshold is invalid.</exception>
    /// <exception cref="InvalidDataException">Material structure or an ordinary pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     The caller must separately admit material preparation and renderer support. No property-animation track
    ///     is required; ordinary coordinates, skin and morph guards, normal policy and paired publication are unchanged.
    /// </remarks>
    public static SceneSampleEvaluator CreateRetainingSourceMaterials(ModelDocument document,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        return new SceneSampleEvaluator(document, minimumReciprocalCondition, false, true, cancellationToken);
    }

    /// <summary>Prepares coherent ordinary samples while retaining auxiliary source geometry and source materials.</summary>
    /// <param name="document">The exact immutable source, including ordered attribute, point and face declarations.</param>
    /// <param name="useSourceCoordinates">Whether only unit and basis interpretation remains caller-owned.</param>
    /// <param name="minimumReciprocalCondition">Normal evaluator admission threshold, finite in [0,1).</param>
    /// <param name="cancellationToken">Cancels structural validation and paired evaluator preparation.</param>
    /// <returns>An evaluator retaining the original document and auxiliary declarations by identity.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The normal condition threshold is invalid.</exception>
    /// <exception cref="InvalidDataException">A source declaration or ordinary numerical pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     No attribute conversion, topology lowering or face-corner-to-triangle mapping occurs. Material preparation,
    ///     shaders, rendering and export require separate admission. Existing color, normal, index, relative-morph,
    ///     skin and joint-bind checks, numerical sampling, budgets and paired publication remain unchanged.
    /// </remarks>
    public static SceneSampleEvaluator CreateRetainingSourceGeometry(ModelDocument document,
        bool useSourceCoordinates = false,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        return new SceneSampleEvaluator(document, minimumReciprocalCondition, useSourceCoordinates, true,
            cancellationToken, true);
    }

    /// <summary>Prepares coherent positions and normals in the exact document's uninterpreted source coordinates.</summary>
    /// <param name="source">The original immutable document retained by identity, including units and basis metadata.</param>
    /// <param name="minimumReciprocalCondition">Normal evaluator admission threshold, finite in [0,1).</param>
    /// <param name="cancellationToken">Cancellation observed during source validation and preparation.</param>
    /// <returns>An evaluator publishing complete position/normal pairs without coordinate conversion.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The normal condition threshold is invalid.</exception>
    /// <exception cref="InvalidDataException">A non-coordinate pose domain is invalid or unsupported.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     This uses <see cref="ScenePoseEvaluator.CreateInSourceCoordinates(ModelDocument, CancellationToken)" />
    ///     without cloning or normalizing the source.
    ///     Ordinary material and skin admission remain intact; rendering and export retain their separate capability
    ///     checks. The caller supplies camera and query values in the same source coordinates.
    ///     Normal policy, paired publication, workspace authority and budgets are unchanged.
    /// </remarks>
    public static SceneSampleEvaluator CreateInSourceCoordinates(ModelDocument source,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        return CreateInSourceCoordinates(source, false, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Prepares source-coordinate positions and normals with explicit source-material retention.</summary>
    /// <param name="source">The immutable source retained by identity without coordinate conversion.</param>
    /// <param name="retainSourceMaterials">Whether material interpretation is deferred after structural validation.</param>
    /// <param name="minimumReciprocalCondition">Normal evaluator admission threshold, finite in [0,1).</param>
    /// <param name="cancellationToken">Cancels validation and preparation.</param>
    /// <returns>An evaluator preserving the same pose and normal policies with explicit material admission.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The normal condition threshold is invalid.</exception>
    /// <exception cref="InvalidDataException">Material structure or another ordinary pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     Retention requires no property-animation track and does not establish rendering support. The caller must
    ///     separately admit materials and use matching source coordinates. Ordinary skin and relative-morph guards,
    ///     normal policy, workspace budgets and paired publication remain unchanged.
    /// </remarks>
    public static SceneSampleEvaluator CreateInSourceCoordinates(ModelDocument source, bool retainSourceMaterials,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        return new SceneSampleEvaluator(source, minimumReciprocalCondition, true, retainSourceMaterials,
            cancellationToken);
    }

    /// <summary>Creates two unpopulated complete sample pairs within the default combined payload budget.</summary>
    /// <param name="sceneIndex">Exact source scene selecting the draw-instance domain.</param>
    /// <param name="cancellationToken">Cancellation checked during each component's preflight and allocation.</param>
    /// <returns>A workspace requiring a successful rest or clip evaluation before accessing its active pair.</returns>
    public SceneSampleWorkspace CreateWorkspace(int sceneIndex, CancellationToken cancellationToken = default)
    {
        return CreateWorkspace(sceneIndex, DefaultMaxBufferBytes, cancellationToken);
    }

    /// <summary>Reserves half the total budget for each identical pair and bounds every component before allocation.</summary>
    /// <param name="sceneIndex">Exact source scene; the position evaluator still retains the complete source forest.</param>
    /// <param name="maxBufferBytes">
    ///     Nonnegative combined limit for both pose and normal pairs; existing component exclusions
    ///     apply.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked before, between and after component allocations.</param>
    /// <param name="maximumAnimationLayers">Optional simultaneous-layer capacity; null uses the source clip count.</param>
    /// <returns>A workspace reporting the sum of all four component payloads.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scene index or total budget is invalid.</exception>
    /// <exception cref="InvalidOperationException">The complete paired payload exceeds the budget.</exception>
    /// <exception cref="OverflowException">A component payload is not representable.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     Each component preflights its own domain before allocating. The first pair establishes exact
    ///     payload counts within half the budget; those exact counts bound the second pair. No sampled data is
    ///     published during allocation. Numeric pose payload excludes headers; normal payload includes its
    ///     masks, diagnostic arrays and reference slots, but excludes headers and borrowed source storage.
    /// </remarks>
    [SuppressMessage("Design", "CA1068:CancellationToken parameters must come last",
        Justification =
            "The published positional order is retained for existing callers; the optional layer capacity follows the token.")]
    public SceneSampleWorkspace CreateWorkspace(int sceneIndex, long maxBufferBytes,
        CancellationToken cancellationToken = default, int? maximumAnimationLayers = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBufferBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var pairBudget = maxBufferBytes / 2;
        var firstPose = _poses.CreateWorkspace(sceneIndex, pairBudget, cancellationToken, maximumAnimationLayers);
        var firstNormals =
            _normals.CreateWorkspace(firstPose, pairBudget - firstPose.BufferByteCount, cancellationToken);
        var bytes = checked(2 * checked(firstPose.BufferByteCount + firstNormals.BufferByteCount));
        cancellationToken.ThrowIfCancellationRequested();
        var secondPose = _poses.CreateWorkspace(sceneIndex, firstPose.BufferByteCount, cancellationToken,
            maximumAnimationLayers);
        var secondNormals = _normals.CreateWorkspace(secondPose, firstNormals.BufferByteCount, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSampleWorkspace(this, firstPose, firstNormals, secondPose, secondNormals, bytes);
    }

    /// <summary>Stages an authored rest pose and its complete normal result before publishing one revision.</summary>
    /// <param name="workspace">Workspace created by this exact sample evaluator.</param>
    /// <param name="cancellationToken">Cancellation checked throughout both evaluations and before joint publication.</param>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="InvalidOperationException">A concurrent or reentrant evaluation is active.</exception>
    /// <exception cref="ArithmeticException">Position composition or deformation is non-finite.</exception>
    /// <exception cref="OverflowException">A component version or the sample revision is exhausted.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the active pair is unchanged.</exception>
    public void EvaluateRest(SceneSampleWorkspace workspace, CancellationToken cancellationToken = default)
    {
        Evaluate(workspace, null, 0, 0, cancellationToken);
    }

    /// <summary>Stages one exact clip at an absolute time without looping or authored-duration clamping.</summary>
    /// <param name="workspace">Workspace created by this exact sample evaluator.</param>
    /// <param name="clipIndex">Original source animation index, independent of its display name.</param>
    /// <param name="absoluteSeconds">Finite nonnegative absolute time interpreted by the existing source channel policies.</param>
    /// <param name="cancellationToken">Cancellation checked throughout both evaluations and before joint publication.</param>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or time is invalid.</exception>
    /// <exception cref="InvalidOperationException">A concurrent or reentrant evaluation is active.</exception>
    /// <exception cref="ArithmeticException">Position sampling or deformation produces an undefined numeric result.</exception>
    /// <exception cref="OverflowException">A component version or the sample revision is exhausted.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the active pair is unchanged.</exception>
    public void EvaluateClip(SceneSampleWorkspace workspace, int clipIndex, float absoluteSeconds,
        CancellationToken cancellationToken = default)
    {
        EvaluateClip(workspace, clipIndex, absoluteSeconds, absoluteSeconds, cancellationToken);
    }

    /// <summary>Publishes clip-local geometry, its normals and an independent presentation clock as one complete sample.</summary>
    /// <param name="workspace">Workspace created by this exact sample evaluator.</param>
    /// <param name="clipIndex">Original source animation index, independent of its display name.</param>
    /// <param name="absoluteSeconds">Finite nonnegative clip-local time interpreted by existing channel policies.</param>
    /// <param name="presentationSeconds">Finite nonnegative presentation time retained without looping or clamping.</param>
    /// <param name="cancellationToken">Cancellation checked throughout both evaluations and before joint publication.</param>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or either time is invalid.</exception>
    /// <exception cref="InvalidOperationException">A concurrent or reentrant evaluation is active.</exception>
    /// <exception cref="ArithmeticException">Position sampling or deformation produces an undefined numeric result.</exception>
    /// <exception cref="OverflowException">A component version or the sample revision is exhausted.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the active pair and both times remain unchanged.</exception>
    public void EvaluateClip(SceneSampleWorkspace workspace, int clipIndex, float absoluteSeconds,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        if ((uint)clipIndex >= (uint)Document.Animations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(clipIndex));
        }

        if (!float.IsFinite(absoluteSeconds) || absoluteSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteSeconds));
        }

        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        }

        Evaluate(workspace, clipIndex, absoluteSeconds, presentationSeconds, cancellationToken);
    }

    /// <summary>Publishes independently timed weighted clips and their corresponding normals as one sample.</summary>
    /// <param name="workspace">Workspace created by this exact evaluator.</param>
    /// <param name="layers">Ordered clip samples, borrowed for this call; do not mutate them while sampling.</param>
    /// <param name="presentationSeconds">Finite nonnegative effect time, independent of clip-local times.</param>
    /// <param name="cancellationToken">Cancellation shared by pose, normal and publication stages.</param>
    /// <exception cref="ArgumentException">The workspace or a layer is invalid.</exception>
    /// <exception cref="InvalidOperationException">The workspace is busy or its layer capacity is exceeded.</exception>
    /// <exception cref="ArithmeticException">Sampling or deformation produces an undefined numeric result.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the active pair remains unchanged.</exception>
    public void EvaluateLayers(SceneSampleWorkspace workspace, IReadOnlyList<SceneAnimationLayer> layers,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        }

        Evaluate(workspace, null, 0, presentationSeconds, cancellationToken, layers);
    }

    /// <summary>Fills the inactive pair under one admission guard and publishes only after all fallible work succeeds.</summary>
    /// <param name="workspace">Exact owner-bound destination.</param>
    /// <param name="clipIndex">An already validated clip index or null for rest.</param>
    /// <param name="seconds">An already validated absolute time or zero for rest.</param>
    /// <param name="presentationSeconds">The already validated presentation time or zero for rest.</param>
    /// <param name="cancellationToken">Cancellation shared by both stages and the final publication check.</param>
    /// <param name="layers">Optional independently timed blend; null selects the existing rest/single-clip path.</param>
    private void Evaluate(SceneSampleWorkspace workspace, int? clipIndex, float seconds, double presentationSeconds,
        CancellationToken cancellationToken, IReadOnlyList<SceneAnimationLayer>? layers = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (!ReferenceEquals(workspace.Owner, this))
        {
            throw new ArgumentException("Sampling requires the exact workspace evaluator.", nameof(workspace));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var working = workspace.BeginEvaluation();
        try
        {
            if (layers is not null)
            {
                _poses.EvaluateLayers(working.Pose, layers, presentationSeconds, cancellationToken);
            }
            else if (clipIndex is { } index)
            {
                _poses.EvaluateClip(working.Pose, index, seconds, presentationSeconds, cancellationToken);
            }
            else
            {
                _poses.EvaluateRest(working.Pose, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            _normals.Evaluate(working.Pose, working.Normals, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            workspace.Publish();
        }
        finally
        {
            workspace.EndEvaluation();
        }
    }
}
