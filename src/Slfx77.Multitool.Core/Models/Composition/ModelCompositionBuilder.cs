// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Builds private remapped collections after admission; no caller-visible state exists until final publication.</summary>
internal sealed class ModelCompositionBuilder(ModelCompositionAdmission admission, CancellationToken token)
{
    private readonly List<SceneAnimation> _animations = [];
    private readonly List<SceneCamera> _cameras = [];
    private readonly List<SceneDiagnostic> _diagnostics = [];
    private readonly List<SceneImage> _images = [];
    private readonly List<SceneLayerSet> _layers = [];
    private readonly List<ModelCompositionMap> _maps = [];
    private readonly List<SceneMaterial> _materials = [];
    private readonly List<SceneMesh> _meshes = [];
    private readonly List<SceneNativeState> _native = [];
    private readonly List<SceneNode> _nodes = [];
    private readonly List<ScenePalette> _palettes = [];

    private readonly Dictionary<ModelDocument, ModelCompositionMap>
        _resources = new(ReferenceEqualityComparer.Instance);

    private readonly List<SceneSampler> _samplers = [];
    private readonly List<SceneDefinition> _scenes = [];
    private readonly List<int> _selectedRoots = [];
    private readonly List<SceneSkin> _skins = [];

    /// <summary>Composes admitted placements and validates the resulting cross-document references before returning.</summary>
    internal ModelCompositionResult Build(string name, SceneUnits units, SceneSourceBasis? basis, string? identity)
    {
        _scenes.Add(new SceneDefinition(name, []));
        foreach (var placement in admission.Placements)
        {
            token.ThrowIfCancellationRequested();
            Append(placement);
        }

        _scenes[0] = new SceneDefinition(name, _selectedRoots);
        var document = new ModelDocument("multitool.composition", name, _scenes, _nodes, _meshes, _materials,
                _images, _samplers, _animations, sourceIdentity: identity,
                extrasJson: ModelCompositionMetadata.Create(_maps, token),
                skins: _skins, diagnostics: _diagnostics, units: units, sourceBasis: basis, nativeStates: _native,
                layerSets: _layers, palettes: _palettes, cameras: _cameras)
            { ReflectedFaces = admission.ReflectedFaces };
        SceneValidation.ValidateStructure(document, token);
        token.ThrowIfCancellationRequested();
        return new ModelCompositionResult(document, _maps);
    }

    /// <summary>Installs immutable resources once and independently targets every placement's graph, clips and native rows.</summary>
    private void Append(ModelScenePlacement placement)
    {
        var source = placement.Model;
        var shared = _resources.GetValueOrDefault(source);
        var map = new ModelCompositionMap(placement, _nodes.Count, shared?.MeshOffset ?? _meshes.Count,
            shared?.MaterialOffset ?? _materials.Count, shared?.ImageOffset ?? _images.Count,
            shared?.SamplerOffset ?? _samplers.Count, _skins.Count, _animations.Count, _scenes.Count, _native.Count,
            _diagnostics.Count, shared?.PaletteOffset ?? _palettes.Count, shared?.CameraOffset ?? _cameras.Count);
        if (shared is null)
        {
            foreach (var material in source.Materials)
            {
                _materials.Add(ModelCompositionResources.Material(material, map.ImageOffset, map.SamplerOffset, token));
            }

            foreach (var mesh in source.Meshes)
            {
                _meshes.Add(ModelCompositionResources.Mesh(mesh, map.MaterialOffset, token));
            }

            foreach (var image in source.Images)
            {
                token.ThrowIfCancellationRequested();
                _images.Add(image.ReindexSource(map.ImageOffset, map.PaletteOffset));
            }

            _palettes.AddRange(source.Palettes);
            _cameras.AddRange(source.Cameras);
            _samplers.AddRange(source.Samplers);
            _resources.Add(source, map);
        }

        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            _nodes.Add(Node(node, map));
        }

        var roots = new Dictionary<int, int>();
        foreach (var root in admission.Roots[source])
        {
            token.ThrowIfCancellationRequested();
            roots.Add(root, _nodes.Count);
            _nodes.Add(new SceneNode(placement.Identity, placement.Transform, [map.NodeOffset + root],
                presentation: Presentation(placement.Presentation, placement.Identity)));
        }

