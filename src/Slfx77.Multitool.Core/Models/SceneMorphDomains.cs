using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Completes trailing omissions after an adapter has established one mesh-wide morph ordinal domain.</summary>
public static class SceneMorphDomains
{
    /// <summary>Appends zero position targets until every primitive carries the largest authored target count.</summary>
    /// <param name="mesh">The immutable source mesh whose target ordinals already share one identity domain.</param>
    /// <param name="cancellationToken">Cancellation checked between primitives, targets and every 1024 generated deltas.</param>
    /// <returns>The original mesh when counts already agree; otherwise a mesh preserving all authored data and order.</returns>
    /// <remarks>
    ///     Calling this method asserts that existing target ordinal N has the same identity on every primitive
    ///     that contains it. Only missing trailing targets are completed; sparse or reordered source identities
    ///     must first be resolved by the adapter. Labels are not identity: each appended target uses the label
    ///     from the first primitive containing that ordinal, while authored labels remain untouched.
    ///     Added targets contain one zero POSITION delta per vertex and no normal or tangent channel.
    ///     Authored targets, including malformed delta domains, are retained for <see cref="SceneValidation.Validate" />
    ///     to check after adaptation. Geometry and owned attribute buffers are shared without mutation.
    ///     Work and added storage are O(P + T + R + Z + W + E), where P is the primitive count, T the largest
    ///     target count, R the completed target-list entries on changed primitives, Z the required zero deltas,
    ///     W the mesh weight count, and E its extras JSON length. Weight and extras snapshots are retained by
    ///     the new mesh; zero deltas are streamed directly into each target without whole-mesh temporary buffers.
    ///     Equal-count meshes take O(P) work and constant added storage.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The mesh is null.</exception>
    /// <exception cref="OperationCanceledException">Completion is canceled without changing the source mesh.</exception>
    public static SceneMesh CompleteTrailingTargets(SceneMesh mesh, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        cancellationToken.ThrowIfCancellationRequested();
        var maximum = 0;
        var minimum = int.MaxValue;
        foreach (var primitive in mesh.Primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = primitive.MorphTargets.Count;
            maximum = Math.Max(maximum, count);
            minimum = Math.Min(minimum, count);
        }

        if (maximum == 0 || minimum == maximum)
        {
            return mesh;
        }

        var names = new string[maximum];
        var namedCount = 0;
        foreach (var primitive in mesh.Primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            while (namedCount < primitive.MorphTargets.Count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                names[namedCount] = primitive.MorphTargets[namedCount].Name;
                namedCount++;
            }
        }

        var completed = new SceneMesh(mesh.Name, CompletePrimitives(mesh, names, cancellationToken),
            mesh.ExtrasJson, mesh.MorphWeights);
        cancellationToken.ThrowIfCancellationRequested();
        return completed;
    }

    /// <summary>Reuses complete primitives and shares owned geometry when replacing a shorter target list.</summary>
    /// <param name="mesh">The source primitive domain.</param>
    /// <param name="names">First-authored labels for the complete ordinal domain.</param>
    /// <param name="cancellationToken">Cancellation checked before each primitive.</param>
    /// <returns>The exact primitive order with only shorter target lists replaced.</returns>
    private static IEnumerable<ScenePrimitive> CompletePrimitives(SceneMesh mesh, string[] names,
        CancellationToken cancellationToken)
    {
        foreach (var primitive in mesh.Primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return primitive.MorphTargets.Count == names.Length
                ? primitive
                : primitive.WithMorphTargets(CompleteTargets(primitive, names, cancellationToken));
        }
    }

    /// <summary>Retains existing target objects and appends only the absent trailing ordinals.</summary>
    /// <param name="primitive">The source vertex and authored target domains.</param>
    /// <param name="names">Labels for the complete ordinal domain.</param>
    /// <param name="cancellationToken">Cancellation checked before each target.</param>
    /// <returns>Authored targets followed by position-only zero targets.</returns>
    private static IEnumerable<SceneMorphTarget> CompleteTargets(ScenePrimitive primitive, string[] names,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < names.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return index < primitive.MorphTargets.Count
                ? primitive.MorphTargets[index]
                : new SceneMorphTarget(names[index], ZeroDeltas(primitive.Vertices.Count, cancellationToken));
        }
    }

    /// <summary>Streams the required zero domain into the target's owned snapshot with bounded cancellation intervals.</summary>
    /// <param name="count">The primitive's exact vertex count.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 deltas and at completion.</param>
    /// <returns>Exactly one zero position delta per vertex.</returns>
    private static IEnumerable<Vector3> ZeroDeltas(int count, CancellationToken cancellationToken)
    {
        for (var index = 0; index < count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            yield return Vector3.Zero;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }
}
