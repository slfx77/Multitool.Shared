// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Measures the rest pose of a staged GLB against its source for the saved-pose check, when the hierarchy proof
///     leaves a node unproved at rest, and holds the two measured rows.
/// </summary>
/// <remarks>
///     Both sides are posed with no clip playing (<see cref="ScenePoseEvaluator.EvaluateRest" />): the source by the
///     check's source-space evaluator, the saved file by its standard glTF node transforms. Positions are compared by
///     the same pairs, coordinate root and limit as the clips, and normals by the same reader rule
///     (<see cref="ModelGlbSavedPoseNormals" />). A distance or angle beyond its limit is a measurement and is published
///     in a Degraded row; a non-finite position or a pose that compares nothing is a failure to measure and is refused,
///     as for the clips. The scans' clip index is not used for the rest pose and is recorded as zero.
/// </remarks>
internal sealed class ModelGlbSavedRestPose
{
    private readonly SceneVertexDeviationScan _positions;
    private readonly ModelGlbSavedNormalScan _normals;
    private readonly ScenePoseInstance _worstPosition;
    private readonly ScenePoseInstance _worstNormal;
    private readonly double _scale;

    /// <summary>Retains one measured rest pose.</summary>
    private ModelGlbSavedRestPose(SceneVertexDeviationScan positions, ScenePoseInstance worstPosition,
        ModelGlbSavedNormalScan normals, ScenePoseInstance worstNormal, double scale)
    {
        _positions = positions;
        _worstPosition = worstPosition;
        _normals = normals;
        _worstNormal = worstNormal;
        _scale = scale;
    }

    /// <summary>The measured rest position row.</summary>
    internal ModelFidelityRow PositionRow =>
        ModelGlbSavedRestFidelity.MeasuredPosition(_positions, _worstPosition, _scale);

    /// <summary>The measured rest normal row.</summary>
    internal ModelFidelityRow NormalRow => ModelGlbSavedRestFidelity.MeasuredNormal(_normals, _worstNormal);

    /// <summary>The sentences stating each miss for the write result's reason, positions first, or null.</summary>
    internal string? Degradation
    {
        get
        {
            string? text = null;
            if (_positions.ExceedsLimit)
            {
                text = string.Format(CultureInfo.InvariantCulture,
                    "The saved rest pose exceeds {0:0.######} mm at instance {1}, vertex {2}: {3:0.#########} mm. " +
                    "The file is published with a Degraded saved rest-pose row.", _positions.Limit / _scale * 1000,
                    _positions.WorstInstanceIndex, _positions.WorstVertexIndex,
                    _positions.WorstDistance / _scale * 1000);
            }

            if (_normals.ExceedsLimit)
            {
                var sentence = string.Format(CultureInfo.InvariantCulture,
                    "Saved rest normals exceed {0:R} degrees at instance {1}, vertex {2}: {3:0.######} degrees. The " +
                    "file is published with a Degraded saved rest-pose normal row.", _normals.LimitDegrees,
                    _normals.WorstInstanceIndex, _normals.WorstVertexIndex, _normals.WorstDegrees);
                text = text is null ? sentence : text + " " + sentence;
            }

            return text;
        }
    }

    /// <summary>Poses both sides at rest and compares every paired vertex position and normal.</summary>
    /// <param name="source">The check's source-space evaluator.</param>
    /// <param name="sourcePose">A workspace of that evaluator, reused afterwards for the clips.</param>
    /// <param name="saved">The evaluator of the saved file's standard reread.</param>
    /// <param name="savedPose">A workspace of that evaluator, reused afterwards for the clips.</param>
    /// <param name="pairs">Source and saved pose instance indices of every compared draw.</param>
    /// <param name="root">The planned coordinate root that moves source positions into output coordinates.</param>
    /// <param name="normals">The normal transport of the same pairs.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <param name="converted">Scratch for the converted source positions of the largest draw.</param>
    /// <param name="cancellationToken">Cancels posing and the draw traversal.</param>
    /// <returns>The measured rest pose.</returns>
    /// <exception cref="InvalidOperationException">A rest position is not finite, or nothing was compared.</exception>
    internal static ModelGlbSavedRestPose Measure(ScenePoseEvaluator source, ScenePoseWorkspace sourcePose,
        ScenePoseEvaluator saved, ScenePoseWorkspace savedPose, (int Source, int Saved)[] pairs, Matrix4x4 root,
        ModelGlbSavedPoseNormals normals, double scale, Vector3[] converted, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourcePose);
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(savedPose);
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(normals);
        ArgumentNullException.ThrowIfNull(converted);
        source.EvaluateRest(sourcePose, cancellationToken);
        saved.EvaluateRest(savedPose, cancellationToken);
        var positions = new SceneVertexDeviationScan(ModelGlbSavedPoseAcceptance.LimitMetres * scale, scale);
        foreach (var (from, to) in pairs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var world = sourcePose.GetWorldPositions(from).Span;
            var target = converted.AsSpan(0, world.Length);
            for (var vertex = 0; vertex < world.Length; vertex++)
            {
                target[vertex] = Vector3.Transform(world[vertex], root);
            }

            _ = positions.Observe(0, 0, from, target, savedPose.GetWorldPositions(to).Span);
        }

        if (positions.PairCount == 0)
        {
            throw new InvalidOperationException(
                "No vertex of the saved file was compared with its source at rest, so the file is not accepted.");
        }

        if (positions.HasNonFinite)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                "The {0} has a non-finite rest position at instance {1}, vertex {2}.",
                positions.NonFiniteInCandidate ? "saved file" : "source", positions.NonFiniteInstanceIndex,
                positions.NonFiniteVertexIndex));
        }

        var normalScan = new ModelGlbSavedNormalScan(ModelGlbSavedNormalFidelity.LimitDegrees);
        normals.Observe(normalScan, 0, 0, sourcePose, savedPose, cancellationToken);
        var worstPosition = sourcePose.Instances[positions.WorstInstanceIndex];
        var worstNormal = normalScan.HasWorst ? sourcePose.Instances[normalScan.WorstInstanceIndex] : worstPosition;
        return new ModelGlbSavedRestPose(positions, worstPosition, normalScan, worstNormal, scale);
    }
}
