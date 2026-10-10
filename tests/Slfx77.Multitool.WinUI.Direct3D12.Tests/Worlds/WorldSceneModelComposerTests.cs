// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Worlds;

/// <summary>
///     Checks the default world presenter's composition path: a placed model that declares source layer sets, or
///     carries source geometry forms and extras, is lowered before it is composed, so the composed document is what the
///     native scene stack admits, and each lowering is recorded per model.
/// </summary>
public sealed class WorldSceneModelComposerTests
{
    private const string LegacyRefusal =
        "Source layer sets require explicit model-writer lowering before legacy scene interpretation.";

    // The validator checks images before geometry, so a model carrying both source forms is refused for its image first.
    private const string SourceRefusal =
        "Source images require explicit model-writer lowering before legacy scene interpretation.";

    private const string PlainKey = "plain";
    private const string LayeredKey = "layered";
    private const string SourcedKey = "sourced";
    private const string SourcedExtras = "{\"multitoolComposition\":{\"version\":2}}";
    private static readonly string[] LayeredSetIds = ["scene.terrain", "variant:0", "variant:1"];
    private static readonly bool[] LayeredSetDrawn = [true, true, false];
    private static readonly int[] OccurrencePlacements = [0, 1, 1, 1, 2];

    /// <summary>
    ///     The composed document declares no layer set and the native path's own validation admits it; the terrain
    ///     (default-off) and the default alternative are visible, the other alternative is hidden, and the lowering is
    ///     recorded for the layered model only, with its key.
    /// </summary>
    /// <remarks>
    ///     Control: composing the same placements without the lowering reproduces the refusal the world view failed
    ///     with, from the same validation.
    /// </remarks>
    [Fact]
    public async Task LayerSetsAreLoweredBeforeComposition()
    {
        var token = TestContext.Current.CancellationToken;
        var content = new TestContent();
        var (presentation, plan) = Plan();
        var composition = await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, token);

        var map = Assert.IsType<WorldSceneCompositionMap>(composition.Map);
        Assert.Equal(3, map.PlacementCount);
        Assert.Equal(0, composition.MissingCount);
        Assert.Empty(map.Document.LayerSets);
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(map.Document, token);
        Assert.NotNull(evaluator);

        var lowering = Assert.Single(composition.Layers);
        Assert.Equal(LayeredKey, lowering.ModelKey);
        Assert.Same(content.Layered, lowering.Source);
        Assert.Equal(LayeredSetIds, lowering.Sets.Select(static set => set.Id));
        Assert.Equal(LayeredSetDrawn, lowering.Sets.Select(static set => set.IsDrawn));
        Assert.Equal(2, lowering.DrawnSetCount);
        Assert.Equal(1, lowering.HiddenSetCount);
        Assert.Equal(1, lowering.HiddenNodeCount);
        Assert.Empty(lowering.MultipleDefaultGroups);
        Assert.Empty(lowering.UndecidedGroups);
        // Neither model carries a source geometry form or extras, so nothing else is lowered.
        Assert.Empty(composition.Sources);

        var nodes = map.Document.Nodes;
        Assert.True(Node(nodes, "ground").Visible);
        Assert.True(Node(nodes, "variant-a").Visible);
        Assert.False(Node(nodes, "variant-b").Visible);
        Assert.Null(Node(nodes, "variant-b").MeshIndex);
        // Composition offsets each model's mesh indices, so compare with the body, which shares the layered model's mesh.
        Assert.NotNull(Node(nodes, "body").MeshIndex);
        Assert.Equal(Node(nodes, "body").MeshIndex, Node(nodes, "variant-a").MeshIndex);
        Assert.True(Node(nodes, "body").Visible);
        Assert.Equal(1, content.Loads[LayeredKey]);
        Assert.Equal(1, content.Loads[PlainKey]);

