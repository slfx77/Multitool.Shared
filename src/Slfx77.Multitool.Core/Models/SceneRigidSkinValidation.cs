namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks explicit rigid palette dependencies without introducing a second hierarchy or transform owner.</summary>
internal static class SceneRigidSkinValidation
{
    /// <summary>Requires an unambiguous parent palette and rejects channels that would be silently ignored.</summary>
    /// <param name="document">The scene after hierarchy, skin and animation domain validation.</param>
    /// <param name="requireLowering">Whether the consumer cannot interpret explicit rigid palette composition.</param>
    /// <param name="cancellationToken">Cancellation checked per node, edge and transform channel.</param>
    /// <exception cref="InvalidDataException">A binding is invalid, conflicts with a transform or requires lowering.</exception>
    /// <exception cref="OperationCanceledException">Validation was canceled.</exception>
    internal static void Validate(ModelDocument document, bool requireLowering, CancellationToken cancellationToken)
    {
        var any = false;
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            any |= node.RigidSkinBinding is not null;
        }

        if (!any)
        {
            return;
        }

        if (requireLowering)
        {
            throw new InvalidDataException("Rigid skin bindings require explicit lowering before legacy consumption.");
        }

        var parents = new int[document.Nodes.Count];
        Array.Fill(parents, -1);
        for (var parent = 0; parent < document.Nodes.Count; parent++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[parent].Children)
            {
                cancellationToken.ThrowIfCancellationRequested();
                parents[child] = parent;
            }
        }

        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.RigidSkinBinding is not { } binding)
            {
                continue;
            }

            SceneValidation.RequireIndex(binding.SkinIndex, document.Skins.Count, "rigid binding skin");
            var skin = document.Skins[binding.SkinIndex];
            SceneValidation.RequireIndex(binding.JointIndex, skin.JointNodeIndices.Count, "rigid binding joint");
            if (parents[index] != skin.JointNodeIndices[binding.JointIndex])
            {
                throw new InvalidDataException(
                    $"Rigid node {index} must be an immediate child of its selected palette joint.");
            }

            if (node.MeshIndex is null || node.SkinIndex is not null || !node.LocalTransform.IsIdentity ||
                node.LocalTrs is not null || node.LocalLinearTrs is not null || node.Granny2Transform is not null ||
                node.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new InvalidDataException(
                    $"Rigid node {index} requires an unskinned mesh and an identity matrix-only local transform.");
            }
        }

        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                RequireUnbound(document, track.NodeIndex, cancellationToken);
            }

            foreach (var track in clip.MatrixTracks)
            {
                RequireUnbound(document, track.NodeIndex, cancellationToken);
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                RequireUnbound(document, track.NodeIndex, cancellationToken);
            }

            foreach (var basis in clip.TransformBases)
            {
                RequireUnbound(document, basis.NodeIndex, cancellationToken);
            }
        }
    }

    /// <summary>Rejects a local transform contribution whose result would be replaced by palette selection.</summary>
    /// <param name="document">The validated node domain.</param>
    /// <param name="nodeIndex">A transform channel's already validated target.</param>
    /// <param name="cancellationToken">Cancellation checked before each target.</param>
    /// <exception cref="InvalidDataException">The target has an explicit rigid binding.</exception>
    private static void RequireUnbound(ModelDocument document, int nodeIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (document.Nodes[nodeIndex].RigidSkinBinding is not null)
        {
            throw new InvalidDataException($"Rigid node {nodeIndex} cannot also have local transform animation.");
        }
    }
}
