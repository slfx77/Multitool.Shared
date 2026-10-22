// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins what a scene draws at rest on one document whose every count separates the definition from a nearby rival:
///     a hidden node with a visible mesh child, two flipbook frames, a mesh placed three times, three materials binding
///     five images through a base texture, an emissive texture and two source layers, and three scenes.
/// </summary>
/// <remarks>
///     Nodes: 0 places mesh 1 (12 indices, material 0) and parents node 8; 1 places mesh 1; 2 is hidden and parents node
///     3 (mesh 2); 4 is flipbook frame 0 of 2 and parents node 9 (mesh 2); 5 is frame 1 of 2 and parents node 10
///     (mesh 2); 6 places mesh 1 but is hidden; 7 and 8 place mesh 3 (3 indices, material 2). Mesh 2 has 6 indices and
///     material 1. Material 0 binds image 0, material 1 images 1 and 2 (base and emissive), material 2 images 3 and 4 as
///     source layers only. Scene 0 roots nodes 0, 1, 2, 4, 5 and 6; scene 1 roots node 7; scene 2 is empty. The values
///     are worked by hand from the definition, never by calling the code twice.
/// </remarks>
public sealed class SceneDrawStatisticsTests
{
    private static readonly SceneBlendEquation Replace = new(SceneBlendTerm.One, SceneBlendTerm.Zero);

    /// <summary>
    ///     Scene 0 draws nodes 0, 8, 1 and 9: 4 + 1 + 4 + 2 = 11 triangles over images 0, 3, 4, 1 and 2.
    /// </summary>
    /// <remarks>
    ///     Rivals this rules out: every mesh node of the roots' subtrees (7 nodes, 19 triangles), distinct meshes only
    ///     (7 triangles), the base texture slot only (2 textures), every flipbook frame (5 nodes, 13 triangles) and a
    ///     hidden ancestor that does not hide its child (node 3 counted: 5 nodes, 13 triangles).
    /// </remarks>
    [Fact]
    public void SceneZeroCountsShownPlacementsAndEveryBinding()
    {
        var statistics = SceneDrawStatistics.Measure(Document(), 0, TestContext.Current.CancellationToken);
        Assert.Equal(new SceneDrawStatistics(4, 11, 5), statistics);
    }

    /// <summary>Scene 1 draws node 7 alone: one triangle and the two images its material binds only as source layers.</summary>
    /// <remarks>Rivals: a count over the whole document, and textures from the standard slots only (0 textures).</remarks>
    [Fact]
    public void SceneOneCountsItsOwnRootsAndSourceLayers()
    {
        var statistics = SceneDrawStatistics.Measure(Document(), 1, TestContext.Current.CancellationToken);
        Assert.Equal(new SceneDrawStatistics(1, 1, 2), statistics);
    }

    /// <summary>An empty scene draws nothing; it does not fall back to the document's default scene.</summary>
    [Fact]
    public void EmptySceneCountsNothing()
    {
        var statistics = SceneDrawStatistics.Measure(Document(), 2, TestContext.Current.CancellationToken);
        Assert.Equal(new SceneDrawStatistics(0, 0, 0), statistics);
    }

    /// <summary>A scene index outside the document's scenes is refused.</summary>
    /// <param name="sceneIndex">The index.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void SceneOutsideTheDocumentIsRefused(int sceneIndex)
    {
        var document = Document();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneDrawStatistics.Measure(document, sceneIndex, TestContext.Current.CancellationToken));
    }

    /// <summary>A null document is refused.</summary>
    [Fact]
    public void NullDocumentIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() =>
            SceneDrawStatistics.Measure(null!, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>A canceled token stops the walk; a measurement that ignored it would return scene 0's counts.</summary>
    [Fact]
    public void CanceledMeasurementThrows()
    {
        var document = Document();
        Assert.Throws<OperationCanceledException>(() =>
            SceneDrawStatistics.Measure(document, 0, new CancellationToken(true)));
    }

    /// <summary>Builds the fixture document described on the class.</summary>
    /// <returns>The document; it is not validated, as the measurement does not need it to be.</returns>
    private static ModelDocument Document()
    {
        var frame0 = new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 0, 2, 2));
        var frame1 = new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 1, 2, 2));
        SceneNode[] nodes =
        [
            new("a", Matrix4x4.Identity, [8], meshIndex: 0),
            new("b", Matrix4x4.Identity, meshIndex: 0),
            new("hidden", Matrix4x4.Identity, [3]) { Visible = false },
            new("under hidden", Matrix4x4.Identity, meshIndex: 1),
            new("frame 0", Matrix4x4.Identity, [9], presentation: frame0),
            new("frame 1", Matrix4x4.Identity, [10], presentation: frame1),
            new("hidden mesh", Matrix4x4.Identity, meshIndex: 0) { Visible = false },
            new("scene 1", Matrix4x4.Identity, meshIndex: 2),
            new("child of a", Matrix4x4.Identity, meshIndex: 2),
            new("frame 0 mesh", Matrix4x4.Identity, meshIndex: 1),
            new("frame 1 mesh", Matrix4x4.Identity, meshIndex: 1)
        ];
        SceneMesh[] meshes =
        [
            new("M1", [Triangles("M1", 4, 0)]),
            new("M2", [Triangles("M2", 2, 1)]),
            new("M3", [Triangles("M3", 1, 2)])
        ];
        var layered = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [Layer(3), Layer(4)]);
        SceneMaterial[] materials =
        [
            new("m0", Vector4.One, new SceneTextureBinding(0, 0)),
            new("m1", Vector4.One, new SceneTextureBinding(1, 0), unlit: false)
            {
                EmissiveTexture = new SceneTextureBinding(2, 0)
            },
            SceneMaterial.FromSource("m2", layered)
        ];
        var images = Enumerable.Range(0, 5).Select(static index => new SceneImage("image " + index,
            new SceneImageSource("fixture", new SceneTextureDescriptor(), null,
                missingReason: "Structure-only fixture.")));
        return new ModelDocument("draw-statistics.fixture", "statistics",
            [
                new SceneDefinition("placements", [0, 1, 2, 4, 5, 6]), new SceneDefinition("alone", [7]),
                new SceneDefinition("empty", [])
            ],
            nodes, meshes, materials, images, [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Creates a primitive of whole triangles over one shared triangle of vertices.</summary>
    /// <param name="name">The primitive name.</param>
    /// <param name="triangles">The number of triangles.</param>
    /// <param name="material">The material index.</param>
    /// <returns>The primitive, with three indices per triangle.</returns>
    private static ScenePrimitive Triangles(string name, int triangles, int material)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ScenePrimitive(name, vertices, Enumerable.Range(0, triangles * 3).Select(static index => index % 3),
            materialIndex: material);
    }

    /// <summary>Creates a light map source layer, a role with no standard texture slot, sampling one image.</summary>
    /// <param name="image">The image index.</param>
    /// <returns>The layer.</returns>
    private static SceneTextureLayer Layer(int image)
    {
        return new SceneTextureLayer(SceneTextureLayerRole.LightMap, new SceneTextureBinding(image, 0),
            SceneTextureSwizzle.Identity, Replace, Replace, Vector4.One, Vector4.One);
    }
}
