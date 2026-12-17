// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Finds rigid instances for which no reflection-specific shading qualification is needed.</summary>
internal static class BlendReflectedNormalQualification
{
    /// <summary>Proves nonreflecting final transforms, leaving deformation and unresolved source conversion explicit.</summary>
    /// <param name="document">The structurally validated source document.</param>
    /// <param name="outputRoot">The exact conversion parent computed by Blender admission.</param>
    /// <param name="token">Cancels hierarchy and curve traversal.</param>
    /// <returns>True per node only when its final transform stays positive across rest and every clip.</returns>
    /// <remarks>
    ///     This is not a normal-storage or lighting certificate. The Blender root currently does not apply
    ///     the reflection needed by a declared left-handed source basis; its independent conversion loss means
    ///     that a positive emitted determinant cannot qualify source reflection behavior in that case.
    /// </remarks>
    internal static bool[] Evaluate(ModelDocument document, Matrix4x4 outputRoot, CancellationToken token)
    {
        var result = new bool[document.Nodes.Count];
        token.ThrowIfCancellationRequested();
        if (document.SourceBasis?.Handedness == SceneHandedness.LeftHanded)
        {
            return result;
        }

        var orientation = SceneTransformOrientation.Evaluate(document, outputRoot, token);
        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            result[index] = orientation[index] > 0 && document.Nodes[index].SkinIndex is null;
        }

        return result;
    }

    /// <summary>Requires a proven rigid instance and no morph deformation that could reverse a triangle.</summary>
    /// <param name="positiveInstance">The whole-hierarchy, whole-clip transform proof for this placement.</param>
    /// <param name="primitive">The exact primitive whose normal row is being classified.</param>
    /// <returns>True when reflection-specific shading loss is inapplicable, without qualifying ordinary shading.</returns>
    internal static bool Applies(bool positiveInstance, ScenePrimitive primitive)
    {
        return positiveInstance && primitive.MorphTargets.Count == 0;
    }
}
