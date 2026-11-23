using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks conservative addressed endpoints, independent map roles and cancellation without any renderer or GPU.</summary>
public sealed class SceneTexelWindowsTests
{
    /// <summary>Literal addressed texels include exact maximum edges and the wrapped zero endpoint of a repeating interval.</summary>
    /// <param name="wrap">The U-axis addressing mode.</param>
    /// <param name="low">The minimum authored U.</param>
    /// <param name="high">The maximum authored U.</param>
    /// <param name="first">The first conservatively retained column.</param>
    /// <param name="last">The last conservatively retained column.</param>
    [Theory]
    [InlineData(SceneTextureWrap.ClampToEdge, 0.25f, 0.75f, 1, 3)]
    [InlineData(SceneTextureWrap.ClampToEdge, 0.25f, 0.749f, 1, 2)]
    [InlineData(SceneTextureWrap.ClampToEdge, 1f, 1f, 3, 3)]
    [InlineData(SceneTextureWrap.ClampToEdge, 0f, 0.1f, 0, 0)]
    [InlineData(SceneTextureWrap.Repeat, 0.25f, 0.75f, 1, 3)]
    [InlineData(SceneTextureWrap.Repeat, 0.5f, 1f, 0, 3)]
    [InlineData(SceneTextureWrap.Repeat, -0.5f, 0f, 0, 3)]
    [InlineData(SceneTextureWrap.Repeat, -0.75f, -0.25f, 1, 3)]
    [InlineData(SceneTextureWrap.Repeat, 1.25f, 1.75f, 1, 3)]
    [InlineData(SceneTextureWrap.Repeat, 1f, 1f, 0, 0)]
    [InlineData(SceneTextureWrap.Repeat, -1f, -1f, 0, 0)]
    [InlineData(SceneTextureWrap.MirroredRepeat, 0.25f, 0.75f, 1, 3)]
    public void EndpointAddressingIsConservative(SceneTextureWrap wrap, float low, float high, int first, int last)
    {
        var document = Document([Triangle(low, high)], [Material(0, new SceneTextureBinding(0, 0))], wrap);
        var windows = Infer(document, [(0, 0)]);
        Assert.Equal(new SceneTexelWindows.Window(first, 1, last, 3), Assert.Single(windows).Value);
    }

    /// <summary>The exact classic 1/64 through 63/64 domain cannot discard point-sample-addressable texel 63.</summary>
    [Fact]
    public void ClassicSixtyFourTexelDomainPreservesMaximumEdge()
    {
        var document = Document([Triangle(1f / 64, 63f / 64, 1f / 64, 63f / 64)],
            [Material(0, new SceneTextureBinding(0, 0))]);
        var windows = SceneTexelWindows.Infer(document, [(0, 0)],
            new Dictionary<int, (int Width, int Height)> { [0] = (64, 64) },
            TestContext.Current.CancellationToken);
        Assert.Equal(new SceneTexelWindows.Window(1, 1, 63, 63), Assert.Single(windows).Value);
    }

    /// <summary>Unsupported intervals and nonfinite coordinates leave the image whole rather than guessing an unsafe window.</summary>
    /// <param name="wrap">The U addressing mode.</param>
    /// <param name="low">The authored minimum.</param>
    /// <param name="high">The authored maximum.</param>
    [Theory]
    [InlineData(SceneTextureWrap.Repeat, -0.25f, 0.25f)]
    [InlineData(SceneTextureWrap.Repeat, 0f, 1.25f)]
    [InlineData(SceneTextureWrap.ClampToEdge, -0.1f, 0.75f)]
    [InlineData(SceneTextureWrap.ClampToEdge, 0.25f, 1.1f)]
    [InlineData(SceneTextureWrap.MirroredRepeat, 1.25f, 1.75f)]
    [InlineData(SceneTextureWrap.Repeat, float.NaN, 0.75f)]
    [InlineData(SceneTextureWrap.Repeat, 0.25f, float.PositiveInfinity)]
    [InlineData(SceneTextureWrap.Repeat, 1e20f, 1e20f)]
    public void UnresolvedCoordinateRangeKeepsWholeImage(SceneTextureWrap wrap, float low, float high)
    {
        var document = Document([Triangle(low, high)], [Material(0, new SceneTextureBinding(0, 0))], wrap);
        Assert.Empty(Infer(document, [(0, 0)]));
    }

