using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Two complete pose/normal pairs with one coherent publication and a monotonically increasing revision.</summary>
/// <remarks>
///     Read and evaluate sequentially. Active output references and memory are borrowed until the
///     next successful sample; copy values for historical use. Failure or cancellation leaves the active
///     pair and revision unchanged, including when the inactive pose has already published internally.
///     Each component retains its own local version; use Revision to invalidate renderer sample caches.
/// </remarks>
public sealed class SceneSampleWorkspace
{
    private int _evaluating;
    private SceneSamplePair? _published;
    private SceneSamplePair? _spare;
    private SceneSamplePair _working;

    /// <summary>Owns two preflighted pairs without sampling or publishing either one.</summary>
    /// <param name="owner">The only evaluator admitted by this workspace.</param>
    /// <param name="firstPose">The first private position workspace.</param>
    /// <param name="firstNormals">The normal workspace bound to the first position workspace.</param>
    /// <param name="secondPose">The second private position workspace with the same source domain.</param>
    /// <param name="secondNormals">The normal workspace bound to the second position workspace.</param>
    /// <param name="bufferByteCount">Checked payload sum across all four component workspaces.</param>
    internal SceneSampleWorkspace(SceneSampleEvaluator owner, ScenePoseWorkspace firstPose,
        SceneNormalWorkspace firstNormals, ScenePoseWorkspace secondPose, SceneNormalWorkspace secondNormals,
        long bufferByteCount)
    {
        Owner = owner;
        SceneIndex = firstPose.SceneIndex;
        BufferByteCount = bufferByteCount;
        _working = new SceneSamplePair(firstPose, firstNormals);
        _spare = new SceneSamplePair(secondPose, secondNormals);
    }

    /// <summary>Gets the exact immutable source retained by the sample evaluator.</summary>
    public ModelDocument Document => Owner.Document;

    /// <summary>Gets the exact selected source scene shared by both pairs.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets all four component payload counts, retaining their documented header and borrowed-storage exclusions.</summary>
    public long BufferByteCount { get; }

    /// <summary>Gets whether a complete pair has been published.</summary>
    public bool HasSample => _published is not null;

    /// <summary>Gets the successful joint-publication count, independent of the recycled pairs' local versions.</summary>
    public long Revision => _published?.Revision ?? 0;

    /// <summary>Gets the active position workspace, which cannot be resampled through an external evaluator.</summary>
    /// <exception cref="InvalidOperationException">No complete sample has been published.</exception>
    public ScenePoseWorkspace Pose => RequirePublished().Pose;

    /// <summary>Gets the active normal workspace, coherently bound to the active pose and its current version.</summary>
    /// <exception cref="InvalidOperationException">No complete sample has been published.</exception>
    public SceneNormalWorkspace Normals => RequirePublished().Normals;

    /// <summary>Gets the normal condition policy retained by both pairs.</summary>
    public double MinimumReciprocalCondition => Owner.MinimumReciprocalCondition;

    /// <summary>Gets the exact sample evaluator required for every write operation.</summary>
    internal SceneSampleEvaluator Owner { get; }

    /// <summary>Reserves the inactive pair while rejecting concurrent and reentrant writers.</summary>
    /// <returns>The private pair that can be modified without changing active output.</returns>
    /// <exception cref="InvalidOperationException">Another sample evaluation is already active.</exception>
    internal SceneSamplePair BeginEvaluation()
    {
        if (Interlocked.CompareExchange(ref _evaluating, 1, 0) != 0)
        {
            throw new InvalidOperationException("A sample workspace cannot be evaluated concurrently or reentrantly.");
        }

        return _working;
    }

    /// <summary>Publishes both completed components through one pair reference after checking revision overflow.</summary>
    /// <exception cref="OverflowException">The joint publication ordinal cannot be increased.</exception>
    internal void Publish()
    {
        _working.Revision = checked(Revision + 1);
        var previous = _published ?? _spare!;
        _published = _working;
        _working = previous;
        _spare = null;
    }

    /// <summary>Releases admission after success, cancellation or failure.</summary>
    internal void EndEvaluation()
    {
        Volatile.Write(ref _evaluating, 0);
    }

    /// <summary>Rejects output access before the first complete sample.</summary>
    /// <returns>The active coherent pair for the serialized caller.</returns>
    /// <exception cref="InvalidOperationException">No complete pair has been published.</exception>
    private SceneSamplePair RequirePublished()
    {
        return _published ?? throw new InvalidOperationException("No complete scene sample has been published.");
    }
}
