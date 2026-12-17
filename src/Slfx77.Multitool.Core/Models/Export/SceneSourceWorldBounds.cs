// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Composes admitted source-local ranges through the pose evaluator's original world and palette dispatch.</summary>
/// <remarks>
///     Callers supply synchronized stored-source local envelopes and complete native-frame admission.
///     This helper reuses the existing arithmetic envelopes; it does not prove clock domains, local interpolation,
///     complete interior arithmetic definedness or destination error. Original node and palette identities remain
///     unchanged. Input lists must remain stable throughout a call; the source document is never cloned.
/// </remarks>
internal static class SceneSourceWorldBounds
{
    /// <summary>Encloses the complete original-index source forest without recursion or synthesized parent edges.</summary>
    /// <param name="evaluator">The evaluator retaining the already validated immutable source hierarchy and bindings.</param>
    /// <param name="locals">One finite stored-source local matrix envelope per original node.</param>
    /// <param name="frames">The corresponding admitted current Granny 2 frame, or null for ordinary and Granny 1 nodes.</param>
    /// <param name="granny1Overrides">Per-node native world-composition overrides from the selected source tracks.</param>
    /// <param name="token">Cancels each traversal step, composition and final publication.</param>
    /// <returns>Complete source world envelopes in the unchanged node order.</returns>
    /// <exception cref="ArgumentNullException">An input is null.</exception>
    /// <exception cref="ArgumentException">A node-list count differs or a local envelope is null.</exception>
    /// <exception cref="NotSupportedException">The hierarchy budget or an existing finite arithmetic admission fails.</exception>
    /// <exception cref="ArithmeticException">A native endpoint operation or Float32 store is not finite.</exception>
    /// <exception cref="InvalidOperationException">The prepared hierarchy unexpectedly contains a cycle.</exception>
    /// <exception cref="OperationCanceledException">No partial array is published after cancellation.</exception>
    /// <remarks>
    ///     Time and owned space are O(nodes), bounded before node-sized arrays are allocated. Rigid bindings
    ///     use their complete palette composite as the world; validated bindings select their immediate parent joint.
    ///     Ordinary and Granny 1 roots retain their local matrix without an executed identity multiplication.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope[] ComposeWorlds(ScenePoseEvaluator evaluator,
        IReadOnlyList<SceneAffineMatrixEnvelope> locals, IReadOnlyList<SceneGranny2FrameBounds?> frames,
        IReadOnlyList<bool> granny1Overrides, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(locals);
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(granny1Overrides);
        var count = evaluator.Document.Nodes.Count;
        if (locals.Count != count || frames.Count != count || granny1Overrides.Count != count)
        {
            throw new ArgumentException(
                "Source local, frame and composition lists must match the original node count.");
        }

        if (count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException("Source world composition exceeds the hierarchy node budget.");
        }

        var results = new SceneAffineMatrixEnvelope[count];
        var state = new byte[count];
        var stack = new int[count];
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (state[index] == 2)
            {
                continue;
            }

            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (state[cursor] == 1)
                {
                    throw new InvalidOperationException("The prepared source hierarchy contains a parent cycle.");
                }

                state[cursor] = 1;
                stack[depth++] = cursor;
                var parent = evaluator.GetParentIndex(cursor);
                if (parent < 0)
                {
                    break;
                }

