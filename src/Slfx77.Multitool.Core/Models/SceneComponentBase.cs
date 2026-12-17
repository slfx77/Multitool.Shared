// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Reads a node's explicit component base without decomposing a matrix-only node.</summary>
internal static class SceneComponentBase
{
    /// <summary>Whether the node declares explicit component bases: authored TRS or linear-slot components.</summary>
    /// <param name="node">The validated node a transform, Euler or basis channel targets.</param>
    /// <returns>
    ///     True for <see cref="SceneNode.LocalTrs" /> or <see cref="SceneNode.LocalLinearTrs" /> nodes; false for
    ///     matrix-only and Granny 2 nodes, whose matrix is never decomposed implicitly.
    /// </returns>
    internal static bool Has(SceneNode node)
    {
        return node.LocalTrs is not null || node.LocalLinearTrs is not null;
    }

    /// <summary>
    ///     The components a clip or layer starts from: authored TRS, or the stored translation and scale with an
    ///     identity placeholder rotation that composition reads only after a rotation sample has replaced it.
    /// </summary>
    /// <param name="node">The node whose component bank is being reset.</param>
    /// <returns>The authored TRS, the linear-slot seed, or the default value for matrix-only and Granny 2 nodes.</returns>
    internal static SceneTrs Seed(SceneNode node)
    {
        return node.LocalTrs ?? (node.LocalLinearTrs is { } linear
            ? new SceneTrs(linear.Translation, Quaternion.Identity, linear.Scale)
            : default);
    }

    /// <summary>
    ///     Composes sampled components: authored TRS nodes and replaced slots use SceneTrs.ToMatrix (bit for bit
    ///     the TRS-node arithmetic); a retained slot uses the element rule of SceneLinearTrs.ComposeWith(translation, scale).
    /// </summary>
    /// <param name="node">The node whose declaration selects the arithmetic.</param>
    /// <param name="components">The sampled or seeded translation, rotation and scale.</param>
    /// <param name="slotReplaced">Whether a rotation sample replaced the stored slot; ignored for authored TRS nodes.</param>
    /// <returns>The row-vector local matrix before any transform basis.</returns>
    internal static Matrix4x4 Compose(SceneNode node, in SceneTrs components, bool slotReplaced)
    {
        return !slotReplaced && node.LocalLinearTrs is { } linear
            ? SceneLinearTrs.Compose(components.Translation, linear.RotationSlot, components.Scale)
            : components.ToMatrix();
    }
}