        foreach (var scene in source.Scenes)
        {
            token.ThrowIfCancellationRequested();
            _scenes.Add(new SceneDefinition(scene.Name, scene.RootNodeIndices.Select(index => roots[index]),
                scene.ExtrasJson));
        }

        _selectedRoots.AddRange(source.Scenes[placement.SceneIndex].RootNodeIndices.Select(index => roots[index]));
        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            _skins.Add(new SceneSkin(skin.Name, skin.JointNodeIndices.Select(index => map.NodeOffset + index),
                skin.InverseBindMatrices, skin.SkeletonRootNodeIndex is { } root ? map.NodeOffset + root : null,
                skin.ExtrasJson) { BindMode = skin.BindMode });
        }

        foreach (var clip in source.Animations)
        {
            _animations.Add(ModelCompositionAnimation.Create(clip, map.NodeOffset, map.MaterialOffset, token));
        }

        foreach (var layer in source.LayerSets)
        {
            token.ThrowIfCancellationRequested();
            _layers.Add(new SceneLayerSet(Scope(placement.Identity, layer.Id), layer.Label,
                layer.Members.Select(index => map.NodeOffset + index), layer.DefaultOn, layer.SourceKind,
                layer.ExclusiveGroup is { } group ? Scope(placement.Identity, group) : null,
                Math.Max(1, layer.Members.Count), token));
        }

        foreach (var state in source.NativeStates)
        {
            token.ThrowIfCancellationRequested();
            _native.Add(state.WithTarget(map.Map(state.Target)));
        }

        _diagnostics.AddRange(source.Diagnostics);
        _maps.Add(map);
    }

    /// <summary>
    ///     Retains authored Granny 2, linear-slot or TRS components and complete instance fields while changing only
    ///     document-relative indices.
    /// </summary>
    private static SceneNode Node(SceneNode node, ModelCompositionMap map)
    {
        var children = node.Children.Select(index => map.NodeOffset + index);
        var mesh = node.MeshIndex is { } meshIndex ? map.MeshOffset + meshIndex : (int?)null;
        var skin = node.SkinIndex is { } skinIndex ? map.SkinOffset + skinIndex : (int?)null;
        var camera = node.CameraIndex is { } cameraIndex ? map.CameraOffset + cameraIndex : (int?)null;
        var rigid = node.RigidSkinBinding is { } binding
            ? new SceneRigidSkinBinding(map.SkinOffset + binding.SkinIndex, binding.JointIndex)
            : null;
        var presentation = Presentation(node.Presentation, map.Placement.Identity);
        if (node.Granny2Transform is { } granny2)
        {
            return new SceneNode(node.Name, granny2, children, mesh, node.ExtrasJson, skin, presentation,
                node.MorphWeights, camera)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                RigidSkinBinding = rigid
            };
        }

        if (node.LocalLinearTrs is { } linear)
        {
            return new SceneNode(node.Name, linear, children, mesh, node.ExtrasJson, skin, presentation,
                node.MorphWeights, camera)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                RigidSkinBinding = rigid
            };
        }

        return node.LocalTrs is { } trs
            ? new SceneNode(node.Name, trs, children, mesh, node.ExtrasJson, skin, presentation, node.MorphWeights,
                camera)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                RigidSkinBinding = rigid
            }
            : new SceneNode(node.Name, node.LocalTransform, children, mesh, node.ExtrasJson, skin, presentation,
                node.MorphWeights, camera)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                RigidSkinBinding = rigid
            };
    }

    /// <summary>Separates each placement's flipbook groups while preserving exact periods and sky or billboard behavior.</summary>
    private static SceneNodePresentation? Presentation(SceneNodePresentation? source, string identity)
    {
        if (source?.Flipbook is not { } frame)
        {
            return source;
        }

        return new SceneNodePresentation(source.IsSky, source.Billboard,
            new SceneFlipbookFrame(Scope(identity, frame.GroupIdentity), frame.FrameIndex, frame.FrameCount,
                frame.PeriodSeconds));
    }

    /// <summary>Builds an injective ordinal scope without assuming delimiters are absent from either identity.</summary>
    private static string Scope(string placement, string source)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{placement.Length}:{placement}{source.Length}:{source}");
    }
}