                cursor = parent;
            }

            while (depth > 0)
            {
                token.ThrowIfCancellationRequested();
                var current = stack[--depth];
                var node = evaluator.Document.Nodes[current];
                var local = locals[current] ??
                            throw new ArgumentException("A source local matrix envelope is null.", nameof(locals));
                var parent = evaluator.GetParentIndex(current);
                SceneAffineMatrixEnvelope world;
                if (node.RigidSkinBinding is { } rigid)
                {
                    world = ComposeSkin(evaluator.Document.Skins[rigid.SkinIndex], rigid.JointIndex, results, frames,
                        token);
                }
                else
                {
                    world = ComposeNode(local, frames[current], parent < 0 ? null : results[parent],
                        node.WorldComposition == SceneWorldComposition.Granny1Pc53 || granny1Overrides[current], token);
                }

                results[current] = world;
                state[current] = 2;
            }
        }

        token.ThrowIfCancellationRequested();
        return results;
    }

    /// <summary>Encloses one complete source palette entry using the selected joint's current frame policy.</summary>
    /// <param name="skin">The validated original palette and explicit inverse-bind interpretation.</param>
    /// <param name="joint">The ordinal within the palette, not the document node index.</param>
    /// <param name="worlds">Original-index world envelopes; the selected joint must already be composed.</param>
    /// <param name="frames">Matching admitted current native frames, with null for ordinary and Granny 1 joints.</param>
    /// <param name="token">Cancels before composition and publication.</param>
    /// <returns>The direct joint world in identity mode, or the complete inverse-bind composite runtime envelope.</returns>
    /// <exception cref="ArgumentNullException">An input is null.</exception>
    /// <exception cref="ArgumentException">Counts differ, the selected node is outside them, or its world is missing.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The joint ordinal is outside the palette.</exception>
    /// <exception cref="NotSupportedException">The hierarchy budget or existing finite product admission fails.</exception>
    /// <exception cref="ArithmeticException">A native endpoint operation or Float32 store is not finite.</exception>
    /// <exception cref="OperationCanceledException">No partial composite is returned.</exception>
    /// <remarks>
    ///     Costs O(1) time and auxiliary space. Identity mode executes no multiplication. Without a Granny 2
    ///     frame, inverse binds use the ordinary Float32 product even when the joint used Granny 1 world composition.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope ComposeSkin(SceneSkin skin, int joint,
        IReadOnlyList<SceneAffineMatrixEnvelope> worlds, IReadOnlyList<SceneGranny2FrameBounds?> frames,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(worlds);
        ArgumentNullException.ThrowIfNull(frames);
        if (worlds.Count != frames.Count)
        {
            throw new ArgumentException("Source world and frame lists must have matching original node counts.");
        }

        if (worlds.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException("Source palette composition exceeds the hierarchy node budget.");
        }

        if (joint < 0 || joint >= skin.JointNodeIndices.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(joint));
        }

        var node = skin.JointNodeIndices[joint];
        if (node < 0 || node >= worlds.Count)
        {
            throw new ArgumentException("The selected palette joint is outside the source world list.", nameof(worlds));
        }

        var world = worlds[node] ??
                    throw new ArgumentException("The selected source joint world is not composed.", nameof(worlds));
        return ComposeSkin(skin, joint, world, frames[node], token);
    }

    /// <summary>Shares the exact non-rigid world dispatch with selected ancestry queries.</summary>
    internal static SceneAffineMatrixEnvelope ComposeNode(SceneAffineMatrixEnvelope local,
        SceneGranny2FrameBounds? frame, SceneAffineMatrixEnvelope? parent, bool native, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (frame is not null)
        {
            return SceneGranny2TransformBounds.ComposeWorld(frame,
                parent ?? SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
        }

        return parent is null ? local : Product(local, parent, native, token);
    }

    /// <summary>Composes one admitted original joint without manufacturing an unrelated full palette.</summary>
    internal static SceneAffineMatrixEnvelope ComposeSkin(SceneSkin skin, int joint,
        SceneAffineMatrixEnvelope world, SceneGranny2FrameBounds? frame, CancellationToken token)
    {
        var result = world;
        if (skin.BindMode != SceneSkinBindMode.JointLocalIdentity)
        {
            var inverseBind = skin.InverseBindMatrices[joint];
            result = frame is not null
                ? SceneGranny2TransformBounds.ComposeSkinMatrix(inverseBind, world, frame.Components, frame.Precision,
                    token)
                : Product(SceneAffineMatrixEnvelope.FromMatrix(inverseBind), world, false, token);
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Returns the existing product proof's actual runtime image rather than its ideal reference matrix.</summary>
    /// <param name="local">Stored left operand, either a local matrix or an authored inverse bind.</param>
    /// <param name="parent">Stored right operand, either the parent world or selected joint world.</param>
    /// <param name="native">Whether to execute the qualified Granny 1 PC53 world-composition policy.</param>
    /// <param name="token">Cancels before the bounded operation and before returning its result.</param>
    /// <returns>The finite source-runtime envelope from the selected existing arithmetic implementation.</returns>
    private static SceneAffineMatrixEnvelope Product(SceneAffineMatrixEnvelope local,
        SceneAffineMatrixEnvelope parent, bool native, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var left = SceneHierarchyArithmetic.Nodes(local);
        var right = SceneHierarchyArithmetic.Nodes(parent);
        SceneAffineMatrixEnvelope runtime;
        if (native)
        {
            SceneHierarchyArithmetic.NativeProduct(left, right, local, parent, out runtime);
        }
        else
        {
            SceneHierarchyArithmetic.FloatProduct(left, right, local, parent, out runtime);
        }

        token.ThrowIfCancellationRequested();
        return runtime;
    }
}
