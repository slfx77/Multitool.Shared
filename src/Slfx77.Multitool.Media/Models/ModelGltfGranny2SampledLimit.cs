// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Holds what the sampled refinement of Granny 2 tracks is held to: the saved-pose limit in source units and the
///     rest reach of each animated node.
/// </summary>
/// <remarks>
///     <para>
///         The saved-pose check measures output-coordinate units and allows 0.5 mm times the export scale. Output
///         units are source units times the planned coordinate factor, which carries both the source unit and the
///         export scale, so the limit in source units is that allowance divided by the factor.
///     </para>
///     <para>
///         The reach of a node is the largest distance from its rest world origin to a drawn rest world vertex of
///         the default scene, in source units. It is measured once, on the first request, with the source-space
///         evaluator the saved-pose check poses and over the draws the writer emits. When no vertex is posed (no
///         evaluator, nothing drawn, or a rest pose the evaluator cannot hold or that is not finite), the reach is one
///         source unit and is reported as not measured.
///     </para>
/// </remarks>
internal sealed class ModelGltfGranny2SampledLimit
{
    /// <summary>The refusal of a track that needs refinement when the limit has no value in source units.</summary>
    internal const string UnavailableReason =
        "A Granny 2 track without an exact TRS form cannot be refined to the saved-pose limit, because the " +
        "coordinate factor has no positive finite Float32 value.";

    private readonly ScenePoseEvaluator? _comparison;
    private readonly ModelGltfDrawPlan? _draw;
    private readonly Dictionary<int, double> _reach = new();
    private Vector3[]? _origins;
    private Vector3[]? _vertices;

    /// <summary>Retains the limit and the evaluator whose rest pose gives the reach.</summary>
    /// <param name="sourceUnits">The saved-pose limit in source units, or null when it has no value.</param>
    /// <param name="comparison">
    ///     The source-space evaluator of the saved-pose check, or null when no reach can be measured.
    /// </param>
    /// <param name="draw">The planned draw selection; required with an evaluator.</param>
    /// <exception cref="ArgumentOutOfRangeException">The limit is not finite and positive.</exception>
    /// <exception cref="ArgumentNullException">An evaluator is given without its draw selection.</exception>
    internal ModelGltfGranny2SampledLimit(double? sourceUnits, ScenePoseEvaluator? comparison,
        ModelGltfDrawPlan? draw)
    {
        if (sourceUnits is { } value && (!double.IsFinite(value) || value <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceUnits), "The limit must be finite and positive.");
        }

        if (comparison is not null)
        {
            ArgumentNullException.ThrowIfNull(draw);
        }

        SourceUnits = sourceUnits;
        _comparison = comparison;
        _draw = draw;
    }

    /// <summary>The saved-pose limit in source units, or null when the coordinate factor has no value.</summary>
    internal double? SourceUnits { get; }

    /// <summary>Plans the limit and the reach evaluator from the coordinate plan and the saved-pose selection.</summary>
    /// <param name="coordinates">The coordinate plan, whose rounded factor maps source units to output units.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <param name="selection">The saved-pose selection, whose evaluator poses the source at rest.</param>
    /// <param name="draw">The planned draw selection.</param>
    /// <returns>The limit, with no rest pose evaluated yet.</returns>
    internal static ModelGltfGranny2SampledLimit Plan(ModelGltfCoordinateResult coordinates, double scale,
        ModelGlbSavedPoseSelection selection, ModelGltfDrawPlan draw)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(draw);
        double? limit = coordinates.RoundedFactor is { } factor
            ? ModelGlbSavedPoseAcceptance.LimitMetres * scale / factor
            : null;
        if (limit is { } value && (!double.IsFinite(value) || value <= 0))
        {
            limit = null;
        }

        return new ModelGltfGranny2SampledLimit(limit, selection.Source, draw);
    }

    /// <summary>Returns the rest reach of one node, measuring the rest pose on the first request.</summary>
    /// <param name="node">The original node index.</param>
    /// <param name="token">Cancels the rest evaluation and the distance scan.</param>
    /// <returns>The reach in source units, or null when it is not measured and one source unit is used.</returns>
    internal double? Reach(int node, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_reach.TryGetValue(node, out var known))
        {
            return known;
        }

        Measure(token);
        if (_vertices!.Length == 0 || (uint)node >= (uint)_origins!.Length)
        {
            return null;
        }

        var origin = _origins[node];
        double reach = 0;
        foreach (var vertex in _vertices)
        {
            token.ThrowIfCancellationRequested();
            double x = (double)vertex.X - origin.X, y = (double)vertex.Y - origin.Y, z = (double)vertex.Z - origin.Z;
            reach = Math.Max(reach, Math.Sqrt(x * x + y * y + z * z));
        }

        _reach.Add(node, reach);
        return reach;
    }

    /// <summary>Evaluates the comparison source at rest once and keeps its node origins and emitted vertices.</summary>
    /// <param name="token">Cancels the evaluation and the copies.</param>
    private void Measure(CancellationToken token)
    {
        if (_vertices is not null)
        {
            return;
        }

        _origins = [];
        _vertices = [];
        if (_comparison is null)
        {
            return;
        }

        ScenePoseWorkspace pose;
        try
        {
            pose = _comparison.CreateWorkspace(_comparison.Document.DefaultSceneIndex, token);
            _comparison.EvaluateRest(pose, token);
        }
        catch (ArithmeticException)
        {
            return;
        }
        catch (NotSupportedException)
        {
            // A rest pose the evaluator cannot hold leaves the reach unmeasured; the saved-pose check reports it.
            return;
        }

        var vertices = new List<Vector3>();
        for (var index = 0; index < pose.Instances.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var instance = pose.Instances[index];
            if (!IsEmitted(instance))
            {
                continue;
            }

            foreach (var position in pose.GetWorldPositions(index).Span)
            {
                if (float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z))
                {
                    vertices.Add(position);
                }
            }
        }

        var worlds = pose.WorldMatrices.Span;
        var origins = new Vector3[worlds.Length];
        for (var node = 0; node < origins.Length; node++)
        {
            origins[node] = worlds[node].Translation;
        }

        _origins = origins;
        _vertices = vertices.ToArray();
    }

    /// <summary>Whether the writer emits a posed draw, as the saved-pose check pairs it.</summary>
    /// <param name="instance">One draw of the comparison's default scene.</param>
    /// <returns>True when the node's mesh and the primitive are written.</returns>
    private bool IsEmitted(ScenePoseInstance instance)
    {
        var draw = _draw!;
        if ((uint)instance.NodeIndex >= (uint)draw.NodeMeshIndices.Count ||
            draw.NodeMeshIndices[instance.NodeIndex] is null ||
            (uint)instance.MeshIndex >= (uint)draw.KeptPrimitiveIndices.Count)
        {
            return false;
        }

        foreach (var kept in draw.KeptPrimitiveIndices[instance.MeshIndex])
        {
            if (kept == instance.PrimitiveIndex)
            {
                return true;
            }
        }

        return false;
    }
}
