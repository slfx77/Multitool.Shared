// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Places one owned model without changing its original geometry, local animation or source metadata.</summary>
/// <remarks>
///     The adapter supplies the complete source-to-composition transform, including any required unit or
///     basis conversion. Display names are not identities. A selected scene controls membership, not which joints
///     or alternate scenes are retained. No input handles are acquired or owned here.
/// </remarks>
public sealed class ModelScenePlacement
{
    /// <summary>Retains an explicit placement identity, immutable model and exact affine placement transform.</summary>
    /// <param name="identity">A nonblank case-sensitive placement identity, unique within the composition.</param>
    /// <param name="model">An owned source model whose buffers may be shared by independent placements.</param>
    /// <param name="transform">An explicit finite affine row-vector transform into the composition's coordinate system.</param>
    /// <param name="sceneIndex">The selected original scene; null retains the model's declared default.</param>
    /// <param name="presentation">
    ///     Optional presentation on each placement root, such as camera-centered sky.
    ///     Flipbook membership belongs to the original nodes, not a placement containing multiple independent roots.
    /// </param>
    /// <exception cref="ArgumentException">The identity is blank or excessive, or the transform is not finite affine.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The selected scene is absent.</exception>
    public ModelScenePlacement(string identity, ModelDocument model, Matrix4x4 transform,
        int? sceneIndex = null, SceneNodePresentation? presentation = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identity);
        ArgumentNullException.ThrowIfNull(model);
        if (identity.Length > 4096)
        {
            throw new ArgumentException("Placement identity exceeds 4,096 characters.", nameof(identity));
        }

        if (!SceneAffineTransform.IsFiniteAffine(transform))
        {
            throw new ArgumentException("Placement requires a finite affine transform.", nameof(transform));
        }

        if (presentation?.Flipbook is not null)
        {
            throw new ArgumentException("Placement flipbooks must be declared on original source nodes.",
                nameof(presentation));
        }

        var selected = sceneIndex ?? model.DefaultSceneIndex;
        if ((uint)selected >= (uint)model.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

        Identity = identity;
        Model = model;
        Transform = transform;
        SceneIndex = selected;
        Presentation = presentation;
    }

    /// <summary>The exact placement identity, independent of labels and repeated source paths.</summary>
    public string Identity { get; }

    /// <summary>The original immutable source retained for provenance and reference navigation.</summary>
    public ModelDocument Model { get; }

    /// <summary>The exact source-to-composition transform applied after every source forest root.</summary>
    public Matrix4x4 Transform { get; }

    /// <summary>The original scene whose roots enter the combined default scene.</summary>
    public int SceneIndex { get; }

    /// <summary>Optional explicit presentation on placement roots; source presentation remains unchanged.</summary>
    public SceneNodePresentation? Presentation { get; }
}
