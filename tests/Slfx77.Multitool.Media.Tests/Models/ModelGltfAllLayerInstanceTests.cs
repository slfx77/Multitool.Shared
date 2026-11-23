// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks serialized shared-root layer instances without treating output ordinals or names as source identity.</summary>
public sealed class ModelGltfAllLayerInstanceTests
{
    private static readonly float[] _times = [0, 2];
    private static readonly float[] _firstMorph = [0, 1];
    private static readonly float[] _secondMorph = [0.5f, 0.25f];
    private static readonly float[] _visibilityTimes = [0, 1, 2];
    private static readonly uint[] _visibilityValues = [1, 0, 1];

    private static readonly string[] _instanceCarriers =
    [
        "multitoolAffineTransforms", "multitoolGrannySrtSources", "multitoolMatrixSources",
        "multitoolGranny2StaticSources"
    ];

    /// <summary>Conflicting child choices keep duplicate labels distinct and share only the actually used resources.</summary>
    [Fact]
    public async Task SharedRootChoicesRetainSelectedChildrenAndShareResources()
    {
        var png = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 17, 43, 91, 255 }),
            TestContext.Current.CancellationToken);
        var unusedPng = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 199, 2, 7, 255 }),
            TestContext.Current.CancellationToken);
        var source = Copy(Branches(),
            meshes: [new SceneMesh("used", [Triangle(0)]), new SceneMesh("unused", [Triangle(1)])],
            materials:
            [
                new SceneMaterial("used", Vector4.One, new SceneTextureBinding(0, 0)),
                new SceneMaterial("unused", Vector4.One, new SceneTextureBinding(1, 1))
            ],
            images: [new SceneImage("used", png), new SceneImage("unused", unusedPng)],
            samplers:
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)
            ]);

        var graph = await Export(source);

        Assert.Equal(3, graph.LogicalScenes.Count);
        for (var scene = 0; scene < 3; scene++)
        {
            var root = Named(graph, scene, "root");
            var child = Assert.Single(root.VisualChildren);
            Assert.Equal("duplicate", child.Name);
            Assert.Equal(scene == 2 ? -2f : 2f, child.LocalMatrix.M41);
            Assert.Same(Assert.Single(graph.LogicalMeshes), child.Mesh);
            Assert.Null(root.Mesh);
        }

        Assert.Single(graph.LogicalMaterials);
        Assert.Single(graph.LogicalImages);
        Assert.Single(graph.LogicalTextureSamplers);
        Assert.Equal(png, graph.LogicalImages[0].Content.Content.ToArray());
    }

    /// <summary>A selected child keeps its disabled mesh-bearing parent as a transform without drawing that parent's mesh.</summary>
    [Fact]
    public async Task OwnMeshChoicePreservesTransformOnlyAncestor()
    {
        var source = Copy(Branches(), nodes:
            [
                new SceneNode("root", new SceneTrs(new Vector3(3, 4, 5), Quaternion.Identity, Vector3.One), [1], 0),
                new SceneNode("child", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0)
            ],
            layers:
            [
                new SceneLayerSet("A", "same", [0], true, "choice", "exclusive"),
                new SceneLayerSet("B", "same", [1], false, "choice", "exclusive")
            ]);

        var graph = await Export(source);

        for (var scene = 0; scene < 2; scene++)
        {
            var root = Named(graph, scene, "root");
            Assert.NotNull(root.Mesh);
            Assert.Empty(root.VisualChildren);
        }

        var ancestor = Named(graph, 2, "root");
        Assert.Null(ancestor.Mesh);
        Assert.Equal(new Vector3(3, 4, 5), ancestor.LocalMatrix.Translation);
        var selected = Assert.Single(ancestor.VisualChildren);
        Assert.NotNull(selected.Mesh);
        Assert.Equal(new Vector3(5, 4, 5), selected.WorldMatrix.Translation);
    }

    /// <summary>One source clip fans out exact cubic transform keys and each selected mesh's distinct morph values.</summary>
    [Fact]
    public async Task TransformAndMorphChannelsReachEverySelectedInstance()
    {
        var morph = new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ]);
        var source = Copy(Branches(), meshes: [new SceneMesh("shared", [Triangle(morph: morph)])], animations:
        [
            new SceneAnimation("duplicate", [
                    new SceneMorphTrack(1, 1, _times, _firstMorph),
                    new SceneMorphTrack(2, 1, _times, _secondMorph)
                ],
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, _times,
                        [0, 0, 0, 2, 0, 0, 4, 0, 0, -2, 0, 0, 6, 0, 0, 0, 0, 0], SceneInterpolation.CubicSpline)
                ],
                durationSeconds: 2)
        ]);

        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);

        for (var scene = 0; scene < 3; scene++)
        {
            var root = Named(graph, scene, "root");
            var channel = animation.FindTranslationChannel(root);
            Assert.NotNull(channel);
            var sampler = channel.GetTranslationSampler();
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
            var keys = sampler.GetCubicKeys().ToArray();
            Assert.Equal(_times, keys.Select(key => key.Key));
            Assert.Equal(Vector3.Zero, keys[0].Value.Item1);
            Assert.Equal(new Vector3(2, 0, 0), keys[0].Value.Item2);
            Assert.Equal(new Vector3(4, 0, 0), keys[0].Value.Item3);
            Assert.Equal(new Vector3(-2, 0, 0), keys[1].Value.Item1);
            Assert.Equal(new Vector3(6, 0, 0), keys[1].Value.Item2);
            Assert.Equal(Vector3.Zero, keys[1].Value.Item3);
            var child = Assert.Single(root.VisualChildren);
            var morphChannel = animation.FindMorphChannel(child);
            Assert.NotNull(morphChannel);
            var morphKeys = morphChannel.GetMorphSampler().GetLinearKeys().ToArray();
            Assert.Equal(_times, morphKeys.Select(key => key.Key));
            Assert.Equal(scene == 2 ? _secondMorph : _firstMorph, morphKeys.Select(key => key.Value[0]));
            Assert.Null(animation.FindMorphChannel(root));
        }
    }

    /// <summary>Visibility targets each root instance while a shared material retains one original clip and pointer sampler.</summary>
    [Fact]
    public async Task VisibilityFansOutWithoutMultiplyingSharedMaterialChannels()
    {
        var source = Copy(Branches(), nodes:
            [
                new SceneNode("root", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1, 2])
                    { Visible = false },
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0),
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(-2, 0, 0), meshIndex: 0)
            ],
            meshes: [new SceneMesh("shared", [Triangle(0)])],
            materials:
            [
                new SceneMaterial("shared", new Vector4(0.125f, 0.25f, 0.375f, 0.5f),
                    alphaMode: SceneAlphaMode.Blend)
            ], animations:
            [
                new SceneAnimation("mixed", [], propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                        new SceneCurve(1, _visibilityTimes, [1, 0, 1], SceneInterpolation.Step)),
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                        new SceneCurve(1, _times, [0.25f, 0.75f]))
                ])
            ]);
        var graph = await Export(source);
        Assert.Single(graph.LogicalAnimations);
        Assert.Single(graph.LogicalMaterials);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        var clip = json["animations"]![0]!;
        Assert.Equal(4, clip["channels"]!.AsArray().Count);
        var color = PointerSampler(clip, "/materials/0/pbrMetallicRoughness/baseColorFactor");
        Assert.Equal("LINEAR", color["interpolation"]?.GetValue<string>() ?? "LINEAR");
        Assert.Equal(_times, graph.LogicalAccessors[color["input"]!.GetValue<int>()].AsScalarArray());
        var colors = graph.LogicalAccessors[color["output"]!.GetValue<int>()].AsVector4Array();
        Assert.Equal(new Vector4(0.125f, 0.25f, 0.375f, 0.25f), colors[0]);
        Assert.Equal(new Vector4(0.125f, 0.25f, 0.375f, 0.75f), colors[1]);
        for (var scene = 0; scene < 3; scene++)
        {
            var root = Named(graph, scene, "root");
            Assert.True(root.TryGetVisibility(out var visible));
            Assert.False(visible);
            var pointer =
                FormattableString.Invariant($"/nodes/{root.LogicalIndex}/extensions/KHR_node_visibility/visible");
            var sampler = PointerSampler(clip, pointer);
            Assert.Equal("STEP", sampler["interpolation"]!.GetValue<string>());
            Assert.Equal(_visibilityTimes, graph.LogicalAccessors[sampler["input"]!.GetValue<int>()].AsScalarArray());
            Assert.Equal(_visibilityValues, graph.LogicalAccessors[sampler["output"]!.GetValue<int>()].AsIndexArray());
        }
    }

    /// <summary>Skin instances retain a nonidentity palette order, inverse binds and influences within each scene's roots.</summary>
    [Fact]
    public async Task SkinPaletteRemappingKeepsJointOrderAndCrossRootClosure()
    {
        var source = SkinnedBranches();
        var graph = await Export(source);
        Assert.Equal(0, Assert.Single(graph.Extras!["multitoolLayerInstances"]!["preparedSkinSources"]!.AsArray())!
            .GetValue<int>());

        for (var scene = 0; scene < 3; scene++)
        {
            var reachable = Nodes(graph, scene);
            var meshNode = Assert.Single(reachable.Where(node => node.Mesh is not null));
            Assert.NotNull(meshNode.Skin);
            var skin = meshNode.Skin;
            Assert.Equal(2, skin.Joints.Count);
            Assert.Equal("joint B", skin.Joints[0].Name);
            Assert.Equal("joint A", skin.Joints[1].Name);
            Assert.All(skin.Joints, joint => Assert.Contains(joint, reachable));
            Assert.Same(Named(graph, scene, "skeleton"), skin.Skeleton);
            Assert.Equal(Matrix4x4.CreateTranslation(-2, 0, 0), skin.InverseBindMatrices[0]);
            Assert.Equal(Matrix4x4.CreateTranslation(-1, 0, 0), skin.InverseBindMatrices[1]);
            var primitive = Assert.Single(meshNode.Mesh!.Primitives);
            Assert.Equal(new Vector4(1, 0, 0, 0), primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[0]);
            Assert.Equal(new Vector4(0, 0, 0, 0), primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[1]);
            Assert.All(primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array(),
                weights => Assert.Equal(new Vector4(1, 0, 0, 0), weights));
        }

        Assert.Single(graph.LogicalMeshes);
    }

    /// <summary>Instance support cannot turn a repeated source joint identity into a valid glTF palette.</summary>
    [Fact]
    public async Task RepeatedSourcePaletteStillRefusesBeforePublication()
    {
        var source = Copy(SkinnedBranches(), skins:
            [new SceneSkin("skin", [1, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 0)]);
        var writer = new ModelGlbWriter();
        var token = TestContext.Current.CancellationToken;
        var options = AllOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);

        var error = Assert.Throws<InvalidDataException>(() => writer.Plan(source, environment, options, token));

        Assert.Contains("repeat a joint", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Instanced affine helpers and Z-up unit conversion preserve the original world positions within the unchanged
    ///     bound.
    /// </summary>
    [Fact]
    public async Task AffineAndCoordinateHelpersReachEverySceneChoice()
    {
        var shear = new Matrix4x4(1, 0.35f, 0, 0, 0, 1, -0.2f, 0, 0.1f, 0, 1, 0, 2, -3, 4, 1);
        var basis = new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
            provenance: SceneValueProvenance.Authored);
        var source = Copy(Branches(), nodes:
            [
                new SceneNode("root", shear, [1, 2]),
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0),
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(-2, 0, 0), meshIndex: 0)
            ],
            units: new SceneUnits(0.25, SceneValueProvenance.Authored), basis: basis);
        var graph = await Export(source);

        for (var scene = 0; scene < 3; scene++)
        {
            var meshNode = Assert.Single(Nodes(graph, scene).Where(node => node.Mesh is not null));
            var positions = meshNode.Mesh!.Primitives[0].GetVertexAccessor("POSITION").AsVector3Array();
            var local = Matrix4x4.CreateTranslation(scene == 2 ? -2 : 2, 0, 0);
            for (var vertex = 0; vertex < positions.Count; vertex++)
            {
                var original = Vector3.Transform(source.Meshes[0].Primitives[0].Vertices[vertex].Position,
                    local * shear);
                var expected = new Vector3(original.X, original.Z, -original.Y) * 0.25f;
                var actual = Vector3.Transform(positions[vertex], meshNode.WorldMatrix);
                Assert.True(float.IsFinite(actual.X) && float.IsFinite(actual.Y) && float.IsFinite(actual.Z));
                Assert.InRange(Vector3.Distance(expected, actual), 0, 0.0005f);
            }
        }
    }

    /// <summary>Every choice preserves original scene and root order, including the empty nonzero default scene.</summary>
    [Fact]
    public async Task SceneExpansionPreservesEmptyDefaultAndOriginalRootOrder()
    {
        var source = Copy(Branches(),
            nodes: Branches().Nodes.Append(new SceneNode("base", Matrix4x4.Identity, meshIndex: 0)),
            scenes: [new SceneDefinition("duplicate", [3, 0]), new SceneDefinition("duplicate", [])], defaultScene: 1);
        var graph = await Export(source);

        Assert.Equal(6, graph.LogicalScenes.Count);
        Assert.Equal(1, graph.DefaultScene!.LogicalIndex);
        for (var variant = 0; variant < 3; variant++)
        {
            Assert.Empty(graph.LogicalScenes[variant * 2 + 1].VisualChildren);
            var roots = graph.LogicalScenes[variant * 2].VisualChildren.ToArray();
            Assert.Equal(2, roots.Length);
            Assert.Contains(Traverse(roots[0]), node => node.Name == "base");
            Assert.Contains(Traverse(roots[1]), node => node.Name == "root");
            Assert.Equal(2, Nodes(graph, variant * 2).Count(node => node.Mesh is not null));
        }
    }

    /// <summary>Cancellation after graph preparation preserves an existing destination and removes every owned stage.</summary>
    [Fact]
    public async Task CancellationAtPublicationKeepsExistingOutput()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var writer = new ModelGlbWriter();
        var options = AllOptions(true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(Branches(), environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-all-instance-cancel-").FullName;
        try
        {
            var output = Path.Combine(directory, "existing.glb");
            byte[] original = [3, 1, 4, 1, 5];
            await File.WriteAllBytesAsync(output, original, token);
            var progress = new CancelAtStage(cancellation);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, output, progress), cancellation.Token));

            Assert.True(progress.ReachedStage);
            Assert.Equal(original, await File.ReadAllBytesAsync(output, token));
            Assert.Equal(output, Assert.Single(Directory.GetFiles(directory, "*", SearchOption.AllDirectories)));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Oversized instance products and canceled public planning refuse without allocating a large source or mutating
    ///     it.
    /// </summary>
    [Fact]
    public async Task FanoutBudgetAndPreCancellationPreserveSource()
    {
        var source = Branches();
        var original = Snapshot(source);
        Assert.Throws<NotSupportedException>(() => ModelGltfLayerInstances.RequireNodeCount(int.MaxValue, 2));
        var writer = new ModelGlbWriter();
        var options = AllOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        Assert.Throws<OperationCanceledException>(() => writer.Plan(source, environment, options, cancellation.Token));

        Assert.Equal(original, Snapshot(source));
    }

    /// <summary>Small source text with many choices refuses during planning, before expanded hierarchy or JSON allocation.</summary>
    /// <param name="textDomain">The repeated name or extras field that must contribute its escaped output size.</param>
    [Theory]
    [InlineData("node-name")]
    [InlineData("skin-name")]
    [InlineData("scene-name")]
    [InlineData("scene-extras")]
    public async Task EscapedTextFanoutRefusesBeforeExpansion(string textDomain)
    {
        var source = textDomain == "skin-name" ? SkinnedBranches() : Branches();
        // Each '<' needs six JSON bytes. The source is small, but 129 choices would exceed 128 MiB.
        var label = new string('<', 256 * 1024);
        var layers = Enumerable.Range(0, 128).Select(index => new SceneLayerSet(
            "choice/" + index, "choice", source.LayerSets[index % 2].Members,
            index == 0, "choice", "exclusive")).ToArray();
        if (textDomain == "node-name")
        {
            var nodes = source.Nodes.ToArray();
            nodes[0] = new SceneNode(label, source.Nodes[0].LocalTrs!.Value, source.Nodes[0].Children);
            source = Copy(source, nodes, layers: layers);
        }
        else if (textDomain == "skin-name")
        {
            var skin = source.Skins[0];
            source = Copy(source, skins:
            [
                new SceneSkin(label, skin.JointNodeIndices,
                    skin.InverseBindMatrices, skin.SkeletonRootNodeIndex, skin.ExtrasJson)
            ], layers: layers);
        }
        else
        {
            var scene = source.Scenes[0];
            source = Copy(source, scenes:
            [
                new SceneDefinition(
                    textDomain == "scene-name" ? label : scene.Name, scene.RootNodeIndices,
                    textDomain == "scene-extras" ? "{\"payload\":\"" + label + "\"}" : null)
            ], layers: layers);
        }

        var original = Snapshot(source);
        var writer = new ModelGlbWriter();
        var options = AllOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);

        var failure = Assert.Throws<NotSupportedException>(() =>
            writer.Plan(source, environment, options, TestContext.Current.CancellationToken));

        Assert.Contains("Layer instance text", failure.Message, StringComparison.Ordinal);
        Assert.Equal(original, Snapshot(source));
    }

    /// <summary>Builds two distinctly positioned, equally named children under one shared animated-capable root.</summary>
    /// <returns>The immutable source with an initially selected exclusive alternative.</returns>
    private static ModelDocument Branches()
    {
        return new ModelDocument("fixture", "shared roots", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1, 2]),
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0),
                new SceneNode("duplicate", Matrix4x4.CreateTranslation(-2, 0, 0), meshIndex: 0)
            ],
            [new SceneMesh("shared", [Triangle()])], sourceIdentity: "fixture/shared-root-v1",
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored),
            layerSets:
            [
                new SceneLayerSet("A", "same", [1], true, "choice", "exclusive"),
                new SceneLayerSet("B", "same", [2], false, "choice", "exclusive")
            ]);
    }

    /// <summary>Builds cross-root skin dependencies whose palette order differs from source node order.</summary>
    /// <returns>A source with two selected mesh alternatives and one ordered skeleton.</returns>
    private static ModelDocument SkinnedBranches()
    {
        return Copy(Branches(), nodes:
            [
                new SceneNode("skeleton", Matrix4x4.Identity, [1, 2]),
                new SceneNode("joint A", Matrix4x4.CreateTranslation(1, 0, 0)) { Role = SceneNodeRole.Joint },
                new SceneNode("joint B", Matrix4x4.CreateTranslation(2, 0, 0)) { Role = SceneNodeRole.Joint },
                new SceneNode("root", Matrix4x4.Identity, [4, 5]),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            meshes: [new SceneMesh("shared", [Triangle(influences: new SceneSkinInfluences(1, [1, 0, 1], [1, 1, 1]))])],
            scenes: [new SceneDefinition("scene", [0, 3])],
            layers:
            [
                new SceneLayerSet("A", "same", [4], true, "choice", "exclusive"),
                new SceneLayerSet("B", "same", [5], false, "choice", "exclusive")
            ],
            skins:
            [
                new SceneSkin("skin", [2, 1],
                    [Matrix4x4.CreateTranslation(-2, 0, 0), Matrix4x4.CreateTranslation(-1, 0, 0)], 0)
            ]);
    }

    /// <summary>Copies only explicitly replaced fixture fields while keeping the remaining immutable declarations.</summary>
    /// <param name="source">The source fixture.</param>
    /// <param name="nodes">Optional replacement node domain.</param>
    /// <param name="meshes">Optional replacement geometry.</param>
    /// <param name="scenes">Optional replacement scene order.</param>
    /// <param name="layers">Optional replacement layer membership.</param>
    /// <param name="animations">Optional replacement clips.</param>
    /// <param name="skins">Optional replacement palettes.</param>
    /// <param name="materials">Optional replacement materials.</param>
    /// <param name="images">Optional replacement image payloads.</param>
    /// <param name="samplers">Optional replacement samplers.</param>
    /// <param name="units">Optional replacement unit declaration.</param>
    /// <param name="basis">Optional replacement source axes.</param>
    /// <param name="defaultScene">Optional replacement default scene index.</param>
    /// <returns>A new source document without modifying any existing object.</returns>
    private static ModelDocument Copy(ModelDocument source, IEnumerable<SceneNode>? nodes = null,
        IEnumerable<SceneMesh>? meshes = null, IEnumerable<SceneDefinition>? scenes = null,
        IEnumerable<SceneLayerSet>? layers = null, IEnumerable<SceneAnimation>? animations = null,
        IEnumerable<SceneSkin>? skins = null, IEnumerable<SceneMaterial>? materials = null,
        IEnumerable<SceneImage>? images = null, IEnumerable<SceneSampler>? samplers = null,
        SceneUnits? units = null, SceneSourceBasis? basis = null, int? defaultScene = null)
    {
        return new ModelDocument(source.SourceFormat, source.Name, scenes ?? source.Scenes, nodes ?? source.Nodes,
            meshes ?? source.Meshes, materials ?? source.Materials, images ?? source.Images,
            samplers ?? source.Samplers,
            animations ?? source.Animations, defaultScene ?? source.DefaultSceneIndex, source.SourceIdentity,
            skins: skins ?? source.Skins, units: units ?? source.Units, sourceBasis: basis ?? source.SourceBasis,
            layerSets: layers ?? source.LayerSets);
    }

    /// <summary>Builds a complete authored triangle with optional material, morph and ordered skin data.</summary>
    /// <param name="material">The optional source material index.</param>
    /// <param name="morph">The optional single target.</param>
    /// <param name="influences">The optional exact vertex influence buffer.</param>
    /// <returns>A valid three-vertex primitive.</returns>
    private static ScenePrimitive Triangle(int? material = null, SceneMorphTarget? morph = null,
        SceneSkinInfluences? influences = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], material,
            morphTargets: morph is null ? null : [morph], skinInfluences: influences);
    }

    /// <summary>Requests all ordered alternatives without changing numeric export policy.</summary>
    /// <param name="overwrite">Whether an existing destination may be replaced at commit.</param>
    /// <returns>The public writer options.</returns>
    private static ModelConvertOptions AllOptions(bool overwrite = false)
    {
        return new ModelConvertOptions(overwrite: overwrite,
            layers: new ModelLayerSelection(ModelLayerSelectionMode.All));
    }

    /// <summary>Exports through the public writer and reopens the encoded file, checking the source remains byte-identical.</summary>
    /// <param name="source">The immutable fixture retained through the complete export.</param>
    /// <returns>The independently loaded GLB graph.</returns>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var before = Snapshot(source);
        var writer = new ModelGlbWriter();
        var options = AllOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-all-instances-").FullName;
        try
        {
            var path = Path.Combine(directory, "choices.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var graph = ModelRoot.Load(path);
            Assert.Equal(before, Snapshot(source));
            AssertInstanceMapping(source, graph);
            return graph;
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Checks the published source/prepared domains against every actual scene-local node and skin reference.</summary>
    /// <param name="source">The original source identities and scene order.</param>
    /// <param name="graph">The independently reopened GLB.</param>
    private static void AssertInstanceMapping(ModelDocument source, ModelRoot graph)
    {
        const string mapName = "multitoolLayerInstances";
        var mapping = graph.Extras![mapName]!.AsObject();
        Assert.Equal(1, mapping["version"]!.GetValue<int>());
        Assert.Equal(source.SourceIdentity, mapping["sourceIdentity"]!.GetValue<string>());
        Assert.Equal(source.Nodes.Count, mapping["sourceNodeCount"]!.GetValue<int>());
        Assert.Equal(source.Scenes.Count, mapping["sourceSceneCount"]!.GetValue<int>());
        var preparedNodes = mapping["preparedNodeCount"]!.GetValue<int>();
        var preparedSkins = mapping["preparedSkinCount"]!.GetValue<int>();
        Assert.True(preparedNodes >= source.Nodes.Count);
        Assert.InRange(preparedSkins, 0, source.Skins.Count);
        var choices = mapping["choices"]!.AsArray();
        Assert.Equal(source.LayerSets.Count + 1, choices.Count);
        for (var choice = 0; choice < choices.Count; choice++)
        {
            var entry = choices[choice]!;
            Assert.Equal(choice, entry["choice"]!.GetValue<int>());
            Assert.Equal(choice == 0 ? null : source.LayerSets[choice - 1].Id, entry["layerId"]?.GetValue<string>());
            var offset = entry["nodeOffset"]!.GetValue<int>();
            var skinOffset = entry["skinOffset"]!.GetValue<int>();
            Assert.Equal(choice * preparedNodes, offset);
            Assert.Equal(choice * preparedSkins, skinOffset);
            for (var node = 0; node < source.Nodes.Count; node++)
            {
                Assert.Equal(source.Nodes[node].Name, graph.LogicalNodes[offset + node].Name);
            }

            for (var scene = 0; scene < source.Scenes.Count; scene++)
            {
                foreach (var node in Nodes(graph, choice * source.Scenes.Count + scene))
                {
                    Assert.InRange(node.LogicalIndex, offset, offset + preparedNodes - 1);
                    if (node.Skin is { } skin)
                    {
                        Assert.InRange(skin.LogicalIndex, skinOffset, skinOffset + preparedSkins - 1);
                        Assert.All(skin.Joints,
                            joint => Assert.InRange(joint.LogicalIndex, offset, offset + preparedNodes - 1));
                    }
                }
            }
        }

        foreach (var name in _instanceCarriers)
        {
            if (graph.Extras[name] is JsonObject carrier)
            {
                Assert.Equal(mapName, carrier["outputInstanceMap"]!.GetValue<string>());
                Assert.Equal("choiceZeroPreparedDomain", carrier["outputIndexDomain"]!.GetValue<string>());
            }
        }
    }

    /// <summary>Resolves one exact animation pointer without relying on channel or sampler ordinals.</summary>
    /// <param name="clip">The serialized animation object.</param>
    /// <param name="pointer">The exact destination property path.</param>
    /// <returns>The one associated serialized sampler.</returns>
    private static JsonNode PointerSampler(JsonNode clip, string pointer)
    {
        var channel = Assert.Single(clip["channels"]!.AsArray(), candidate =>
            candidate!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
        Assert.Equal("pointer", channel["target"]!["path"]!.GetValue<string>());
        Assert.Null(channel["target"]!["node"]);
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Captures the original document's source-indexed bytes without consuming image sources.</summary>
    /// <param name="source">The source document.</param>
    /// <returns>An independent byte snapshot.</returns>
    private static byte[] Snapshot(ModelDocument source)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, source, TestContext.Current.CancellationToken);
        return output.ToArray();
    }

    /// <summary>Finds one deliberately unique fixture label inside one scene, never across variants.</summary>
    /// <param name="graph">The decoded output.</param>
    /// <param name="scene">The exact scene ordinal.</param>
    /// <param name="name">The unique fixture label within that scene.</param>
    /// <returns>The one matching descendant.</returns>
    private static Node Named(ModelRoot graph, int scene, string name)
    {
        return Assert.Single(Nodes(graph, scene), node => node.Name == name);
    }

    /// <summary>Reads scene-local reachability from serialized root and child links.</summary>
    /// <param name="graph">The decoded output.</param>
    /// <param name="scene">The exact scene ordinal.</param>
    /// <returns>Each reachable node in root and depth-first child order.</returns>
    private static Node[] Nodes(ModelRoot graph, int scene)
    {
        return graph.LogicalScenes[scene].VisualChildren.SelectMany(Traverse).ToArray();
    }

    /// <summary>Traverses one serialized root without relying on global node numbering.</summary>
    /// <param name="root">The root to inspect.</param>
    /// <returns>The root followed by its descendants.</returns>
    private static IEnumerable<Node> Traverse(Node root)
    {
        yield return root;
        foreach (var child in root.VisualChildren)
        {
            foreach (var descendant in Traverse(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>Cancels synchronously at the real publication boundary after instance preparation.</summary>
    /// <param name="cancellation">The test-owned linked cancellation source.</param>
    private sealed class CancelAtStage(CancellationTokenSource cancellation) : IProgress<ModelWriteProgress>
    {
        /// <summary>Records that the final staging boundary was actually reached.</summary>
        internal bool ReachedStage { get; private set; }

        /// <summary>Cancels only the final staging phase without changing any earlier preparation step.</summary>
        /// <param name="value">The writer's synchronous progress notification.</param>
        public void Report(ModelWriteProgress value)
        {
            if (value.Phase != "stage")
            {
                return;
            }

            ReachedStage = true;
            cancellation.Cancel();
        }
    }
}
