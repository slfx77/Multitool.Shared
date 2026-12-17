// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks the world view's source-form lowering: the native stack's pose admission refuses the source and admits the
///     lowered document, nothing a world view draws changes, a model that is itself a composition fits the composer's
///     metadata budget once lowered, equal-valued samplers merge with every binding remapped, and the forms it cannot
///     lower exactly are refused by name.
/// </summary>
public sealed class WorldSceneSourceLoweringTests
{
    private const string SourceRefusal =
        "Source geometry requires explicit lowering before legacy scene validation or pose evaluation.";

    private const string NormalRefusal = "Vertex normals must be unit length within 0.0001 squared-length tolerance.";

    private const string BudgetRefusal = "Original composition metadata exceeds one Mi UTF-16 characters.";

    private const string Extras = "{\"multitoolComposition\":{\"version\":2,\"sources\":[],\"placements\":[]}}";

    private static readonly int[] QuadIndices = [0, 1, 2, 0, 2, 3];

    // 1 x 1 RGBA PNGs: opaque green and opaque red.
    private static readonly byte[] GreenPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00,
        0x00, 0x01,
        0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00, 0x0D, 0x49,
        0x44, 0x41,
        0x54, 0x78, 0xDA, 0x63, 0x60, 0xF8, 0xCF, 0xF0, 0x1F, 0x00, 0x04, 0x01, 0x01, 0xFF, 0xAE, 0xB5, 0x55, 0xF5,
        0x00, 0x00,
        0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    private static readonly byte[] RedPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00,
        0x00, 0x01,
        0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00, 0x0D, 0x49,
        0x44, 0x41,
        0x54, 0x78, 0xDA, 0x63, 0xF8, 0xCF, 0xC0, 0xF0, 0x1F, 0x00, 0x05, 0x00, 0x01, 0xFF, 0x56, 0xC7, 0x2F, 0x0D,
        0x00, 0x00,
        0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    // XnGine-like quantized plane normals: squared lengths 1.0050, 0.9910 and exactly one.
    private static readonly Vector3[] QuadNormals =
        [new(0, 0, 1.0025f), new(0, 0, 0.9955f), new(0, 0, 1), new(0, 0.6f, 0.8f * 1.003f)];

    /// <summary>
    ///     Per primitive: normal provenance, face list, point indices and attribute streams are dropped, non-unit vertex
    ///     normals are rescaled in place of their source (direction kept), and everything else is copied unchanged; a
    ///     primitive and a mesh with nothing to lower are shared; the document drops its extras and keeps the rest.
    /// </summary>
    [Fact]
    public void LowersSourceFormsAndRenormalizesNormalsWithoutChangingTheDrawnGeometry()
    {
        var source = Fixture();
        var lowering = WorldSceneSourceLowering.Lower(source, "block", TestContext.Current.CancellationToken);

        Assert.True(lowering.IsLowered);
        Assert.Same(source, lowering.Source);
        Assert.Equal("block", lowering.ModelKey);
        Assert.Equal(2, lowering.LoweredPrimitiveCount);
        Assert.Equal(2, lowering.NormalProvenanceCount);
        Assert.Equal(1, lowering.FaceListCount);
        Assert.Equal(1, lowering.PointIndexCount);
        Assert.Equal(2, lowering.AttributeStreamCount);
        // Three of the quad's four normals are outside the tolerance; the flat triangle's normals are never read.
        Assert.Equal(3, lowering.RenormalizedNormalCount);
        Assert.Equal(QuadNormals[1].LengthSquared(), lowering.MinimumRenormalizedLengthSquared);
        Assert.Equal(QuadNormals[0].LengthSquared(), lowering.MaximumRenormalizedLengthSquared);
        Assert.Equal(Extras.Length, lowering.ExtrasCharacterCount);

        var document = lowering.Document;
        Assert.Null(document.ExtrasJson);
        Assert.Equal(source.Name, document.Name);
        Assert.Equal(source.SourceFormat, document.SourceFormat);
        Assert.Equal(source.SourceIdentity, document.SourceIdentity);
        Assert.Same(source.Units, document.Units);
        Assert.Same(source.Nodes[0], document.Nodes[0]);
        Assert.Same(source.Materials[0], document.Materials[0]);
        Assert.Same(source.Meshes[1], document.Meshes[1]);
        var mesh = document.Meshes[0];
        Assert.Equal(source.Meshes[0].Name, mesh.Name);
        Assert.Equal(source.Meshes[0].ExtrasJson, mesh.ExtrasJson);
        Assert.Same(source.Meshes[0].Primitives[2], mesh.Primitives[2]);

        var quad = mesh.Primitives[0];
        var sourceQuad = source.Meshes[0].Primitives[0];
        Assert.Null(quad.Faces);
        Assert.Null(quad.PointIndices);
        Assert.Empty(quad.Attributes);
        Assert.Null(quad.NormalProvenance);
        Assert.Equal(SceneNormalMode.Vertex, quad.NormalMode);
        Assert.Equal(ScenePrimitivePurpose.Render, quad.Purpose);
        Assert.Equal(sourceQuad.Name, quad.Name);
        Assert.Equal(sourceQuad.Indices, quad.Indices);
        Assert.Equal(sourceQuad.MaterialIndex, quad.MaterialIndex);
        Assert.Equal(sourceQuad.ExtrasJson, quad.ExtrasJson);
        for (var index = 0; index < quad.Vertices.Count; index++)
        {
            var before = sourceQuad.Vertices[index];
            var after = quad.Vertices[index];
            Assert.Equal(before.Position, after.Position);
            Assert.Equal(before.Color, after.Color);
            Assert.Equal(before.TexCoord, after.TexCoord);
            Assert.Equal(Vector3.Normalize(before.Normal), after.Normal);
            Assert.InRange(after.Normal.LengthSquared(), 1 - 1e-6f, 1 + 1e-6f);
        }

        // The vertex already inside the tolerance keeps its exact stored normal.
        Assert.Equal(QuadNormals[2], quad.Vertices[2].Normal);
        var flat = mesh.Primitives[1];
        Assert.Null(flat.NormalProvenance);
        Assert.Equal(SceneNormalMode.Flat, flat.NormalMode);
        Assert.Equal(source.Meshes[0].Primitives[1].Vertices, flat.Vertices);
    }

