// SPDX-License-Identifier: 0BSD

using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks reusable numeric curves against their exact animation targets and competing drivers.</summary>
internal static class SceneCurveTrackValidation
{
    /// <summary>Validates typed targets without sampling curves or guessing missing source channels.</summary>
    /// <param name="document">The document with validated node, mesh and material domains.</param>
    /// <param name="animation">The clip whose new collections are being validated.</param>
    /// <param name="targetCounts">The complete morph target count of each mesh.</param>
    /// <param name="morphNodes">Nodes already driven by complete vector morph channels.</param>
    /// <param name="components">Existing component targets; Euler rotations add their exact rotation targets.</param>
    /// <param name="drivenNodes">Existing driven nodes; Euler rotations add nodes for matrix conflict detection.</param>
    /// <param name="cancellationToken">Cancellation observed throughout track and curve validation.</param>
    internal static void Validate(ModelDocument document, SceneAnimation animation, int[] targetCounts,
        HashSet<int> morphNodes, HashSet<(int Node, SceneTransformProperty Property)> components,
        HashSet<int> drivenNodes, CancellationToken cancellationToken)
    {
        foreach (var track in animation.EulerRotationTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireIndex(track.NodeIndex, document.Nodes.Count, "Euler animation node");
            if (track.Order != SceneEulerOrder.Xyz)
            {
                Fail("Unknown Euler composition order.");
            }

            if (!components.Add((track.NodeIndex, SceneTransformProperty.Rotation)))
            {
                Fail("A clip cannot repeat a node's rotation driver, including Euler and quaternion channels.");
            }

            if (!SceneComponentBase.Has(document.Nodes[track.NodeIndex]))
            {
                Fail("Euler channels require explicit authored base components; matrix decomposition is not implicit.");
            }

            var signed = animation.Clock is not null || track.Clock is not null;
            ValidateCurve(track.X, 1, signed, cancellationToken);
            ValidateCurve(track.Y, 1, signed, cancellationToken);
            ValidateCurve(track.Z, 1, signed, cancellationToken);
            drivenNodes.Add(track.NodeIndex);
        }

        var targets = new HashSet<(int Node, int Target)>();
        foreach (var track in animation.MorphTargetTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireIndex(track.NodeIndex, document.Nodes.Count, "individual morph animation node");
            if (document.Nodes[track.NodeIndex].MeshIndex is not { } mesh)
            {
                Fail("An individual morph channel requires a node with a mesh.");
            }
            else
            {
                RequireIndex(track.TargetIndex, targetCounts[mesh], "individual morph target");
            }

            if (morphNodes.Contains(track.NodeIndex) || !targets.Add((track.NodeIndex, track.TargetIndex)))
            {
                Fail(
                    "A clip cannot repeat a morph target or combine complete and individual morph drivers on one node.");
            }

            ValidateCurve(track.Weight, 1, animation.Clock is not null || track.Clock is not null, cancellationToken);
        }

        var properties = new HashSet<ScenePropertyTarget>();
        foreach (var track in animation.PropertyTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!properties.Add(track.Target))
            {
                Fail("A clip cannot repeat an exact property target.");
            }

            var width = ValidatePropertyTarget(document, track.Target);
            ValidateCurve(track.Curve, width, animation.Clock is not null || track.Clock is not null,
                cancellationToken);
            if (track.Target.Kind == ScenePropertyKind.NodeVisibility)
            {
                ValidateVisibility(track.Curve, cancellationToken);
            }
        }
    }

    /// <summary>Checks a numeric width and the containing controller's signed time policy.</summary>
    /// <param name="curve">The immutable numeric payload.</param>
    /// <param name="width">The exact component count required by its target.</param>
    /// <param name="allowSignedTimes">Whether a containing clip or track has an explicit source clock.</param>
    /// <param name="cancellationToken">Cancellation observed by payload validation.</param>
    private static void ValidateCurve(SceneCurve curve, int width, bool allowSignedTimes,
        CancellationToken cancellationToken)
    {
        if (curve.ComponentCount != width)
        {
            Fail("A numeric curve must match its exact target component count.");
        }

        SceneCurveValidation.Validate(curve, allowSignedTimes, cancellationToken);
    }

    /// <summary>Resolves the typed node or material domain and an optional ordered source layer occurrence.</summary>
    /// <param name="document">The document containing all target domains.</param>
    /// <param name="target">The exact property identity, including layer ordinal where applicable.</param>
    /// <returns>The required numeric component count.</returns>
    private static int ValidatePropertyTarget(ModelDocument document, ScenePropertyTarget target)
    {
        if (!Enum.IsDefined(target.Kind))
        {
            Fail("Unknown animation property kind.");
        }

        var layer = target.Kind is ScenePropertyKind.LayerOffsetU or ScenePropertyKind.LayerOffsetV or
            ScenePropertyKind.LayerScaleU or ScenePropertyKind.LayerScaleV or ScenePropertyKind.LayerRotation;
        if (!layer && target.LayerIndex != -1)
        {
            Fail("Only texture-layer properties may identify a layer occurrence.");
        }

        if (target.Kind == ScenePropertyKind.NodeVisibility)
        {
            RequireIndex(target.Index, document.Nodes.Count, "visibility animation node");
        }
        else
        {
            RequireIndex(target.Index, document.Materials.Count, "animation material");
            if (layer)
            {
                RequireIndex(target.LayerIndex, document.Materials[target.Index].Layers.Count,
                    "animation texture-layer occurrence");
            }
        }

        return target.Kind is ScenePropertyKind.MaterialBaseColor or ScenePropertyKind.MaterialSpecularColor or
            ScenePropertyKind.MaterialAmbientColor or ScenePropertyKind.MaterialEmissiveColor
            ? 3
            : 1;
    }

    /// <summary>Requires discrete binary visibility, including any retained static fallback.</summary>
    /// <param name="curve">The structurally valid scalar visibility payload.</param>
    /// <param name="cancellationToken">Cancellation observed while checking each key.</param>
    private static void ValidateVisibility(SceneCurve curve, CancellationToken cancellationToken)
    {
        if (curve.Interpolation != SceneInterpolation.Step)
        {
            Fail("Visibility requires step interpolation.");
        }

        foreach (var value in curve.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (value is not (0 or 1))
            {
                Fail("Visibility keys must be zero or one.");
            }
        }

        if (curve.StaticValue is { } fallback && fallback[0] is not (0 or 1))
        {
            Fail("Static visibility must be zero or one.");
        }
    }
}
