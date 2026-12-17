using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks explicit draw ordering against the selected native scene and its inherited presentation.</summary>
public sealed class NativeSceneDrawOrderAdmissionTests
{
    private static readonly int[] FirstRoot = [0];
    private static readonly int[] SecondRoot = [1];
    private static readonly int[] BothRoots = [0, 1];
    private static readonly int[] TriangleIndices = [0, 1, 2];

    private static readonly SceneVertex[] TriangleVertices =
    [
        new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
        new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
    ];

    /// <summary>Typed view-depth rules are admitted independently of raw depth state only in opaque/masked world draws.</summary>
    /// <param name="alphaMode">The source's declared pass.</param>
    /// <param name="accepted">Whether this pass has a depth-writing implementation.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, true)]
    [InlineData(SceneAlphaMode.Mask, true)]
    [InlineData(SceneAlphaMode.Blend, false)]
    [InlineData(SceneAlphaMode.Additive, false)]
    [InlineData(SceneAlphaMode.Subtractive, false)]
    public void ViewDepthOffsetsRequireTheWorldDepthPass(SceneAlphaMode alphaMode, bool accepted)
    {
        var material = new SceneMaterial("offset", Vector4.One, alphaMode: alphaMode)
        {
            RenderState = new SceneRenderState(viewDepthOffset: new SceneViewDepthOffset(.9998, -.0002, -.00001))
        };
        var document = Document([material]);
        if (accepted)
        {
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Portable opaque and masked materials retain their original ordering without requiring source layers.</summary>
    /// <param name="alphaMode">The supported world pass.</param>
    /// <param name="sort">The requested ordering within the declared priority.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, SceneDrawSort.Authored)]
    [InlineData(SceneAlphaMode.Opaque, SceneDrawSort.FrontToBack)]
    [InlineData(SceneAlphaMode.Opaque, SceneDrawSort.BackToFront)]
    [InlineData(SceneAlphaMode.Mask, SceneDrawSort.Authored)]
    [InlineData(SceneAlphaMode.Mask, SceneDrawSort.FrontToBack)]
    [InlineData(SceneAlphaMode.Mask, SceneDrawSort.BackToFront)]
    public void PortableOpaqueAndMaskedOrderingIsAccepted(SceneAlphaMode alphaMode, SceneDrawSort sort)
    {
        var order = new SceneDrawOrder(-7, sort);
        var state = new SceneRenderState(drawOrder: order);
        var material = new SceneMaterial("ordered", Vector4.One, alphaMode: alphaMode) { RenderState = state };
        var document = Document([material]);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);

        Assert.Null(material.Source);
        Assert.Same(material, document.Materials[0]);
        Assert.Same(state, material.RenderState);
        Assert.Same(order, state.DrawOrder);
    }

    /// <summary>Opaque and masked draws share one sorting rule when they share a priority.</summary>
    [Fact]
    public void EqualPriorityWithDifferentExplicitSortsIsRefused()
    {
        var document = Document([
            Ordered(4, SceneDrawSort.FrontToBack),
            Ordered(4, SceneDrawSort.BackToFront, SceneAlphaMode.Mask)
        ]);

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));

        Assert.Contains("priority 4", failure.Message, StringComparison.Ordinal);
        Assert.Contains("conflicting sorting rules", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Undeclared surfaces and unbound primitives retain priority zero with authored ordering.</summary>
    /// <param name="unbound">Whether the second primitive uses the material-free fallback.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImplicitPriorityZeroConflictsWithExplicitDepthSorting(bool unbound)
    {
        var document = Document([
            Ordered(0, SceneDrawSort.FrontToBack),
            new SceneMaterial("undeclared", Vector4.One)
        ], unboundLast: unbound);

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));

