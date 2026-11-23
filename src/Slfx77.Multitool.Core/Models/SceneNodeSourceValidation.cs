namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks source-node declarations and the boundary between exact state and legacy presentation.</summary>
internal static class SceneNodeSourceValidation
{
    /// <summary>Rejects undefined roles, unsupported legacy interpretation and contradictory billboard summaries.</summary>
    /// <param name="document">The immutable indexed source nodes and coordinate declaration.</param>
    /// <param name="requireLegacyInterpretation">
    ///     Whether behavior-bearing roles and retained source billboards must be lowered
    ///     first.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked at every node, including nodes outside the selected scene.</param>
    /// <param name="retainSourcePresentation">
    ///     Whether pre-facing pose sampling retains typed facing for a later presentation
    ///     owner.
    /// </param>
    /// <exception cref="InvalidDataException">
    ///     A role is unknown, a Granny 2 frame or linear-slot components meet another world-composition policy,
    ///     source behavior is unlowered, or the two billboard forms disagree.
    /// </exception>
    internal static void Validate(ModelDocument document, bool requireLegacyInterpretation,
        CancellationToken cancellationToken, bool retainSourcePresentation = false)
    {
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (!Enum.IsDefined(node.WorldComposition))
            {
                throw new InvalidDataException($"Node {index} has an undefined world-composition policy.");
            }

            if (node.Granny2Transform is not null && node.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new InvalidDataException(
                    $"Node {index} mixes Granny 2 frame arithmetic with another world-composition policy.");
            }

            if (node.LocalLinearTrs is not null && node.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new InvalidDataException(
                    $"Node {index} mixes linear-slot components with another world-composition policy.");
            }

            if (node.Role is { } role && !Enum.IsDefined(role))
            {
                throw new InvalidDataException($"Node {index} has an undefined source role.");
            }

            if (requireLegacyInterpretation &&
                (node.Role is not null and not SceneNodeRole.Transform ||
                 (!retainSourcePresentation && node.Billboard is not null)))
            {
                throw new InvalidDataException(
                    $"Node {index} requires explicit source-role or billboard lowering before legacy interpretation.");
            }

            if (node.Billboard is not { } source ||
                node.Presentation is not { Billboard: not SceneBillboardMode.None } presentation)
            {
                continue;
            }

            if (!SceneNodePresentation.TryDeriveBillboard(source, document.SourceBasis, out var derived) ||
                presentation.Billboard != derived)
            {
                throw new InvalidDataException(
                    $"Node {index} has a legacy billboard that does not agree with its exact source state.");
            }
        }
    }
}