    /// <summary>Every material role uses its own effective coordinate domain, even when UV0 addresses the whole image.</summary>
    /// <param name="role">The role in the renderer's eleven-role order.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void EveryRoleReadsItsOwnAdditionalCoordinates(int role)
    {
        var coordinates = new SceneTextureCoordinates(
            [new Vector2(0.25f, 0.25f), new Vector2(0.75f, 0.25f), new Vector2(0.25f, 0.75f)]);
        var primitive = Triangle(0, 1, 0, 1, [coordinates]);
        var binding = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 };
        var windows = Infer(Document([primitive], [Material(role, binding)]), [(0, 0)]);
        Assert.Equal(new SceneTexelWindows.Window(1, 1, 3, 3), Assert.Single(windows).Value);
    }

    /// <summary>Another role's whole-image coordinates veto a smaller window for the shared image.</summary>
    [Fact]
    public void SharedImageWholeRoleVetoesWindowedRole()
    {
        var coordinates = new SceneTextureCoordinates(
            [Vector2.Zero, Vector2.UnitX, Vector2.UnitY]);
        var primitive = Triangle(0.25f, 0.75f, additional: [coordinates]);
        var material = new SceneMaterial("shared image", Vector4.One, new SceneTextureBinding(0, 0))
        {
            NormalTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 }
        };
        Assert.Empty(Infer(Document([primitive], [material]), [(0, 0)]));
    }

    /// <summary>Only drawn primitives contribute, and repeated instances do not alter the inferred domain.</summary>
    [Fact]
    public void DrawSelectionExcludesUndrawnWholeUseAndDeduplicatesInstances()
    {
        var document = Document([Triangle(0.25f, 0.75f), Triangle(0, 1, 0, 1)],
            [Material(0, new SceneTextureBinding(0, 0))]);
        var selected = Infer(document, [(0, 0), (0, 0)]);
        Assert.Equal(new SceneTexelWindows.Window(1, 1, 3, 3), Assert.Single(selected).Value);
        Assert.Empty(Infer(document, [(0, 0), (0, 1)]));
    }

    /// <summary>A declared transform, including explicit identity, conservatively disables geometry-only inference.</summary>
    [Fact]
    public void DeclaredTransformRetainsWholeImage()
    {
        var binding = new SceneTextureBinding(0, 0) { Transform = SceneTextureTransform.Identity };
        Assert.Empty(Infer(Document([Triangle(0.25f, 0.75f)], [Material(0, binding)]), [(0, 0)]));
    }

    /// <summary>Every texture-layer animation kind vetoes the static window for its exact material.</summary>
    /// <param name="kind">The independently declared transform component.</param>
    [Theory]
    [InlineData(ScenePropertyKind.LayerOffsetU)]
    [InlineData(ScenePropertyKind.LayerOffsetV)]
    [InlineData(ScenePropertyKind.LayerScaleU)]
    [InlineData(ScenePropertyKind.LayerScaleV)]
    [InlineData(ScenePropertyKind.LayerRotation)]
    public void AnimatedLayerTransformRetainsWholeImage(ScenePropertyKind kind)
    {
        var track = new ScenePropertyTrack(new ScenePropertyTarget(kind, 0, 0), new SceneCurve(1, [0f], [0f]));
        var clip = new SceneAnimation("layer", [], propertyTracks: [track]);
        var document = Document([Triangle(0.25f, 0.75f)], [Material(0, new SceneTextureBinding(0, 0))],
            animations: [clip]);
        Assert.Empty(Infer(document, [(0, 0)]));
    }

    /// <summary>A transform animation of a different material does not veto this image's static domain.</summary>
    [Fact]
    public void AnimationTargetsExactMaterialIdentity()
    {
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 1, 0),
            new SceneCurve(1, [0f], [0f]));
        var clip = new SceneAnimation("other layer", [], propertyTracks: [track]);
        var document = Document([Triangle(0.25f, 0.75f)],
            [Material(0, new SceneTextureBinding(0, 0)), Material(0, new SceneTextureBinding(0, 0))],
            animations: [clip]);
        Assert.Equal(new SceneTexelWindows.Window(1, 1, 3, 3), Assert.Single(Infer(document, [(0, 0)])).Value);
    }

    /// <summary>Unavailable coordinate domains cannot silently fall back to UV0 and discard visible data.</summary>
    /// <param name="set">The unavailable coordinate-set index.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void UnavailableCoordinateSetRetainsWholeImage(int set)
    {
        var binding = new SceneTextureBinding(0, 0) { TextureCoordinateSet = set };
        Assert.Empty(Infer(Document([Triangle(0.25f, 0.75f)], [Material(0, binding)]), [(0, 0)]));
    }

    /// <summary>No geometric evidence yields no guessed window, even when an image has a material binding.</summary>
    [Fact]
    public void NoDrawnTriangleProducesNoWindow()
    {
        var document = Document([Triangle(0.25f, 0.75f)], [Material(0, new SceneTextureBinding(0, 0))]);
        Assert.Empty(Infer(document, []));
    }

    /// <summary>An empty draw enumeration still observes a token canceled before entry.</summary>
    [Fact]
    public void EmptyDrawSelectionHonorsPreCancellation()
    {
        var document = Document([], []);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneTexelWindows.Infer(document, [],
            new Dictionary<int, (int Width, int Height)>(), cancellation.Token));
    }

    /// <summary>Cancellation by the caller's enumeration on completion cannot publish a partial or empty result.</summary>
    /// <param name="includeDraw">Whether a window was accumulated before enumeration canceled.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAtEnumerationCompletionReturnsNoResult(bool includeDraw)
    {
        var document = Document([Triangle(0.25f, 0.75f)], [Material(0, new SceneTextureBinding(0, 0))]);
        using var cancellation = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => SceneTexelWindows.Infer(document,
            CancelOnCompletion(cancellation, includeDraw),
            new Dictionary<int, (int Width, int Height)> { [0] = (4, 4) }, cancellation.Token));
    }

    /// <summary>Returns one finite triangle with independent position and texture coordinates.</summary>
    /// <param name="low">The lowest U.</param>
    /// <param name="high">The highest U.</param>
    /// <param name="top">The lowest V.</param>
    /// <param name="bottom">The highest V.</param>
    /// <param name="additional">Optional independent texture-coordinate sets.</param>
    /// <returns>A material-zero primitive.</returns>
    private static ScenePrimitive Triangle(float low, float high, float top = 0.25f, float bottom = 0.75f,
        IEnumerable<SceneTextureCoordinates>? additional = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(low, top)),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, new Vector2(high, top)),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, new Vector2(low, bottom))
            ],
            [0, 1, 2], 0, additionalTextureCoordinates: additional);
    }

    /// <summary>Builds the geometry-only fixture; inference reads decoded dimensions separately and never decodes image bytes.</summary>
    /// <param name="primitives">The mesh's exact primitive identities.</param>
    /// <param name="materials">The independently indexed materials.</param>
    /// <param name="wrap">The U addressing mode; V stays clamped.</param>
    /// <param name="animations">Optional property declarations for inference only.</param>
    /// <returns>A document with one mesh and sampler.</returns>
    private static ModelDocument Document(IEnumerable<ScenePrimitive> primitives, IEnumerable<SceneMaterial> materials,
        SceneTextureWrap wrap = SceneTextureWrap.ClampToEdge, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("test", "texel windows", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)],
            materials, [new SceneImage("already decoded", ReadOnlySpan<byte>.Empty)],
            [new SceneSampler(wrap, SceneTextureWrap.ClampToEdge)], animations);
    }

    /// <summary>Gives exactly one of the eleven material roles the supplied binding.</summary>
    /// <param name="role">The role ordinal.</param>
    /// <param name="binding">The image, sampler and coordinate-domain selection.</param>
    /// <returns>A material without any accidental second binding.</returns>
    private static SceneMaterial Material(int role, SceneTextureBinding binding)
    {
        return new SceneMaterial("role", Vector4.One, role == 0 ? binding : null)
        {
            NormalTexture = role == 1 ? binding : null,
            OcclusionTexture = role == 2 ? binding : null,
            MetallicRoughnessTexture = role == 3 ? binding : null,
            SpecularTexture = role == 4 ? binding : null,
            EmissiveTexture = role == 5 ? binding : null,
            SpecularColorTexture = role == 6 ? binding : null,
            TransmissionTexture = role == 7 ? binding : null,
            ClearcoatTexture = role == 8 ? binding : null,
            ClearcoatRoughnessTexture = role == 9 ? binding : null,
            ClearcoatNormalTexture = role == 10 ? binding : null
        };
    }

    /// <summary>Requests only image zero's four-by-four decoded extent.</summary>
    /// <param name="document">The geometry fixture.</param>
    /// <param name="drawn">The selected primitive identities.</param>
    /// <returns>Inferred windows, without native rendering.</returns>
    private static IReadOnlyDictionary<int, SceneTexelWindows.Window> Infer(ModelDocument document,
        IEnumerable<(int MeshIndex, int PrimitiveIndex)> drawn)
    {
        return SceneTexelWindows.Infer(document, drawn,
            new Dictionary<int, (int Width, int Height)> { [0] = (4, 4) },
            TestContext.Current.CancellationToken);
    }

    /// <summary>Cancels deterministically as enumeration finishes, avoiding timers and scheduling races.</summary>
    /// <param name="cancellation">The controlled token source.</param>
    /// <param name="includeDraw">Whether one primitive is yielded before cancellation.</param>
    /// <returns>A zero- or one-item enumeration that cancels before it completes.</returns>
    private static IEnumerable<(int MeshIndex, int PrimitiveIndex)> CancelOnCompletion(
        CancellationTokenSource cancellation, bool includeDraw)
    {
        if (includeDraw)
        {
            yield return (0, 0);
        }

        cancellation.Cancel();
    }
}