        Assert.Contains("priority 0", failure.Message, StringComparison.Ordinal);
        Assert.Contains("conflicting sorting rules", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Explicit authored priority zero remains compatible with ordinary unordered geometry.</summary>
    [Fact]
    public void ExplicitAndImplicitAuthoredPriorityZeroCanCoexist()
    {
        NativeSceneMaterialAdmission.Validate(Document([
            Ordered(0, SceneDrawSort.Authored, SceneAlphaMode.Mask),
            new SceneMaterial("undeclared", Vector4.One)
        ]), 0, TestContext.Current.CancellationToken);
    }

    /// <summary>Different priorities can independently select near-first, far-first, and authored ordering.</summary>
    [Fact]
    public void DifferentPrioritiesCanUseDifferentSorts()
    {
        NativeSceneMaterialAdmission.Validate(Document([
            Ordered(-1, SceneDrawSort.FrontToBack),
            Ordered(0, SceneDrawSort.Authored, SceneAlphaMode.Mask),
            Ordered(1, SceneDrawSort.BackToFront)
        ]), 0, TestContext.Current.CancellationToken);
    }

    /// <summary>Another scene's conflicting ordering does not change the selected scene's admission.</summary>
    [Fact]
    public void ConflictingSortsAreCheckedOnlyWithinTheSelectedScene()
    {
        var document = Document([
            Ordered(0, SceneDrawSort.Authored),
            Ordered(0, SceneDrawSort.BackToFront)
        ], [new SceneDefinition("first", FirstRoot), new SceneDefinition("both", BothRoots)]);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 1, TestContext.Current.CancellationToken));

        Assert.Contains("conflicting sorting rules", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Unsupported ordered transparency is retained without blocking an unrelated selected scene.</summary>
    [Fact]
    public void OtherSceneOrderedTransparencyDoesNotBlockOpaqueScene()
    {
        var document = Document([
            Ordered(0, SceneDrawSort.Authored),
            Ordered(3, SceneDrawSort.Authored, SceneAlphaMode.Blend)
        ], [new SceneDefinition("opaque", FirstRoot), new SceneDefinition("transparent", SecondRoot)]);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 1, TestContext.Current.CancellationToken));

        Assert.Contains("outside the opaque/masked world pass", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A mesh inherits its parent's sky policy even when it declares no presentation itself.</summary>
    [Fact]
    public void InheritedSkyRejectsOrderingOnlyForItsSelectedDomain()
    {
        var document = Document([Ordered(2, SceneDrawSort.Authored)], inheritedSky: true);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 1, TestContext.Current.CancellationToken));

