// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Worlds;

/// <summary>
///     A composed world keeps the selected streams and the placement names, and the route maps each drawn instance to
///     its placement record by its full occurrence identity: one world instance id placed twice beside different lights.
/// </summary>
public sealed class WorldScenePaletteLightCompositionTests
{
    /// <summary>Five registration slots per triangle for the quad's two triangles: light 0, then none.</summary>
    private static readonly int[] Ordinals = [0, -1, -1, -1, -1, 0, -1, -1, -1, -1];

    /// <summary>
    ///     Instance id 1 placed twice (ordinals 0 and 1, at x 0 and x 10): each composed root is named with its ordinal,
    ///     the selected Vertex stream survives the lowering, pose admission with source-geometry retention accepts the
    ///     document, and each drawn node, found by its world translation, maps to its own record and reads its own light:
    ///     the node at x 0 to (1, 0) and 50, the node at x 10 to (1, 1) and 0 (near misses: the id alone maps both to one
    ///     record; swapped records give 0 and 50).
    /// </summary>
    [Fact]
    public async Task SameIdPlacementsReadTheirOwnRecords()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var program = Placed(digest);
        var near = new ScenePaletteLightPlacement(1, 0, [new ScenePaletteLight(Vector3.Zero, 10, intensity: 50)],
            [new ScenePaletteLightPlacementStream("quad", 0, "lights", 5, Ordinals)]);
        var far = new ScenePaletteLightPlacement(1, 1,
            [new ScenePaletteLight(new Vector3(100, 0, 0), 1, intensity: 50)],
            [new ScenePaletteLightPlacementStream("quad", 0, "lights", 5, Ordinals)]);
        var environment = FixtureEnvironment([ShiftTable("shift", 64)], [image], [new ScenePaletteLightSet("none", [])],
            [near, far]);
        var document = await ComposeAsync(program, png,
        [
            new WorldSceneInstance(1, "lit", Matrix4x4.Identity),
            new WorldSceneInstance(1, "lit", Matrix4x4.CreateTranslation(10, 0, 0))
        ], token);

        Assert.Contains(document.Nodes, node => node.Name == WorldScenePlacementName.Format(1, 0));
        Assert.Contains(document.Nodes, node => node.Name == WorldScenePlacementName.Format(1, 1));
        var primitive = document.Meshes[0].Primitives[0];
        Assert.Equal(new[] { "mesh" }, primitive.Attributes.Select(static stream => stream.Name));
        Assert.NotNull(ScenePoseEvaluator.CreateRetainingSourceGeometry(document, cancellationToken: token));

        var routePlan = ScenePaletteLightRoutePlan.Create(document, _ => environment);
        Assert.Single(routePlan.Primitives);
        Assert.Equal(2, routePlan.Placements.Count);
        var byTranslation = DrawnIdentities(document, routePlan);
        Assert.Equal(2, byTranslation.Count);
        Assert.Equal((1UL, 0), byTranslation[0]);
        Assert.Equal((1UL, 1), byTranslation[10]);
        var data = ScenePaletteLightGpuData.Build(document, environment, routePlan.Materials, [(0, 0)],
            routePlan.Placements, token);
        Assert.NotEqual(data.PlacementLights[(1, 0)], data.PlacementLights[(1, 1)]);

        // Each drawn node evaluates through the record its own identity names, not one the test picks.
        var evaluator = new ScenePaletteLightEvaluator(environment);

        // <summary>Evaluates light using the full instance-and-ordinal identity assigned to the drawn node at the requested translation.</summary>
        // <param name="translation">The rounded world x translation locating the drawn occurrence.</param>
        // <returns>The fixture light value read through that occurrence's environment placement record.</returns>
        long LightOf(int translation)
        {
            var (instance, ordinal) = byTranslation[translation];
            return evaluator.Light(program.Row, new ScenePaletteLightPoint(Vector3.Zero, 0, Vector3.Zero, Read,
                environment.FindPlacement(instance, ordinal)), 0);
        }

