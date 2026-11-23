// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compares original four-slot normals with the same slots executed by the Blender normal graph.</summary>
internal static class BlendSkinNormalComparison
{
    /// <summary>Compares one original vertex in the caller's paired source and destination palette window.</summary>
    internal static SceneStoredNormalPairError Enclose(ScenePrimitive primitive, int vertexIndex,
        IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette, BlendArmatureDestinationPalette palette,
        SceneAffineMatrixEnvelope sourceOutput, SceneAffineMatrixEnvelope destinationOutput, CancellationToken token)
    {
        if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.SkinInfluences is not { } influences ||
            influences.InfluencesPerVertex != 4 || influences.Granny2FourWeightBytes is not { } bytes ||
            primitive.MorphTargets.Any(static morph => morph.NormalDeltas is not null))
        {
            throw new NotSupportedException(
                "Complete native normal comparison requires original four-byte Vertex-normal inputs without morph normals.");
        }

        token.ThrowIfCancellationRequested();
        Span<int> joints = stackalloc int[4];
        Span<byte> originalBytes = stackalloc byte[4];
        Span<float> originalWeights = stackalloc float[4];
        for (var slot = 0; slot < 4; slot++)
        {
            var index = vertexIndex * 4 + slot;
            joints[slot] = influences.JointIndices[index];
            originalBytes[slot] = bytes[index];
            originalWeights[slot] = influences.Weights[index];
        }

        var normal = primitive.Vertices[vertexIndex].Normal;
        Span<B> original = stackalloc B[3];
        Span<B> raw = stackalloc B[3];
        Span<B> stored = stackalloc B[3];
        SceneGranny2SkinBounds.TransformDirectionDefined(normal, joints, originalBytes,
            sourcePalette, original, token);
        BlendSkinNormalDestinationBounds.Enclose(normal, joints, originalWeights, palette, raw, stored, token);
        return SceneDirectionTransportCertificate.EncloseStoredNormalPair(original.ToArray(), stored.ToArray(),
            sourceOutput, destinationOutput, token);
    }

    /// <summary>
    ///     Retains the actual upper block for ideal normal conversion without altering or inverting runtime matrix
    ///     storage.
    /// </summary>
    /// <param name="matrix">The actual mesh world including the executed conversion root.</param>
    /// <returns>An affine carrier of only the nine direction-map lanes; translation and homogeneous terms are not consumed.</returns>
    internal static SceneAffineMatrixEnvelope DirectionMap(BlendMatrixEnvelope matrix)
    {
        var lanes = new B[16];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                lanes[row * 4 + column] = matrix.Components[row * 4 + column];
            }
        }

        lanes[15] = B.Exact(1);
        return new SceneAffineMatrixEnvelope(lanes);
    }
}