    /// <summary>
    ///     The native world path's admission (source coordinates kept) refuses the source for its source forms and
    ///     admits the lowered document. Controls: dropping the forms alone still fails on the quantized normals, and
    ///     unit normals alone still fail on the forms, so both halves of the lowering are needed.
    /// </summary>
    [Fact]
    public void LoweredDocumentPassesThePoseAdmissionTheSourceFails()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture();
        var refusal = Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token));
        Assert.Equal(SourceRefusal, refusal.Message);

        var lowered = WorldSceneSourceLowering.Lower(source, cancellationToken: token).Document;
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(lowered, true, token));

        var formsOnly = Single(Quad(QuadNormals, false));
        Assert.Equal(NormalRefusal, Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(formsOnly, true, token)).Message);
        var unitOnly = Single(Quad(QuadNormals.Select(Vector3.Normalize).ToArray(), true));
        Assert.Equal(SourceRefusal, Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(unitOnly, true, token)).Message);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(
            WorldSceneSourceLowering.Lower(formsOnly, cancellationToken: token).Document, true, token));
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(
            WorldSceneSourceLowering.Lower(unitOnly, cancellationToken: token).Document, true, token));
    }

    /// <summary>
    ///     A model that is itself a composition carries its whole composition metadata as extras; placed in a world,
    ///     the composer refuses it over its source-character budget, and admits the lowered model.
    /// </summary>
    [Fact]
    public void LoweredCompositionsFitTheComposersMetadataBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var large = "{\"multitoolComposition\":\"" + new string('x', 1024 * 1024) + "\"}";
        var source = Single(Quad(QuadNormals.Select(Vector3.Normalize).ToArray(), false), large);
        var failure = Assert.Throws<NotSupportedException>(() => ModelSceneComposer.Compose("world",
            [new ModelScenePlacement("a", source, Matrix4x4.Identity)], SceneUnits.Unknown, cancellationToken: token));
        Assert.Equal(BudgetRefusal, failure.Message);

        var lowering = WorldSceneSourceLowering.Lower(source, cancellationToken: token);
        Assert.True(lowering.IsLowered);
        Assert.Equal(0, lowering.LoweredPrimitiveCount);
        Assert.Equal(large.Length, lowering.ExtrasCharacterCount);
        Assert.Same(source.Meshes[0], lowering.Document.Meshes[0]);
        var composition = ModelSceneComposer.Compose("world",
        [
            new ModelScenePlacement("a", lowering.Document, Matrix4x4.Identity),
            new ModelScenePlacement("b", lowering.Document, Matrix4x4.CreateTranslation(4, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(composition.Document, true, token));
    }

    /// <summary>
    ///     What cannot be lowered exactly is refused, naming the model, mesh and primitive: a primary color stream, a
    ///     non-render purpose, a zero vertex normal, and a rescale with morph targets or tangents. Controls: a zero
    ///     normal on a flat primitive, and morph targets or tangents beside normals that need no rescale, are lowered.
    /// </summary>
    [Fact]
    public void RefusesWhatItCannotLowerExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var unit = QuadNormals.Select(Vector3.Normalize).ToArray();
        var color = new SceneAttributeStream("color", "color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 4, 4, new byte[64]);
        var primary = Quad(unit, false);
        AssertRefused(Single(new ScenePrimitive("quad", primary.Vertices, primary.Indices)
            { Attributes = [color], PrimaryColorAttributeIndex = 0 }), "primary color", token);
        AssertRefused(Single(new ScenePrimitive("quad", primary.Vertices, primary.Indices)
            { Purpose = ScenePrimitivePurpose.Collision }), "the purpose Collision", token);

        var zero = (Vector3[])unit.Clone();
        zero[1] = Vector3.Zero;
        var zeroFailure = AssertRefused(Single(Quad(zero, false)), "zero vertex normal (vertex 1)", token);
        Assert.Contains("World model 'key' mesh 0 primitive 0 ('quad')", zeroFailure.Message, StringComparison.Ordinal);

        var morph = new SceneMorphTarget("shape", [Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero]);
        var tangents = new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4));
        var quantized = Quad(QuadNormals, false);
        AssertRefused(Single(new ScenePrimitive("quad", quantized.Vertices, quantized.Indices, morphTargets: [morph])),
            "morph targets or tangents", token);
        AssertRefused(Single(new ScenePrimitive("quad", quantized.Vertices, quantized.Indices, tangents: tangents)),
            "morph targets or tangents", token);

        // Controls: flat shading never reads a stored normal, and unit normals need no rescale.
        var flat = WorldSceneSourceLowering.Lower(Single(new ScenePrimitive("quad",
                Quad(zero, false).Vertices, QuadIndices, normalMode: SceneNormalMode.Flat)),
            cancellationToken: token);
        Assert.False(flat.IsLowered);
        var unitMorphs = WorldSceneSourceLowering.Lower(Single(new ScenePrimitive("quad", primary.Vertices,
            QuadIndices, morphTargets: [morph], tangents: tangents)), cancellationToken: token);
        Assert.False(unitMorphs.IsLowered);
    }

    /// <summary>A retained Granny 2 four-weight skin keeps its normals' amplitude, as the admission does.</summary>
    [Fact]
    public void RetainedGrannySkinsKeepTheirNormals()
    {
        var quantized = Quad(QuadNormals, false);
        var skin = SceneSkinInfluences.FromGranny2FourWeightSse(Enumerable.Repeat(0, 16),
            Enumerable.Range(0, 16).Select(static index => (byte)(index % 4 == 0 ? 255 : 0)));
        var source = Single(new ScenePrimitive("quad", quantized.Vertices, QuadIndices, skinInfluences: skin));
        var lowering = WorldSceneSourceLowering.Lower(source, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(lowering.IsLowered);
        Assert.Equal(0, lowering.RenormalizedNormalCount);
        Assert.Null(lowering.MinimumRenormalizedLengthSquared);
        Assert.Null(lowering.MaximumRenormalizedLengthSquared);
    }

    /// <summary>A model with nothing to lower is returned as the same instance, with nothing recorded but the key.</summary>
    [Fact]
    public void ModelsWithoutSourceFormsAreReturnedUnchanged()
    {
        var source = Single(Quad(QuadNormals.Select(Vector3.Normalize).ToArray(), false));
        var lowering = WorldSceneSourceLowering.Lower(source, "plain", TestContext.Current.CancellationToken);
        Assert.False(lowering.IsLowered);
        Assert.Same(source, lowering.Document);
        Assert.Same(source, lowering.Source);
        Assert.Equal("plain", lowering.ModelKey);
        Assert.Equal(0, lowering.LoweredPrimitiveCount);
        Assert.Equal(0, lowering.NormalProvenanceCount);
        Assert.Equal(0, lowering.FaceListCount);
        Assert.Equal(0, lowering.PointIndexCount);
        Assert.Equal(0, lowering.AttributeStreamCount);
        Assert.Equal(0, lowering.RenormalizedNormalCount);
        Assert.Equal(0, lowering.ExtrasCharacterCount);
        Assert.Equal(0, lowering.MergedSamplerCount);
        Assert.Null(WorldSceneSourceLowering.Lower(source, cancellationToken: TestContext.Current.CancellationToken)
            .ModelKey);
    }

    /// <summary>
    ///     Every role other than Transform is restated as Transform by the GLB writer's draw rule: a joint keeps its mesh;
    ///     a marker, helper, collision or no-draw node loses its own mesh and keeps its transform form, visibility,
    ///     children; nodes without a role, the meshes and the rest of the document are shared.
    /// </summary>
    [Fact]
    public void LowersSourceRolesByTheWritersDrawRule()
    {
        var source = WithRoles();
        var lowering = WorldSceneSourceLowering.Lower(source, "level", TestContext.Current.CancellationToken);

        Assert.True(lowering.IsLowered);
        Assert.Equal(5, lowering.LoweredRoleNodeCount);
        Assert.Equal(0, lowering.LoweredPrimitiveCount);
        var nodes = lowering.Document.Nodes;
        Assert.Equal(source.Nodes.Count, nodes.Count);
        Assert.Same(source.Nodes[0], nodes[0]);
        Assert.Same(source.Nodes[6], nodes[6]);
        Assert.Same(source.Meshes[0], Assert.Single(lowering.Document.Meshes));
        Assert.All(nodes.Skip(1).Take(5), static node => Assert.Equal(SceneNodeRole.Transform, node.Role));

        Assert.Equal(0, nodes[1].MeshIndex);
        Assert.Equal("joint", nodes[1].Name);
        var marker = nodes[2];
        Assert.Null(marker.MeshIndex);
        Assert.Equal(source.Nodes[2].LocalTrs, marker.LocalTrs);
        Assert.Equal(source.Nodes[2].LocalTransform, marker.LocalTransform);
        Assert.Null(nodes[3].MeshIndex);
        Assert.Equal(6, Assert.Single(nodes[3].Children));
        Assert.False(nodes[4].Visible);
        Assert.Null(nodes[4].MeshIndex);
        Assert.Null(nodes[5].MeshIndex);
        Assert.Equal(source.Nodes[5].LocalTransform, nodes[5].LocalTransform);
    }

    /// <summary>
    ///     The pose admission refuses a source marker node and admits the lowered document. Controls: the same document
    ///     with the marker declared Transform is admitted as it stands and returned unchanged, and an undefined role is
    ///     not lowered, so the admission still names it.
    /// </summary>
    [Fact]
    public void LoweredRolesPassThePoseAdmissionTheSourceFails()
    {
        var token = TestContext.Current.CancellationToken;
        var source = WithRoles();
        Assert.Equal("Node 1 requires explicit source-role or billboard lowering before legacy interpretation.",
            Assert.Throws<InvalidDataException>(() =>
                ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token)).Message);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(
            WorldSceneSourceLowering.Lower(source, cancellationToken: token).Document, true, token));

        var plain = WithRoles(SceneNodeRole.Transform);
        var unchanged = WorldSceneSourceLowering.Lower(plain, cancellationToken: token);
        Assert.False(unchanged.IsLowered);
        Assert.Equal(0, unchanged.LoweredRoleNodeCount);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(plain, true, token));

        var undefined = WithRoles((SceneNodeRole)99);
        var kept = WorldSceneSourceLowering.Lower(undefined, cancellationToken: token);
        Assert.False(kept.IsLowered);
        Assert.Equal("Node 2 has an undefined source role.", Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(kept.Document, true, token)).Message);
    }

    /// <summary>A null document and cancellation are rejected.</summary>
    [Fact]
    public void ArgumentsAndCancellationAreChecked()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => WorldSceneSourceLowering.Lower(null!, cancellationToken: token));
        Assert.Throws<OperationCanceledException>(() =>
            WorldSceneSourceLowering.Lower(Fixture(), cancellationToken: new CancellationToken(true)));
    }

    /// <summary>
    ///     Each source-form image becomes a legacy PNG of the payload the GLB writer copies, in the writer's order: a
    ///     standard PNG beside a native original, a derivation's PNG when there is no standard payload, a derived image's
    ///     produced PNG, and a PNG original itself; a legacy image is shared, names and extras are kept, and the content is
    ///     the selected payload byte for byte. The source images refuse the copy the native texture preparation makes.
    /// </summary>
    [Fact]
    public void LowersSourceImagesToThePngTheWriterCopies()
    {
        var token = TestContext.Current.CancellationToken;
        var legacy = new SceneImage("legacy", RedPng);
        SceneImage[] images =
        [
            legacy,
            Image("standard", new SceneImageSource("TEXTURE.nnn", Descriptor(), Payload("TEXTURE.nnn", [1, 2, 3]),
                standardPayload: Standard(GreenPng), origin: SceneImageOrigin.SourceReference)),
            Image("recovery", new SceneImageSource("BSI", Descriptor(), Payload("BSI", [4, 5]),
                derivation: Derivation(GreenPng), origin: SceneImageOrigin.SourceReference)),
            Image("derived", new SceneImageSource("png", Descriptor(), null, derivation: Derivation(GreenPng),
                origin: SceneImageOrigin.Derived)),
            Image("original", new SceneImageSource("image/png", Descriptor(), Payload("image/png", GreenPng),
                origin: SceneImageOrigin.SourceReference))
        ];
        var source = WithImages(images);
        Assert.All(images.Skip(1), static image => Assert.Throws<InvalidOperationException>(image.CopyContent));

        var lowering = WorldSceneSourceLowering.Lower(source, "images", token);
        Assert.True(lowering.IsLowered);
        Assert.Equal(4, lowering.LoweredImageCount);
        Assert.Equal(0, lowering.LoweredPrimitiveCount);
        var lowered = lowering.Document.Images;
        Assert.Same(legacy, lowered[0]);
        Assert.Same(source.Meshes[0], lowering.Document.Meshes[0]);
        for (var index = 1; index < lowered.Count; index++)
        {
            Assert.Null(lowered[index].Source);
            Assert.Equal(images[index].Name, lowered[index].Name);
            Assert.Equal(images[index].ExtrasJson, lowered[index].ExtrasJson);
            Assert.Equal(GreenPng, lowered[index].CopyContent());
        }
    }

    /// <summary>
    ///     What a legacy PNG cannot carry exactly is refused, naming the model and image: display transforms,
    ///     premultiplied or auxiliary alpha, a selected DDS payload (the writer converts it; this lowering does not
    ///     decode), and absent content. Control for the selection order: a native original with a DDS standard payload
    ///     and a PNG derivation is refused, because the writer takes the standard payload; the same image with a PNG
    ///     standard payload lowers to the standard bytes, not the derivation's.
    /// </summary>
    [Fact]
    public void RefusesImagesItCannotLowerExactly()
    {
        var token = TestContext.Current.CancellationToken;
        AssertImageRefused(new SceneImageSource("TEXTURE.nnn", Descriptor(), Payload("TEXTURE.nnn", [1]),
            standardPayload: Standard(GreenPng), displayTransforms: [new SceneNormalZReconstruction()],
            origin: SceneImageOrigin.SourceReference), "display transforms", token);
        AssertImageRefused(new SceneImageSource("TEXTURE.nnn", Descriptor(SceneAlphaMeaning.Premultiplied),
            Payload("TEXTURE.nnn", [1]), standardPayload: Standard(GreenPng),
            origin: SceneImageOrigin.SourceReference), "Premultiplied alpha", token);
        AssertImageRefused(new SceneImageSource("TEXTURE.nnn", Descriptor(SceneAlphaMeaning.Auxiliary),
            Payload("TEXTURE.nnn", [1]), standardPayload: Standard(GreenPng),
            origin: SceneImageOrigin.SourceReference), "Auxiliary alpha", token);
        AssertImageRefused(new SceneImageSource("dds", Descriptor(), Payload("dds", [0x44, 0x44, 0x53, 0x20]),
            origin: SceneImageOrigin.SourceReference), "a dds payload", token);
        AssertImageRefused(new SceneImageSource("TEXTURE.nnn", Descriptor(), null, missingReason: "not shipped",
            origin: SceneImageOrigin.SourceReference), "has no content (not shipped)", token);
        AssertImageRefused(new SceneImageSource("TEXTURE.nnn", Descriptor(), Payload("TEXTURE.nnn", [1]),
                standardPayload: new SceneStandardImagePayload(Payload("image/vnd-ms.dds", [0x44]), Descriptor(), "dds",
                    "fixture"), derivation: Derivation(GreenPng), origin: SceneImageOrigin.SourceReference),
            "a image/vnd-ms.dds payload", token);

        var control = WithImages([
            Image("both", new SceneImageSource("TEXTURE.nnn", Descriptor(), Payload("TEXTURE.nnn", [1]),
                standardPayload: Standard(RedPng), derivation: Derivation(GreenPng),
                origin: SceneImageOrigin.SourceReference))
        ]);
        var lowered = WorldSceneSourceLowering.Lower(control, cancellationToken: token).Document.Images[0];
        Assert.Equal(RedPng, lowered.CopyContent());
    }

    /// <summary>Lowers a one-image document expecting a refusal that names the model and image and contains a phrase.</summary>
    /// <param name="source">The image source.</param>
    /// <param name="phrase">A phrase of the refusal.</param>
    /// <param name="token">The test's cancellation.</param>
    /// <summary>
    ///     Equal-valued samplers merge into the first sampler of their value, in first-occurrence order, and every binding
    ///     is remapped (ordinary roles, a source layer and the summary derived from it), with nothing else in a binding or
    ///     a material changed; geometry and images are shared.
    /// </summary>
    [Fact]
    public void MergesEqualValuedSamplersAndRemapsEveryBinding()
    {
        var token = TestContext.Current.CancellationToken;
        var repeat = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        var clamp = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        var mirror = new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.Repeat);
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 2),
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        SceneMaterial[] materials =
        [
            new("first", Vector4.One, new SceneTextureBinding(0, 2), SceneAlphaMode.Mask, .25f, true),
            new("second", new Vector4(.5f), new SceneTextureBinding(0, 4))
            {
                NormalTexture = new SceneTextureBinding(0, 3), NormalScale = 2
            },
            SceneMaterial.FromSource("layered",
                new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [layer])),
            new("bare", Vector4.One)
        ];
        var source = WithSamplers([repeat, clamp, repeat, mirror, clamp], materials);

        var lowering = WorldSceneSourceLowering.Lower(source, "samplers", token);

        Assert.True(lowering.IsLowered);
        Assert.Equal(2, lowering.MergedSamplerCount);
        Assert.Equal(0, lowering.LoweredPrimitiveCount);
        Assert.Equal(0, lowering.LoweredImageCount);
        var lowered = lowering.Document;
        Assert.Equal(new[] { repeat, clamp, mirror }, lowered.Samplers);
        Assert.Same(source.Meshes[0], lowered.Meshes[0]);
        Assert.Same(source.Images[0], lowered.Images[0]);
        Assert.Equal(materials.Select(static material => material.Name),
            lowered.Materials.Select(static material => material.Name));
        Assert.Equal(new SceneTextureBinding(0, 0), lowered.Materials[0].Texture);
        Assert.Equal(SceneAlphaMode.Mask, lowered.Materials[0].AlphaMode);
        Assert.Equal(.25f, lowered.Materials[0].AlphaCutoff);
        Assert.True(lowered.Materials[0].DoubleSided);
        Assert.Equal(new SceneTextureBinding(0, 1), lowered.Materials[1].Texture);
        Assert.Equal(new SceneTextureBinding(0, 2), lowered.Materials[1].NormalTexture);
        Assert.Equal(2, lowered.Materials[1].NormalScale);
        Assert.Equal(new Vector4(.5f), lowered.Materials[1].BaseColor);
        Assert.Equal(new SceneTextureBinding(0, 0), Assert.Single(lowered.Materials[2].Layers).Binding);
        Assert.Equal(materials[2].Texture is { } derived ? derived with { SamplerIndex = 0 } : null,
            lowered.Materials[2].Texture);
        Assert.Null(lowered.Materials[3].Texture);
        Assert.Null(lowered.Materials[3].NormalTexture);
    }

    /// <summary>
    ///     The classic shape: each sub-model keeps its own copy of one sampler value. 321 materials bound to 321 equal
    ///     samplers (Battlespire's first level) leave one sampler that every material shares, so the native stack's
    ///     one-descriptor-table-per-distinct-binding-layout charge falls from 321 tables to one. Control: values that differ
    ///     in a single field are never merged, and a model whose samplers are all distinct is returned as the same instance.
    /// </summary>
    [Fact]
    public void RepeatedCopiesOfOneSamplerCollapseAndDistinctValuesStay()
    {
        var token = TestContext.Current.CancellationToken;
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        var source = WithSamplers(Enumerable.Repeat(sampler, 321).ToArray(),
        [
            .. Enumerable.Range(0, 321).Select(static index =>
                new SceneMaterial("m" + index, Vector4.One, new SceneTextureBinding(0, index)))
        ]);
        Assert.Equal(321,
            source.Materials.Select(static material => material.Texture?.SamplerIndex).Distinct().Count());

        var lowering = WorldSceneSourceLowering.Lower(source, cancellationToken: token);

        Assert.Equal(320, lowering.MergedSamplerCount);
        Assert.Equal(sampler, Assert.Single(lowering.Document.Samplers));
        Assert.All(lowering.Document.Materials, static material => Assert.Equal(0, material.Texture?.SamplerIndex));

        SceneSampler[] distinct =
        [
            sampler, sampler with { MinFilter = SceneTextureFilter.Nearest },
            sampler with { WrapV = SceneTextureWrap.ClampToEdge }
        ];
        var unchanged = WithSamplers(distinct,
        [
            .. Enumerable.Range(0, 3).Select(static index =>
                new SceneMaterial("d" + index, Vector4.One, new SceneTextureBinding(0, index)))
        ]);
        var kept = WorldSceneSourceLowering.Lower(unchanged, cancellationToken: token);
        Assert.False(kept.IsLowered);
        Assert.Same(unchanged, kept.Document);
        Assert.Equal(0, kept.MergedSamplerCount);
    }

    /// <summary>
    ///     Merged models compose as before: the composer rebases each model's bindings by its sampler and image offsets
    ///     through the same material copy the merge uses, so a world of two models carries one sampler per model, each
    ///     model's material bound to its own, and the composed document passes pose admission.
    /// </summary>
    [Fact]
    public void MergedModelsComposeWithEachModelsSamplersRebased()
    {
        var token = TestContext.Current.CancellationToken;
        var repeat = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        var clamp = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge);
        var first = WorldSceneSourceLowering.Lower(WithSamplers([repeat, repeat],
            [new SceneMaterial("a", Vector4.One, new SceneTextureBinding(0, 1))]), cancellationToken: token).Document;
        var second = WorldSceneSourceLowering.Lower(WithSamplers([clamp, clamp, clamp],
            [new SceneMaterial("b", Vector4.One, new SceneTextureBinding(0, 2))]), cancellationToken: token).Document;

        var composition = ModelSceneComposer.Compose("world",
        [
            new ModelScenePlacement("a", first, Matrix4x4.Identity),
            new ModelScenePlacement("b", second, Matrix4x4.CreateTranslation(4, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);

        Assert.Equal(new[] { repeat, clamp }, composition.Document.Samplers);
        Assert.Equal(new SceneTextureBinding(0, 0), composition.Document.Materials[0].Texture);
        Assert.Equal(new SceneTextureBinding(1, 1), composition.Document.Materials[1].Texture);
        Assert.NotNull(ScenePoseEvaluator.CreateInSourceCoordinates(composition.Document, true, token));
    }

    /// <summary>
    ///     Asserts that lowering the supplied image source refuses it with both the world/image identity prefix and the
    ///     expected diagnostic phrase.
    /// </summary>
    /// <param name="source">The image source expected to be unsupported.</param>
    /// <param name="phrase">The ordinal message fragment describing the refusal.</param>
    /// <param name="token">The token forwarded to source lowering.</param>
    private static void AssertImageRefused(SceneImageSource source, string phrase, CancellationToken token)
    {
        var document = WithImages([Image("bad", source)]);
        var failure =
            Assert.Throws<NotSupportedException>(() => WorldSceneSourceLowering.Lower(document, "key", token));
        Assert.StartsWith("World model 'key' image 0 ('bad')", failure.Message, StringComparison.Ordinal);
        Assert.Contains(phrase, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A source image with recognisable extras.</summary>
    /// <param name="name">The image name.</param>
    /// <param name="source">The image source.</param>
    /// <returns>The image.</returns>
    private static SceneImage Image(string name, SceneImageSource source)
    {
        return new SceneImage(name, source, "{\"image\":\"" + name + "\"}");
    }

    /// <summary>A payload in a container.</summary>
    /// <param name="container">The container.</param>
    /// <param name="bytes">The content.</param>
    /// <returns>The payload.</returns>
    private static SceneImagePayload Payload(string container, byte[] bytes)
    {
        return new SceneImagePayload(container, bytes);
    }

    /// <summary>A PNG standard payload.</summary>
    /// <param name="png">The PNG bytes.</param>
    /// <returns>The standard payload.</returns>
    private static SceneStandardImagePayload Standard(byte[] png)
    {
        return new SceneStandardImagePayload(Payload("png", png), Descriptor(), "decoded to PNG", "fixture");
    }

    /// <summary>A frame-0 style derivation carrying a PNG payload.</summary>
    /// <param name="png">The PNG bytes.</param>
    /// <returns>The derivation.</returns>
    private static SceneImageDerivation Derivation(byte[] png)
    {
        return new SceneImageDerivation("fixture.frame0", [], payload: Payload("png", png), descriptor: Descriptor());
    }

    /// <summary>A descriptor declaring only an alpha meaning.</summary>
    /// <param name="alpha">The alpha meaning.</param>
    /// <returns>The descriptor.</returns>
    private static SceneTextureDescriptor Descriptor(SceneAlphaMeaning alpha = SceneAlphaMeaning.Opaque)
    {
        return new SceneTextureDescriptor(alphaMeaning: alpha);
    }

    /// <summary>A one-node document over a plain triangle whose material samples nothing, carrying the given images.</summary>
    /// <param name="images">The images.</param>
    /// <returns>The document.</returns>
    private static ModelDocument WithImages(SceneImage[] images)
    {
        return new ModelDocument("fixture", "images", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [Plain()])],
            images: images);
    }

    /// <summary>A one-node document over a plain triangle with one legacy image and the given samplers and materials.</summary>
    /// <param name="samplers">The samplers.</param>
    /// <param name="materials">The materials, bound to image 0.</param>
    /// <returns>The document.</returns>
    private static ModelDocument WithSamplers(SceneSampler[] samplers, SceneMaterial[] materials)
    {
        return new ModelDocument("fixture", "samplers", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [Plain()])],
            materials, [new SceneImage("texture", RedPng)], samplers);
    }

    /// <summary>Lowers a document expecting a refusal that names the model key and contains a phrase.</summary>
    /// <param name="document">The document.</param>
    /// <param name="phrase">A phrase of the refusal.</param>
    /// <param name="token">The test's cancellation.</param>
    /// <returns>The refusal.</returns>
    private static NotSupportedException AssertRefused(ModelDocument document, string phrase, CancellationToken token)
    {
        var failure =
            Assert.Throws<NotSupportedException>(() => WorldSceneSourceLowering.Lower(document, "key", token));
        Assert.Contains(phrase, failure.Message, StringComparison.Ordinal);
        Assert.StartsWith("World model 'key' mesh 0 primitive 0", failure.Message, StringComparison.Ordinal);
        return failure;
    }

    /// <summary>
    ///     A root over two mesh nodes: the first mesh holds an XnGine-like quad with source forms and quantized normals, a
    ///     flat triangle with flat provenance and zero stored normals, and a plain triangle; the second holds a plain
    ///     triangle. The document carries composition-shaped extras.
    /// </summary>
    /// <returns>The document.</returns>
    private static ModelDocument Fixture()
    {
        SceneVertex[] triangle =
        [
            new(new Vector3(0, 0, 0), Vector3.Zero, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 0, 0), Vector3.Zero, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.Zero, Vector4.One, Vector2.UnitY)
        ];
        var flat = new ScenePrimitive("flat", triangle, [0, 1, 2], 0, normalMode: SceneNormalMode.Flat)
            { NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Flat) };
        return new ModelDocument("fixture", "block", [new SceneDefinition("main", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2]),
                new SceneNode("planes", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("plain", Matrix4x4.CreateTranslation(3, 0, 0), meshIndex: 1)
            ],
            [
                new SceneMesh("planes", [Quad(QuadNormals, true), flat, Plain()], "{\"mesh\":true}"),
                new SceneMesh("plain", [Plain()])
            ], [new SceneMaterial("flat", Vector4.One)], sourceIdentity: "fixture:block", extrasJson: Extras,
            units: SceneUnits.Unknown);
    }

    /// <summary>
    ///     A level-shaped document whose nodes declare roles: the root (no role) over a joint, a marker in TRS form, a
    ///     collision node with a child, a hidden helper and a no-draw node, each but the marker
    ///     with the plain mesh, and the collision node's child (no role).
    /// </summary>
    /// <param name="markerRole">The marker node's role; every other role is lowered only when this one is Marker.</param>
    /// <returns>The document.</returns>
    private static ModelDocument WithRoles(SceneNodeRole markerRole = SceneNodeRole.Marker)
    {
        var lowered = markerRole == SceneNodeRole.Marker;

        // <summary>Keeps the requested semantic role only when the surrounding fixture uses its marker role; otherwise substitutes Transform.</summary>
        // <param name="role">The role for a non-marker fixture node.</param>
        // <returns>The requested role or the neutral Transform control.</returns>
        SceneNodeRole Other(SceneNodeRole role)
        {
            return lowered ? role : SceneNodeRole.Transform;
        }

        var markerTrs = new SceneTrs(new Vector3(4, 0, -2), Quaternion.CreateFromYawPitchRoll(0.5f, 0, 0), Vector3.One);
        return new ModelDocument("fixture", "level", [new SceneDefinition("main", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2, 3, 4, 5]),
                new SceneNode("joint", Matrix4x4.Identity, meshIndex: 0) { Role = Other(SceneNodeRole.Joint) },
                new SceneNode("marker", markerTrs) { Role = markerRole },
                new SceneNode("collision", Matrix4x4.Identity, [6], 0) { Role = Other(SceneNodeRole.Collision) },
                new SceneNode("helper", Matrix4x4.Identity, meshIndex: 0)
                    { Role = Other(SceneNodeRole.Helper), Visible = false },
                new SceneNode("nodraw", Matrix4x4.CreateTranslation(0, 2, 0), meshIndex: 0)
                    { Role = Other(SceneNodeRole.NoDraw) },
                new SceneNode("child", Matrix4x4.CreateTranslation(1, 0, 0), meshIndex: 0)
            ],
            [new SceneMesh("plain", [Plain()])], [new SceneMaterial("flat", Vector4.One)]);
    }

    /// <summary>A one-node, one-mesh document over a primitive.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="extras">The document extras, or null.</param>
    /// <returns>The document.</returns>
    private static ModelDocument Single(ScenePrimitive primitive, string? extras = null)
    {
        return new ModelDocument("fixture", "single", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("flat", Vector4.One)], extrasJson: extras);
    }

    /// <summary>
    ///     A planar quad as an XnGine reader keeps it: two triangles over four vertices, and, with source forms, one
    ///     four-corner face, point identities, a face-corner texel stream, a face plane stream and authored provenance.
    /// </summary>
    /// <param name="normals">The four stored vertex normals.</param>
    /// <param name="sourceForms">Whether to declare the source forms.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Quad(Vector3[] normals, bool sourceForms)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, -2), normals[0], new Vector4(1, .5f, .25f, 1), new Vector2(0, 0)),
            new(new Vector3(1, -1, -2), normals[1], new Vector4(1, .5f, .25f, 1), new Vector2(1, 0)),
            new(new Vector3(1, 1, -2), normals[2], new Vector4(1, .5f, .25f, 1), new Vector2(1, 1)),
            new(new Vector3(-1, 1, -2), normals[3], new Vector4(1, .5f, .25f, 1), new Vector2(0, 1))
        ];
        var quad = new ScenePrimitive("quad", vertices, QuadIndices, 0, extrasJson: "{\"plane\":7}");
        if (!sourceForms)
        {
            return quad;
        }

        byte[] texels = [0, 0, 0, 0, 64, 0, 0, 0, 64, 0, 64, 0, 0, 0, 64, 0];
        byte[] plane = [7, 0, 0, 0];
        return new ScenePrimitive("quad", vertices, QuadIndices, 0, extrasJson: "{\"plane\":7}")
        {
            Faces = new SceneFaceList([4], [0, 1, 2, 3]),
            PointIndices = new ScenePointIndices(4, [0, 1, 2, 3]),
            Attributes =
            [
                new SceneAttributeStream("xngine.uv16", "xngine.texel16", SceneAttributeDomain.FaceCorner,
                    SceneAttributeComponentType.Int16, 2, 4, texels),
                new SceneAttributeStream("xngine.plane", "xngine.plane-ordinal", SceneAttributeDomain.Face,
                    SceneAttributeComponentType.Int32, 1, 1, plane)
            ],
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
    }

    /// <summary>A plain triangle with unit normals and no source form.</summary>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Plain()
    {
        return new ScenePrimitive("plain", [
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(-1, -1, -3)),
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(1, -1, -3)),
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(0, 1, -3))
        ], [0, 1, 2]);
    }
}