        Assert.Null(document.Nodes[0].Presentation);
        Assert.Contains("outside the opaque/masked world pass", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Ordered blend, additive, subtractive and transmissive surfaces cannot enter the opaque ordering policy.</summary>
    /// <param name="alphaMode">The surface's alpha classification.</param>
    /// <param name="transmission">Whether an opaque-classified surface samples the prior opaque scene.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Blend, false)]
    [InlineData(SceneAlphaMode.Additive, false)]
    [InlineData(SceneAlphaMode.Subtractive, false)]
    [InlineData(SceneAlphaMode.Opaque, true)]
    public void NonopaquePassesRejectDeclaredOrdering(SceneAlphaMode alphaMode, bool transmission)
    {
        var material = new SceneMaterial("ordered nonopaque", Vector4.One, alphaMode: alphaMode,
            unlit: !transmission)
        {
            LightingModel = transmission ? SceneLightingModel.MetallicRoughness : SceneLightingModel.Lambert,
            TransmissionFactor = transmission ? 0.5f : 0,
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(0))
        };

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Document([material]), 0, TestContext.Current.CancellationToken));

        Assert.Contains("outside the opaque/masked world pass", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Order-only admission does not authorize additional unlowered raster declarations.</summary>
    /// <param name="declaration">The extra state whose interpretation remains unsupported.</param>
    [Theory]
    [InlineData("depth")]
    [InlineData("cull")]
    [InlineData("alpha test")]
    [InlineData("blend")]
    [InlineData("empty")]
    public void SourcelessExtraRasterDeclarationsRemainRefused(string declaration)
    {
        var order = new SceneDrawOrder(1);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var state = declaration switch
        {
            "depth" => new SceneRenderState(depth: new SceneDepthState(true, true, SceneCompareFunction.LessEqual),
                drawOrder: order),
            "cull" => new SceneRenderState(cull: SceneCullMode.None, drawOrder: order),
            "alpha test" => new SceneRenderState(alphaTest: new SceneAlphaTest(SceneCompareFunction.Always, 0,
                enabled: false), drawOrder: order),
            "blend" => new SceneRenderState(new SceneBlendState(replace, replace, false), drawOrder: order),
            _ => new SceneRenderState()
        };
        var material = new SceneMaterial("unlowered raster", Vector4.One) { RenderState = state };

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Document([material]), 0, TestContext.Current.CancellationToken));

        Assert.Contains("source render state requires explicit native interpretation", failure.Message,
            StringComparison.Ordinal);
        Assert.Same(state, material.RenderState);
    }

    /// <summary>Cancellation preserves the caller's token and leaves the same document available for later admission.</summary>
    [Fact]
    public async Task CanceledAdmissionCanRetryWithoutChangingOrdering()
    {
        var material = Ordered(3, SceneDrawSort.BackToFront);
        var document = Document([material]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var failure = Assert.Throws<OperationCanceledException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        Assert.Same(material, document.Materials[0]);
        Assert.Equal(3, material.RenderState!.DrawOrder!.Priority);
    }

    /// <summary>Creates a portable surface carrying only an explicit ordering declaration.</summary>
    /// <param name="priority">The relative order among world draws.</param>
    /// <param name="sort">The within-priority sorting policy.</param>
    /// <param name="alphaMode">The independently retained alpha classification.</param>
    /// <returns>An immutable material with no source-layer preparation requirement.</returns>
    private static SceneMaterial Ordered(int priority, SceneDrawSort sort,
        SceneAlphaMode alphaMode = SceneAlphaMode.Opaque)
    {
        return new SceneMaterial("ordered", Vector4.One, alphaMode: alphaMode)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(priority, sort))
        };
    }

    /// <summary>Creates real independently indexed triangles and selected scene roots without GPU resources.</summary>
    /// <param name="materials">One surface per mesh-bearing node, preserving caller identity.</param>
    /// <param name="scenes">Optional selected-root domains; the default selects every mesh-bearing node.</param>
    /// <param name="inheritedSky">Adds a second scene whose root makes the first mesh a sky descendant.</param>
    /// <param name="unboundLast">Leaves the final primitive without a material to exercise the ordinary fallback.</param>
    /// <returns>A structurally valid document retaining all source placements and material declarations.</returns>
    private static ModelDocument Document(SceneMaterial[] materials, SceneDefinition[]? scenes = null,
        bool inheritedSky = false, bool unboundLast = false)
    {
        var nodes = new List<SceneNode>();
        var meshes = new List<SceneMesh>();
        for (var index = 0; index < materials.Length; index++)
        {
            meshes.Add(new SceneMesh($"mesh {index}", [
                new ScenePrimitive("triangle", TriangleVertices,
                    TriangleIndices, unboundLast && index == materials.Length - 1 ? null : index)
            ]));
            nodes.Add(new SceneNode($"node {index}", Matrix4x4.Identity, meshIndex: index));
        }

        scenes ??= [new SceneDefinition("world", Enumerable.Range(0, nodes.Count))];
        if (inheritedSky)
        {
            var skyChildIndex = nodes.Count;
            nodes.Add(new SceneNode("sky child", Matrix4x4.Identity, meshIndex: 0));
            var skyIndex = nodes.Count;
            nodes.Add(new SceneNode("sky parent", Matrix4x4.Identity, [skyChildIndex],
                presentation: new SceneNodePresentation(true)));
            scenes = [new SceneDefinition("world", FirstRoot), new SceneDefinition("sky", [skyIndex])];
        }

        return new ModelDocument("test", "native draw-order admission", scenes, nodes, meshes, materials, [], []);
    }
}