        Assert.Equal(50, LightOf(0));
        Assert.Equal(0, LightOf(10));
    }

    /// <summary>
    ///     The ordinal is the placement's index in the composition plan, which counts placements whose model is missing:
    ///     with placement 0's model absent, the surviving node is named #1 and maps to (1, 1) (near miss: an ordinal
    ///     counting only composed placements names it #0, which reads another record or none).
    /// </summary>
    [Fact]
    public async Task OrdinalsCountPlacementsWithMissingModels()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var program = Placed(digest);
        var survivor = new ScenePaletteLightPlacement(1, 1, [new ScenePaletteLight(Vector3.Zero, 10, intensity: 50)],
            [new ScenePaletteLightPlacementStream("quad", 0, "lights", 5, Ordinals)]);
        var environment = FixtureEnvironment([ShiftTable("shift", 64)], [image], [new ScenePaletteLightSet("none", [])],
            [survivor]);
        var document = await ComposeAsync(program, png,
        [
            new WorldSceneInstance(1, "absent", Matrix4x4.Identity),
            new WorldSceneInstance(1, "lit", Matrix4x4.CreateTranslation(10, 0, 0))
        ], token);

        Assert.Contains(document.Nodes, node => node.Name == WorldScenePlacementName.Format(1, 1));
        Assert.DoesNotContain(document.Nodes, node => node.Name == WorldScenePlacementName.Format(1, 0));
        var routePlan = ScenePaletteLightRoutePlan.Create(document, _ => environment);
        var byTranslation = DrawnIdentities(document, routePlan);
        var only = Assert.Single(byTranslation);
        Assert.Equal(10, only.Key);
        Assert.Equal((1UL, 1), only.Value);
    }

    /// <summary>Reads the registration input: ordinal 0 in component 0, the end marker in component 1.</summary>
    /// <param name="input">The input.</param>
    /// <param name="component">The component.</param>
    /// <returns>The value.</returns>
    private static double Read(ScenePaletteLightInput input, int component)
    {
        return (input.Name, component) switch
        {
            ("lights", 0) => 0,
            ("lights", 1) => -1,
            _ => 0
        };
    }

    /// <summary>Composes one programmed model at the given instances.</summary>
    /// <param name="program">The program.</param>
    /// <param name="png">The base PNG.</param>
    /// <param name="instances">The world instances.</param>
    /// <param name="token">The test token.</param>
    /// <returns>The composed document.</returns>
    private static async Task<ModelDocument> ComposeAsync(ScenePaletteLightProgram program, byte[] png,
        IReadOnlyList<WorldSceneInstance> instances, CancellationToken token)
    {
        var model = Document([ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program)], [png],
        [
            Quad(0, [
                Positions("mesh", Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero),
                Ints("other", SceneAttributeDomain.Vertex, 1, 1, 2, 3, 4)
            ])
        ]);
        var entry = new WorldEntry("w", "World", WorldEntryKind.Exterior, "g", WorldCapabilities.Scene3D, 1);
        var scene = new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitZ, SceneUnits.Unknown,
            new Bounds3(new Vector3(-100), new Vector3(100)))
        {
            Instances = [.. instances]
        };
        var plan = WorldSceneCompositionPlan.Create(scene, cancellationToken: token);
        var composition = await WorldSceneModelComposer.ComposeAsync(new WorldScenePresentation(entry, scene), plan,
            new Content(model), token);
        return Assert.IsType<WorldSceneCompositionMap>(composition.Map).Document;
    }

    /// <summary>Maps each drawn node's world x translation (rounded) to the placement identity the route plan gives it.</summary>
    /// <param name="document">The composed document.</param>
    /// <param name="routePlan">The route plan.</param>
    /// <returns>Identity by translation; a drawn node without one fails the test.</returns>
    private static Dictionary<int, (ulong Instance, int Ordinal)> DrawnIdentities(ModelDocument document,
        ScenePaletteLightRoutePlan routePlan)
    {
        var worlds = new Dictionary<int, Matrix4x4>();

        // <summary>Recursively records local-times-parent world transforms for the fixture hierarchy before matching drawn nodes to placement identities.</summary>
        // <param name="index">The current document node index.</param>
        // <param name="parent">The accumulated parent world transform.</param>
        // <remarks>Visits every child and replaces an earlier dictionary entry if the same node is reached again.</remarks>
        void Walk(int index, Matrix4x4 parent)
        {
            var world = document.Nodes[index].LocalTransform * parent;
            worlds[index] = world;
            foreach (var child in document.Nodes[index].Children)
            {
                Walk(child, world);
            }
        }

        foreach (var definition in document.Scenes)
        {
            foreach (var root in definition.RootNodeIndices)
            {
                Walk(root, Matrix4x4.Identity);
            }
        }

        var identities = new Dictionary<int, (ulong Instance, int Ordinal)>();
        foreach (var (index, world) in worlds)
        {
            if (document.Nodes[index].MeshIndex is null)
            {
                continue;
            }

            var identity = routePlan.NodePlacements[index] ??
                           throw new InvalidOperationException($"The drawn node {index} maps to no placement record.");
            identities.Add((int)MathF.Round(world.M41), identity);
        }

        return identities;
    }

    /// <summary>Resolves the one programmed model.</summary>
    /// <param name="model">The model.</param>
    private sealed class Content(ModelDocument model) : IWorldSceneContentProvider
    {
        /// <summary>Loads the model for its key.</summary>
        public ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<ModelDocument?>(modelKey == "lit" ? model : null);
        }

        /// <summary>Resolves no sprites.</summary>
        public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<DecodedImage?>(null);
        }
    }
}
