// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks exact application texture identity and the real shared role plan without GPU allocation.</summary>
public sealed class NativeSceneTextureDeclarationsTests
{
    /// <summary>Base data mips join existing color use, while an extra detail image receives its own authored sampler.</summary>
    [Fact]
    public void AdditionalRawUsesJoinExistingImagePlanWithoutReplacingMaterials()
    {
        var document = Document();
        var sourceBytes = document.Images.Select(static image => image.CopyContent()).ToArray();
        NativeSceneTextureDeclaration[] entries =
            [new(0, 0, new SceneTextureBinding(0, 0), true), new(0, 0, new SceneTextureBinding(1, 1), true)];
        var declarations = new NativeSceneTextureDeclarations(document, 0, entries);
        entries[0] = new NativeSceneTextureDeclaration(0, 0, new SceneTextureBinding(1, 1), false);
        declarations.ValidateSelected(Pose(document), NativeSceneDisplayFiltering.Declared,
            TestContext.Current.CancellationToken);
        var uses = new SortedDictionary<int, SceneTextureMipUsage>
        {
            [0] = SceneTextureMipUsage.ColorImage | SceneTextureMipUsage.Color
        };
        declarations.AddImageUses(uses, TestContext.Current.CancellationToken);
        Assert.Equal(SceneTextureMipUsage.ColorImage | SceneTextureMipUsage.Color |
                     SceneTextureMipUsage.DataImage | SceneTextureMipUsage.Data, uses[0]);
        Assert.Equal(SceneTextureMipUsage.DataImage | SceneTextureMipUsage.Data, uses[1]);
        Assert.Equal(new SceneTextureBinding(0, 0), document.Materials[0].Texture);
        Assert.Null(document.Materials[0].NormalTexture);
        Assert.Equal(0, declarations.Entries[0].Binding.ImageIndex);
        Assert.Equal(2, uses.Count);
        Assert.Equal(sourceBytes[0], document.Images[0].CopyContent());
        Assert.Equal(sourceBytes[1], document.Images[1].CopyContent());
    }

    /// <summary>Equivalent-looking replacement sources and unselected meshes cannot borrow a declaration.</summary>
    [Fact]
    public void ExactSourceAndSelectedPrimitiveAreRequired()
    {
        var document = Document();
        var declarations = Declarations(document);
        Assert.Throws<ArgumentException>(() => declarations.ValidateSelected(Pose(Document()),
            NativeSceneDisplayFiltering.Declared, TestContext.Current.CancellationToken));
        var unselected = new NativeSceneTextureDeclarations(document, 0,
            [new NativeSceneTextureDeclaration(1, 0, new SceneTextureBinding(1, 1), true)]);
        Assert.Throws<ArgumentException>(() => unselected.ValidateSelected(Pose(document),
            NativeSceneDisplayFiltering.Declared, TestContext.Current.CancellationToken));
    }

