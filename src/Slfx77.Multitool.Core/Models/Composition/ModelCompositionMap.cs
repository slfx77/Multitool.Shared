// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Maps original model indices to one placement, retaining opaque source metadata in its original scope.</summary>
/// <remarks>
///     Document-level native rows remain document rows; their original scope is this map's native-state range.
///     The same mapping and source declarations are carried in the composed document's multitoolComposition extras.
///     Primitive and morph subindices remain unchanged. Helper nodes never substitute for original node identities.
/// </remarks>
public sealed class ModelCompositionMap
{
    /// <summary>Retains offsets assigned after bounded preparation; only the composer creates mappings.</summary>
    internal ModelCompositionMap(ModelScenePlacement placement, int nodeOffset, int meshOffset, int materialOffset,
        int imageOffset, int samplerOffset, int skinOffset, int animationOffset, int sceneOffset,
        int nativeStateOffset, int diagnosticOffset, int paletteOffset, int cameraOffset)
    {
        Placement = placement;
        NodeOffset = nodeOffset;
        MeshOffset = meshOffset;
        MaterialOffset = materialOffset;
        ImageOffset = imageOffset;
        SamplerOffset = samplerOffset;
        SkinOffset = skinOffset;
        AnimationOffset = animationOffset;
        SceneOffset = sceneOffset;
        NativeStateOffset = nativeStateOffset;
        DiagnosticOffset = diagnosticOffset;
        PaletteOffset = paletteOffset;
        CameraOffset = cameraOffset;
    }

    /// <summary>The source model, selection and exact placement identity.</summary>
    public ModelScenePlacement Placement { get; }

    /// <summary>The first copied original node; placement helpers follow that model's node range.</summary>
    public int NodeOffset { get; }

    /// <summary>The first shared source mesh.</summary>
    public int MeshOffset { get; }

    /// <summary>The first prepared source material.</summary>
    public int MaterialOffset { get; }

    /// <summary>The first shared source image.</summary>
    public int ImageOffset { get; }

    /// <summary>The first shared source palette; labels never combine distinct source domains.</summary>
    public int PaletteOffset { get; }

    /// <summary>The first shared authored camera; distinct source camera domains never merge by label or lens.</summary>
    public int CameraOffset { get; }

    /// <summary>The first shared source sampler.</summary>
    public int SamplerOffset { get; }

    /// <summary>The first independently targeted skin.</summary>
    public int SkinOffset { get; }

    /// <summary>The first independently targeted animation clip.</summary>
    public int AnimationOffset { get; }

    /// <summary>The first retained alternative source scene; composed scene zero is separate.</summary>
    public int SceneOffset { get; }

    /// <summary>The first relocated native row; payload references remain original source indices.</summary>
    public int NativeStateOffset { get; }

    /// <summary>The first unchanged diagnostic from this source placement.</summary>
    public int DiagnosticOffset { get; }

    /// <summary>Maps a typed source element after validating its original indexed domain.</summary>
    /// <param name="source">The exact source reference, including nested primitive or morph ordinals.</param>
    /// <returns>The corresponding composition element; Document is qualified by this mapping's source scope.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A source index is outside its original domain.</exception>
    public SceneElementRef Map(SceneElementRef source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var model = Placement.Model;
        var (offset, count) = Domain(source.Kind);
        if (source.Index is not { } index)
        {
            return source;
        }

        if ((uint)index >= (uint)count)
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }

        if (source.PrimitiveIndex is { } primitive)
        {
            if ((uint)primitive >= (uint)model.Meshes[index].Primitives.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(source));
            }

            if (source.MorphTargetIndex is { } morph &&
                (uint)morph >= (uint)model.Meshes[index].Primitives[primitive].MorphTargets.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(source));
            }
        }

        return new SceneElementRef(source.Kind, checked(offset + index), source.PrimitiveIndex,
            source.MorphTargetIndex);
    }

    /// <summary>Resolves an output element within this already selected placement's original source domain.</summary>
    /// <param name="composed">The typed composition element selected by inspection.</param>
    /// <param name="source">The original reference on success; otherwise null.</param>
    /// <returns>Whether this placement owns the referenced range and nested ordinals.</returns>
    /// <remarks>
    ///     Shared resource ranges can belong to several placements. The caller retains the picked placement;
    ///     this method never guesses an instance from a mesh name, shared material or document-level reference.
    /// </remarks>
    public bool TryGetSource(SceneElementRef composed, out SceneElementRef? source)
    {
        ArgumentNullException.ThrowIfNull(composed);
        var (offset, count) = Domain(composed.Kind);
        source = null;
        if (composed.Index is not { } index)
        {
            source = composed;
            return true;
        }

        if (index < offset || (long)index - offset >= count)
        {
            return false;
        }

        var candidate = new SceneElementRef(composed.Kind, index - offset, composed.PrimitiveIndex,
            composed.MorphTargetIndex);
        try
        {
            Map(candidate);
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }

        source = candidate;
        return true;
    }

    /// <summary>Returns one source domain's exact output offset and original cardinality.</summary>
    private (int Offset, int Count) Domain(SceneElementKind kind)
    {
        var model = Placement.Model;
        return kind switch
        {
            SceneElementKind.Document => (0, 0),
            SceneElementKind.Scene => (SceneOffset, model.Scenes.Count),
            SceneElementKind.Node => (NodeOffset, model.Nodes.Count),
            SceneElementKind.Mesh or SceneElementKind.Primitive or SceneElementKind.MorphTarget => (MeshOffset,
                model.Meshes.Count),
            SceneElementKind.Material => (MaterialOffset, model.Materials.Count),
            SceneElementKind.Image => (ImageOffset, model.Images.Count),
            SceneElementKind.Palette => (PaletteOffset, model.Palettes.Count),
            SceneElementKind.Camera => (CameraOffset, model.Cameras.Count),
            SceneElementKind.Sampler => (SamplerOffset, model.Samplers.Count),
            SceneElementKind.Skin => (SkinOffset, model.Skins.Count),
            SceneElementKind.Animation => (AnimationOffset, model.Animations.Count),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
