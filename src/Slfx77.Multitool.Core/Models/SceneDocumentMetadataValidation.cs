using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates original element references and separates source declarations from legacy normalized interpretation.</summary>
internal static class SceneDocumentMetadataValidation
{
    /// <summary>
    ///     Rejects stale native-state indices and unlowered coordinate declarations before legacy consumers interpret
    ///     geometry.
    /// </summary>
    /// <param name="document">The immutable source snapshot.</param>
    /// <param name="cancellationToken">Cancellation observed for each source-state row.</param>
    /// <param name="requireLegacyInterpretation">True for existing pose/export paths; false for source-structure validation.</param>
    /// <param name="retainSourcePresentation">
    ///     True when pre-facing pose sampling leaves culling to an explicit presentation
    ///     consumer.
    /// </param>
    /// <param name="retainSourceCoordinates">
    ///     True only when source-space numeric evaluation leaves units and basis
    ///     uninterpreted.
    /// </param>
    /// <exception cref="InvalidDataException">An index is invalid or source units/basis require explicit writer lowering.</exception>
    internal static void Validate(ModelDocument document, CancellationToken cancellationToken,
        bool requireLegacyInterpretation = true, bool retainSourcePresentation = false,
        bool retainSourceCoordinates = false)
    {
        if (requireLegacyInterpretation)
        {
            if (!retainSourcePresentation && document.ReflectedFaces is not null)
            {
                throw new InvalidDataException(
                    "Declared reflection-culling semantics require explicit renderer or writer lowering before legacy scene interpretation.");
            }

            if (!retainSourceCoordinates && document.Units is { MetersPerUnit: not 1.0 })
            {
                throw new InvalidDataException(
                    "Declared source units require explicit model-writer conversion before legacy scene interpretation.");
            }

            if (!retainSourceCoordinates && document.SourceBasis is { } basis && !IsLegacyBasis(basis))
            {
                throw new InvalidDataException(
                    "Declared source coordinates require explicit model-writer conversion before legacy scene interpretation.");
            }
        }

        foreach (var state in document.NativeStates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateTarget(document, state.Target);
        }
    }

    /// <summary>Admits only absent directions or the exact existing right-handed Y-up/Z-forward convention.</summary>
    /// <remarks>NormalizedByReader is provenance, not permission to ignore a different declared basis.</remarks>
    private static bool IsLegacyBasis(SceneSourceBasis basis)
    {
        return (basis.Up is null && basis.Forward is null && basis.Right is null &&
                basis.Handedness == SceneHandedness.Unknown) ||
               (basis.Up == Vector3.UnitY && basis.Forward == Vector3.UnitZ &&
                (basis.Right is null || basis.Right == Vector3.UnitX) &&
                basis.Handedness == SceneHandedness.RightHanded);
    }

    /// <summary>Checks the complete nested domain without using display names or interpreting application kind strings.</summary>
    /// <param name="document">The document whose original domains supply index bounds.</param>
    /// <param name="target">The exact reference used by native metadata or a writer fidelity row.</param>
    /// <exception cref="InvalidDataException">A target index is outside its original domain.</exception>
    internal static void ValidateTarget(ModelDocument document, SceneElementRef target)
    {
        if (target.Kind == SceneElementKind.Document)
        {
            return;
        }

        var count = target.Kind switch
        {
            SceneElementKind.Scene => document.Scenes.Count,
            SceneElementKind.Node => document.Nodes.Count,
            SceneElementKind.Mesh or SceneElementKind.Primitive or SceneElementKind.MorphTarget =>
                document.Meshes.Count,
            SceneElementKind.Material => document.Materials.Count,
            SceneElementKind.Image => document.Images.Count,
            SceneElementKind.Sampler => document.Samplers.Count,
            SceneElementKind.Skin => document.Skins.Count,
            SceneElementKind.Animation => document.Animations.Count,
            SceneElementKind.Palette => document.Palettes.Count,
            SceneElementKind.Camera => document.Cameras.Count,
            _ => throw new InvalidDataException("The native-state element domain is unknown.")
        };
        var index = target.Index!.Value;
        RequireIndex(index, count);
        if (target.PrimitiveIndex is not { } primitiveIndex)
        {
            return;
        }

        var mesh = document.Meshes[index];
        RequireIndex(primitiveIndex, mesh.Primitives.Count);
        if (target.MorphTargetIndex is { } morphIndex)
        {
            RequireIndex(morphIndex, mesh.Primitives[primitiveIndex].MorphTargets.Count);
        }
    }

    /// <summary>Rejects a reference outside the original indexed domain without silently rebinding it.</summary>
    private static void RequireIndex(int index, int count)
    {
        if ((uint)index >= (uint)count)
        {
            throw new InvalidDataException("A native-state reference is outside its model element domain.");
        }
    }
}