    /// <summary>Source domains are checked before a decoder can read the tiny encoded fixture.</summary>
    /// <param name="kind">Invalid mesh, primitive, image, sampler or UV domain.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void InvalidSourceIndicesRefuseBeforePreparation(int kind)
    {
        var binding = new SceneTextureBinding(kind == 2 ? 2 : 0, kind == 3 ? 2 : 0)
        {
            TextureCoordinateSet = kind == 4 ? 1 : 0
        };
        var entry = new NativeSceneTextureDeclaration(kind == 0 ? 2 : 0, kind == 1 ? 1 : 0, binding, true);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneTextureDeclarations(Document(), 0, [entry]));
    }

    /// <summary>Repeated placements use one declaration, while actual extra-image draws require their matching route.</summary>
    [Fact]
    public void DuplicateUsesAndStockFallthroughRefuse()
    {
        var document = Document();
        var entry = new NativeSceneTextureDeclaration(0, 0, new SceneTextureBinding(1, 1), true);
        Assert.Throws<ArgumentException>(() => new NativeSceneTextureDeclarations(document, 0, [entry, entry]));
        var declarations = Declarations(document);
        declarations.ValidateRoutes([new NativeScenePrimitiveDrawRoute(0, 0, [])]);
        Assert.Throws<NotSupportedException>(() =>
            declarations.ValidateRoutes([new NativeScenePrimitiveDrawRoute(1, 0, [])]));
        Assert.Equal(2, Pose(document).Instances.Count);
    }

    /// <summary>Role, sampler and acquired-declaration changes cannot alias an existing cached capture.</summary>
    [Fact]
    public void CompleteTextureIdentitySeparatesCaptures()
    {
        var document = Document();
        var original = Declarations(document);
        var otherRole = new NativeSceneTextureDeclarations(document, 0,
            [new NativeSceneTextureDeclaration(0, 0, new SceneTextureBinding(1, 1), false)]);
        var otherSampler = new NativeSceneTextureDeclarations(document, 0,
            [new NativeSceneTextureDeclaration(0, 0, new SceneTextureBinding(1, 0), true)]);
        Assert.NotEqual(original.Digest, otherRole.Digest);
        Assert.NotEqual(original.Digest, otherSampler.Digest);
        Assert.Equal(original.Digest, Declarations(document).Digest);
        var source = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        Assert.NotEqual(NativeSceneThumbnailIdentity.Create(source, Request(original.Digest), token),
            NativeSceneThumbnailIdentity.Create(source, Request(otherRole.Digest), token));
        NativeSceneTextureDeclarations.ValidateMatch(original, original.Digest);
        Assert.Throws<ArgumentException>(() =>
            NativeSceneTextureDeclarations.ValidateMatch(original, otherRole.Digest));
        Assert.Throws<ArgumentException>(() => NativeSceneTextureDeclarations.ValidateMatch(null, original.Digest));
    }

    /// <summary>Optional display-chain rewriting is refused both before decoding and before persistent cache lookup.</summary>
    [Fact]
    public void AuthoredFilteringIsRequiredBeforeCacheAndDecode()
    {
        var document = Document();
        var declarations = Declarations(document);
        Assert.Throws<NotSupportedException>(() => declarations.ValidateSelected(Pose(document),
            NativeSceneDisplayFiltering.Recommended, TestContext.Current.CancellationToken));
        var request = Request(declarations.Digest, true);
        Assert.Throws<NotSupportedException>(() => NativeSceneThumbnailIdentity.Create(new ThumbnailCacheKey([7]),
            request, TestContext.Current.CancellationToken));
        Assert.True(new NativeWorldScenePresenterOptions().FilterDistantTextures);
        Assert.False(new NativeWorldScenePresenterOptions().AuthoredFilteringRequired);
    }

    /// <summary>World input creation retains the declaration without instantiating its native route owner.</summary>
    [Fact]
    public async Task WorldInputCarriesExactUsesWithoutCreatingRoute()
    {
        var document = Document();
        var declarations = Declarations(document);
        var options = new NativeWorldScenePresenterOptions
        {
            AuthoredFilteringRequired = true,
            DrawRouteFactory = static _ => throw new InvalidOperationException("The CPU path must not create a route."),
            ApplicationTexturesFactory = source => ReferenceEquals(source, document)
                ? declarations
                : throw new InvalidOperationException("Foreign composition.")
        };
        await using var input = options.CreateInput(document);
        Assert.Same(declarations, input.ApplicationTextures);
        _ = input.CreateSampleEvaluator(.0001, TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() => new NativeWorldScenePresenterOptions
        {
            ApplicationTexturesFactory = _ => declarations
        }.CreateInput(document));
    }

    /// <summary>Cancellation preserves its exact token and never publishes a partial image selection.</summary>
    [Fact]
    public void CanceledImagePlanKeepsOriginalTokenAndNoEntries()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var uses = new SortedDictionary<int, SceneTextureMipUsage>();
        var error = Assert.Throws<OperationCanceledException>(() =>
            Declarations(Document()).AddImageUses(uses, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Empty(uses);
    }

    /// <summary>Creates an exact detail use that is absent from every PBR material slot.</summary>
    /// <param name="document">Original immutable source.</param>
    /// <returns>One extra raw/data texture use.</returns>
    private static NativeSceneTextureDeclarations Declarations(ModelDocument document)
    {
        return new NativeSceneTextureDeclarations(document, 0,
            [new NativeSceneTextureDeclaration(0, 0, new SceneTextureBinding(1, 1), true)]);
    }

    /// <summary>Creates a fixed resource-free capture recipe for the expected declaration.</summary>
    /// <param name="digest">Exact expected texture declaration identity.</param>
    /// <param name="filtered">Requests the independently invalid display-chain policy.</param>
    /// <returns>An immutable request without acquiring a source or device.</returns>
    private static NativeSceneCaptureRequest Request(string digest, bool filtered = false)
    {
        return new NativeSceneCaptureRequest(2, 1, new NativeSceneAppearance(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One))
        {
            ApplicationTextureDigest = digest,
            Preparation = new NativeScenePreparationOptions(1024 * 1024, 1024, 1024 * 1024)
            {
                DisplayFiltering =
                    filtered ? NativeSceneDisplayFiltering.Recommended : NativeSceneDisplayFiltering.Declared
            }
        };
    }

    /// <summary>Publishes a real selected pose with duplicate placement and a separate unselected mesh.</summary>
    /// <param name="document">The exact fixture source.</param>
    /// <returns>Validated selected primitive instances.</returns>
    private static ScenePoseWorkspace Pose(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>Creates header-only images for selection tests; no fixture claims a native image decode.</summary>
    /// <returns>Two exact image/sampler identities and unchanged portable material use.</returns>
    private static ModelDocument Document()
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        byte[] signature = [137, 80, 78, 71, 13, 10, 26, 10];
        return new ModelDocument("texture-fixture", "fixture", [new SceneDefinition("selected", [0, 1])],
            [
                new SceneNode("one", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("two", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneMesh("selected", [new ScenePrimitive("draw", vertices, [0, 1, 2], 0)]),
                new SceneMesh("unselected", [new ScenePrimitive("other", vertices, [0, 1, 2], 0)])
            ],
            [new SceneMaterial("portable", Vector4.One, new SceneTextureBinding(0, 0), unlit: true)],
            [new SceneImage("base", signature), new SceneImage("detail", signature)],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
                    SceneTextureFilter.LinearMipmapLinear),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                    SceneTextureFilter.NearestMipmapNearest)
            ]);
    }
}