        // Control: the unlowered composition is refused by the validation the native path runs.
        var unlowered = ModelSceneComposer.Compose("control",
        [
            new ModelScenePlacement("0", content.Plain, Matrix4x4.Identity),
            new ModelScenePlacement("1", content.Layered, Matrix4x4.CreateTranslation(10, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        Assert.NotEmpty(unlowered.Document.LayerSets);
        var refusal = Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(unlowered.Document, token));
        Assert.Equal(LegacyRefusal, refusal.Message);
    }

    /// <summary>
    ///     The element map built over the lowered document numbers the pick occurrences the shared triangle picker
    ///     numbers: the hidden alternative has no mesh, so neither counts it, and every occurrence resolves to its
    ///     placement.
    /// </summary>
    [Fact]
    public async Task HiddenAlternativesLeaveThePickerDomain()
    {
        var token = TestContext.Current.CancellationToken;
        var (presentation, plan) = Plan();
        var composition = await WorldSceneModelComposer.ComposeAsync(presentation, plan, new TestContent(), token);
        var map = Assert.IsType<WorldSceneCompositionMap>(composition.Map);
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(map.Document, token);
        var layout = evaluator.CreateWorkspace(map.Document.DefaultSceneIndex, token);
        var picker = new SceneTriangleInspectionProvider(new object(), 0, layout,
            new SceneTriangleInspectionLimits(64, 128, 4096, 64), token);

        // One mesh node per plain placement and three (body, ground, the default variant) for the layered one.
        Assert.Equal(5, picker.Domain.TargetCount);
        Assert.Equal(5, map.PickOccurrenceCount);
        Assert.True(map.MatchesPickDomain(picker.Domain));
        var placements = new int[map.PickOccurrenceCount];
        for (var occurrence = 0; occurrence < placements.Length; occurrence++)
            Assert.True(map.TryGetPlacementOfPickOccurrence(occurrence, out placements[occurrence]));
        Assert.Equal(OccurrencePlacements, placements);
    }

    /// <summary>
    ///     A model with source geometry forms, quantized vertex normals, a source-form image, two equal samplers and extras
    ///     is lowered once before it is composed: the composed document is admitted and carries one sampler, the lowering is
    ///     recorded with its key, and the placements share it.
    /// </summary>
    /// <remarks>Control: composing the same placements without the lowering is refused by the same validation.</remarks>
    [Fact]
    public async Task SourceFormsAreLoweredBeforeComposition()
    {
        var token = TestContext.Current.CancellationToken;
        var content = new TestContent();
        var (presentation, plan) = Plan(SourcedKey);
        var composition = await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, token);

        var map = Assert.IsType<WorldSceneCompositionMap>(composition.Map);
        Assert.Equal(3, map.PlacementCount);
        Assert.Equal(0, composition.MissingCount);
        Assert.Empty(composition.Layers);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(map.Document, token));
        var lowering = Assert.Single(composition.Sources);
        Assert.Equal(SourcedKey, lowering.ModelKey);
        Assert.Same(content.Sourced, lowering.Source);
        Assert.Equal(1, lowering.LoweredPrimitiveCount);
        Assert.Equal(1, lowering.FaceListCount);
        Assert.Equal(1, lowering.PointIndexCount);
        Assert.Equal(1, lowering.AttributeStreamCount);
        Assert.Equal(1, lowering.NormalProvenanceCount);
        Assert.Equal(2, lowering.RenormalizedNormalCount);
        Assert.Equal(SourcedExtras.Length, lowering.ExtrasCharacterCount);
        Assert.Equal(1, lowering.LoweredImageCount);
        Assert.All(map.Document.Images, static image => Assert.Null(image.Source));
        Assert.Equal(1, lowering.MergedSamplerCount);
        Assert.Single(map.Document.Samplers);
        Assert.All(map.Document.Materials, static material => Assert.Equal(0, material.Texture?.SamplerIndex));
        Assert.Equal(1, content.Loads[SourcedKey]);
        Assert.All(map.Document.Meshes.SelectMany(static mesh => mesh.Primitives), static primitive =>
        {
            Assert.Null(primitive.Faces);
            Assert.Empty(primitive.Attributes);
            Assert.Null(primitive.NormalProvenance);
        });

        // Control: the unlowered composition is refused by the validation the native path runs.
        var unlowered = ModelSceneComposer.Compose("control",
        [
            new ModelScenePlacement("0", content.Plain, Matrix4x4.Identity),
            new ModelScenePlacement("1", content.Sourced, Matrix4x4.CreateTranslation(10, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        var refusal = Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(unlowered.Document, token));
        Assert.Equal(SourceRefusal, refusal.Message);
    }

    /// <summary>
    ///     A layer set the viewer turned off is hidden and recorded as turned off, and turning it back on recomposes the
    ///     same plan from the models the first composition loaded: nothing is loaded twice.
    /// </summary>
    /// <remarks>Control: a composition without the loaded models loads every model again.</remarks>
    [Fact]
    public async Task TurnedOffLayerSetsAreHiddenAndLoadedModelsReused()
    {
        var token = TestContext.Current.CancellationToken;
        var content = new TestContent();
        var loaded = new ConcurrentDictionary<string, ModelDocument?>(StringComparer.Ordinal);
        var (presentation, plan) = Plan();
        var hidden = new HashSet<string>(StringComparer.Ordinal) { "scene.terrain" };

        var off = await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, hidden, false, loaded, token);

        var map = Assert.IsType<WorldSceneCompositionMap>(off.Map);
        var lowering = Assert.Single(off.Layers);
        Assert.Equal(1, lowering.ViewerHiddenSetCount);
        Assert.True(lowering.Sets[0].IsViewerHidden);
        Assert.False(lowering.Sets[0].IsDrawn);
        Assert.False(Node(map.Document.Nodes, "ground").Visible);
        Assert.Null(Node(map.Document.Nodes, "ground").MeshIndex);
        Assert.True(Node(map.Document.Nodes, "variant-a").Visible);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(map.Document, token));
        Assert.Same(content.Layered, loaded[LayeredKey]);

        var on = await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, null, false, loaded, token);

        var shown = Assert.IsType<WorldSceneCompositionMap>(on.Map);
        Assert.Equal(0, Assert.Single(on.Layers).ViewerHiddenSetCount);
        Assert.True(Node(shown.Document.Nodes, "ground").Visible);
        Assert.Equal(1, content.Loads[LayeredKey]);
        Assert.Equal(1, content.Loads[PlainKey]);

        await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, null, false, null, token);
        Assert.Equal(2, content.Loads[LayeredKey]);
        Assert.Equal(2, content.Loads[PlainKey]);
    }

    /// <summary>
    ///     With faithful texture filtering every composed sampler is point sampled at the top level, and equal samplers
    ///     still merge; control: without it the composed sampler keeps the model's own filters.
    /// </summary>
    [Fact]
    public async Task FaithfulFilteringPointSamplesTheComposedScene()
    {
        var token = TestContext.Current.CancellationToken;
        var (presentation, plan) = Plan(SourcedKey);

        var faithful = await WorldSceneModelComposer.ComposeAsync(presentation, plan, new TestContent(), null, true,
            null, token);

        var map = Assert.IsType<WorldSceneCompositionMap>(faithful.Map);
        var sampler = Assert.Single(map.Document.Samplers);
        Assert.Equal(SceneTextureFilter.Nearest, sampler.MinFilter);
        Assert.Equal(SceneTextureFilter.Nearest, sampler.MagFilter);
        Assert.False(sampler.UsesMipmaps);
        Assert.Equal((SceneTextureWrap.Repeat, SceneTextureWrap.Repeat), (sampler.WrapU, sampler.WrapV));
        Assert.Equal(1, Assert.Single(faithful.Sources).MergedSamplerCount);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(map.Document, token));

        var authored = await WorldSceneModelComposer.ComposeAsync(presentation, plan, new TestContent(), token);
        var kept = Assert.Single(Assert.IsType<WorldSceneCompositionMap>(authored.Map).Document.Samplers);
        Assert.Equal(SceneTextureFilter.Automatic, kept.MinFilter);
        Assert.Equal(SceneTextureFilter.Automatic, kept.MagFilter);
    }

    /// <summary>A model that resolves to nothing is counted missing and lowers nothing; the rest still composes.</summary>
    [Fact]
    public async Task MissingModelsAreCountedAndNotLowered()
    {
        var token = TestContext.Current.CancellationToken;
        var content = new TestContent { MissingKeys = [LayeredKey] };
        var (presentation, plan) = Plan();
        var composition = await WorldSceneModelComposer.ComposeAsync(presentation, plan, content, token);
        var map = Assert.IsType<WorldSceneCompositionMap>(composition.Map);
        Assert.Equal(2, map.PlacementCount);
        Assert.Equal(1, composition.MissingCount);
        Assert.Empty(composition.Layers);
        Assert.Empty(composition.Sources);
        Assert.Empty(map.Document.LayerSets);
    }

    /// <summary>Plans a scene placing the plain model, another model and the plain model again.</summary>
    /// <param name="middleKey">The key of the second placement's model.</param>
    /// <returns>The presentation and its admitted plan.</returns>
    private static (WorldScenePresentation Presentation, WorldSceneCompositionPlan Plan) Plan(
        string middleKey = LayeredKey)
    {
        var entry = new WorldEntry("w", "World", WorldEntryKind.Exterior, "g", WorldCapabilities.Scene3D, 1);
        var document = new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitZ,
            SceneUnits.Unknown, new Bounds3(new Vector3(-100), new Vector3(100)))
        {
            Instances =
            [
                new WorldSceneInstance(1, PlainKey, Matrix4x4.Identity),
                new WorldSceneInstance(2, middleKey, Matrix4x4.CreateTranslation(10, 0, 0)),
                new WorldSceneInstance(3, PlainKey, Matrix4x4.CreateTranslation(20, 0, 0))
            ]
        };
        var presentation = new WorldScenePresentation(entry, document);
        var plan = WorldSceneCompositionPlan.Create(document, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(plan.IsRefused);
        return (presentation, plan);
    }

    /// <summary>Finds the composed node with a name; placement helper nodes carry the placement identity instead.</summary>
    /// <param name="nodes">The composed nodes.</param>
    /// <param name="name">The source node name.</param>
    /// <returns>The node.</returns>
    private static SceneNode Node(IReadOnlyList<SceneNode> nodes, string name)
    {
        return Assert.Single(nodes, node => string.Equals(node.Name, name, StringComparison.Ordinal));
    }

    /// <summary>Resolves the plain and the layered model, counting loads, and reports configured keys missing.</summary>
    private sealed class TestContent : IWorldSceneContentProvider
    {
        /// <summary>One counterclockwise triangle.</summary>
        /// <returns>The primitive.</returns>
        private static ScenePrimitive Triangle()
        {
            SceneVertex[] vertices =
            [
                new(new Vector3(-1, -1, -2), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(new Vector3(1, -1, -2), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(new Vector3(0, 1, -2), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ];
            int[] indices = [0, 1, 2];
            return new ScenePrimitive("same", vertices, indices);
        }

        /// <summary>One triangle as an XnGine reader keeps it: a face, point identities, a plane stream and two quantized normals.</summary>
        /// <returns>The primitive.</returns>
        private static ScenePrimitive Quantized()
        {
            SceneVertex[] vertices =
            [
                new(new Vector3(-1, -1, -2), new Vector3(0, 0, 1.0025f), Vector4.One, Vector2.Zero),
                new(new Vector3(1, -1, -2), new Vector3(0, 0, 0.9955f), Vector4.One, Vector2.Zero),
                new(new Vector3(0, 1, -2), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ];
            int[] indices = [0, 1, 2];
            return new ScenePrimitive("plane", vertices, indices)
            {
                Faces = new SceneFaceList([3], [0, 1, 2]),
                PointIndices = new ScenePointIndices(3, [0, 1, 2]),
                Attributes =
                [
                    new SceneAttributeStream("xngine.plane", "xngine.plane-ordinal", SceneAttributeDomain.Face,
                        SceneAttributeComponentType.Int32, 1, 1, new byte[4])
                ],
                NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
            };
        }

        /// <summary>A source-form image as a classic reader keeps it: a native original beside a standard PNG payload.</summary>
        /// <returns>The image.</returns>
        private static SceneImage SourceImage()
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            var descriptor = new SceneTextureDescriptor();
            var standard = new SceneStandardImagePayload(new SceneImagePayload("png", png), descriptor, "decoded",
                "fixture");
            return new SceneImage("texture", new SceneImageSource("fixture.texture", descriptor,
                new SceneImagePayload("fixture.texture", [1, 2]), standardPayload: standard,
                origin: SceneImageOrigin.SourceReference));
        }

        /// <summary>Gets the one-node model without layer sets.</summary>
        internal ModelDocument Plain { get; } = new("fixture", "plain", [new SceneDefinition("main", [0])],
            [new SceneNode("plain", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangle", [Triangle()])]);

        /// <summary>
        ///     Gets the model with a body, a ground in a default-off terrain set and two alternatives of an exclusive
        ///     group, the first default-on.
        /// </summary>
        internal ModelDocument Layered { get; } = new("fixture", "layered", [new SceneDefinition("main", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2, 3, 4]),
                new SceneNode("body", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("ground", Matrix4x4.CreateTranslation(0, 0, -1), meshIndex: 0),
                new SceneNode("variant-a", Matrix4x4.CreateTranslation(3, 0, 0), meshIndex: 0),
                new SceneNode("variant-b", Matrix4x4.CreateTranslation(-3, 0, 0), meshIndex: 0)
            ], [new SceneMesh("triangle", [Triangle()])],
            layerSets:
            [
                new SceneLayerSet("scene.terrain", "terrain", [2], false, "fixture.scene"),
                new SceneLayerSet("variant:0", "A", [3], true, "fixture.variant", "variant"),
                new SceneLayerSet("variant:1", "B", [4], false, "fixture.variant", "variant")
            ]);

        /// <summary>
        ///     Gets the one-node model with source geometry forms, quantized normals, composition-shaped extras and two
        ///     materials bound to two equal samplers, as a classic reader keeps one per sub-model.
        /// </summary>
        internal ModelDocument Sourced { get; } = new("fixture", "sourced", [new SceneDefinition("main", [0])],
            [new SceneNode("sourced", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("plane", [Quantized()])],
            materials:
            [
                new SceneMaterial("a", Vector4.One, new SceneTextureBinding(0, 0)),
                new SceneMaterial("b", Vector4.One, new SceneTextureBinding(0, 1))
            ],
            images: [SourceImage()],
            samplers:
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            ], extrasJson: SourcedExtras);

        /// <summary>Gets the loads per key.</summary>
        internal Dictionary<string, int> Loads { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets or sets the keys that resolve to nothing.</summary>
        internal string[] MissingKeys { get; init; } = [];

        /// <summary>Loads a model.</summary>
        /// <param name="modelKey">The key.</param>
        /// <param name="cancellationToken">Checked before loading.</param>
        /// <returns>The model, or null for an unknown or missing key.</returns>
        public ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Loads[modelKey] = Loads.GetValueOrDefault(modelKey) + 1;
            if (MissingKeys.Contains(modelKey, StringComparer.Ordinal))
                return ValueTask.FromResult<ModelDocument?>(null);
            return ValueTask.FromResult<ModelDocument?>(modelKey switch
            {
                PlainKey => Plain,
                LayeredKey => Layered,
                SourcedKey => Sourced,
                _ => null
            });
        }

        /// <summary>Resolves no sprites.</summary>
        /// <param name="spriteKey">The key.</param>
        /// <param name="cancellationToken">Checked before loading.</param>
        /// <returns>Null.</returns>
        public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<DecodedImage?>(null);
        }
    }
}
