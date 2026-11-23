using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     The manifest mirrors the document graph and the streams equal the document after the declared conversions
///     (plan §1.10, hop C).
/// </summary>
public sealed class BlendPackageManifestTests
{
    private static readonly float[] MorphDelta = [0f, 0f, 0.25f];

    /// <summary>The typed view-depth contract survives package serialization without becoming raw depth bias or geometry.</summary>
    [Fact]
    public async Task ViewDepthOffsetRoundTripsAsExactSourceMetadata()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(viewDepthOffset: new SceneViewDepthOffset(.9984, -.0016, -.00008));
        var source = BlendTestScenes.WithMaterial(BlendTestScenes.WithState("view-depth", state));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var renderState = package.Root.GetProperty("materials")[0].GetProperty("renderState");
        var offset = renderState.GetProperty("viewDepthOffset");
        Assert.Equal(.9984, offset.GetProperty("perspectiveScale").GetDouble());
        Assert.Equal(-.0016, offset.GetProperty("perspectiveOffset").GetDouble());
        Assert.Equal(-.00008, offset.GetProperty("orthographicOffset").GetDouble());
        Assert.False(renderState.TryGetProperty("depth", out _));
        var bytes = package.Read("manifest.json");
        var manifest = JsonSerializer.Deserialize(bytes, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        Assert.NotNull(manifest);
        var typed = Assert.IsType<BlenderPackageViewDepthOffsetManifest>(manifest.Materials[0].RenderState
            ?.ViewDepthOffset);
        Assert.Equal(.9984, typed.PerspectiveScale);
        Assert.Equal(-.0016, typed.PerspectiveOffset);
        Assert.Equal(-.00008, typed.OrthographicOffset);
        Assert.Equal(bytes,
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest));
        using var snapshot = JsonDocument.Parse(package.Read("source/model-document.json"));
        var sourceOffset = snapshot.RootElement.GetProperty("document").GetProperty("materials")[0]
            .GetProperty("renderState").GetProperty("viewDepthOffset");
        Assert.Equal(.9984, sourceOffset.GetProperty("perspectiveScale").GetDouble());
        Assert.Equal(-.0016, sourceOffset.GetProperty("perspectiveOffset").GetDouble());
        Assert.Equal(-.00008, sourceOffset.GetProperty("orthographicOffset").GetDouble());
    }

    /// <summary>The manifest deserializes through the source-generated context and serializes back to the same bytes.</summary>
    [Fact]
    public async Task ManifestRoundTripsThroughTheSourceGeneratedContext()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich());
        var bytes = package.Read("manifest.json");
        var manifest = JsonSerializer.Deserialize(bytes, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        Assert.NotNull(manifest);
        Assert.Equal(bytes,
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest));
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal("rich", package.Root.GetProperty("name").GetString());
        Assert.Equal(BlendTestScenes.SourceFormat, package.Root.GetProperty("sourceFormat").GetString());
        Assert.Equal(BlendTestScenes.SourceIdentity, package.Root.GetProperty("sourceIdentity").GetString());
    }

    /// <summary>
    ///     Counts and names mirror the document: nodes, meshes, primitives, materials, images, skins, layer sets and the
    ///     fidelity rows.
    /// </summary>
    [Fact]
    public async Task ManifestMirrorsTheDocumentGraph()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.Rich();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var root = package.Root;
        Assert.Equal(document.Nodes.Count, root.GetProperty("nodes").GetArrayLength());
        Assert.Equal(document.Meshes.Count, root.GetProperty("meshes").GetArrayLength());
        Assert.Equal(document.Materials.Count, root.GetProperty("materials").GetArrayLength());
        Assert.Equal(document.Images.Count, root.GetProperty("images").GetArrayLength());
        Assert.Equal(document.Skins.Count, root.GetProperty("skins").GetArrayLength());
        Assert.Equal(document.LayerSets.Count, root.GetProperty("layerSets").GetArrayLength());
        Assert.Equal(document.Nodes.Select(node => node.Name),
            root.GetProperty("nodes").EnumerateArray().Select(node => node.GetProperty("name").GetString()));
        Assert.Equal("{\"z\":1,\"a\":[1,2]}", root.GetProperty("nodes")[1].GetProperty("extras").GetRawText());
        var morphWeights = root.GetProperty("meshes")[1].GetProperty("morphWeights").EnumerateArray()
            .Select(value => value.GetSingle());
        Assert.Equal([0.25f, 0.5f], morphWeights);
        Assert.Equal(document.NifDefaultUnits().MetersPerUnit,
            root.GetProperty("units").GetProperty("metersPerUnit").GetDouble());
        Assert.Equal(document.Units!.Provenance.ToString(),
            root.GetProperty("units").GetProperty("provenance").GetString(), true);
        Assert.NotEmpty(root.GetProperty("fidelity").EnumerateArray());
        var skin = root.GetProperty("skins")[0];
        Assert.Equal(0, skin.GetProperty("inverseBinds").GetArrayLength());
        Assert.Equal(SceneSkinBindMode.JointLocalIdentity.ToString(), skin.GetProperty("bindMode").GetString(), true);
    }

    /// <summary>
    ///     Every stream equals the document after the declared conversions: positions, indices, faces, points, UVs, raw
    ///     colors, six influences, morphs and attributes.
    /// </summary>
    [Fact]
    public async Task StreamsEqualTheDocumentAfterDeclaredConversions()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.Rich();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var vertices = BlendTestScenes.QuadVertices();

        Assert.Equal(vertices.SelectMany(vertex => new[] { vertex.Position.X, vertex.Position.Y, vertex.Position.Z }),
            package.Floats(BlendTestPackage.Stream(0, 0, "position")));
        Assert.Equal(vertices.SelectMany(vertex => new[] { vertex.Normal.X, vertex.Normal.Y, vertex.Normal.Z }),
            package.Floats(BlendTestPackage.Stream(0, 0, "normal")));
        Assert.Equal(BlendTestScenes.QuadIndices, package.Ints(BlendTestPackage.Stream(0, 0, "indices")));
        Assert.Equal([4], package.Ints(BlendTestPackage.Stream(0, 0, "faces.sizes")));
        Assert.Equal([0, 1, 2, 3], package.Ints(BlendTestPackage.Stream(0, 0, "faces.corners")));
        Assert.Equal([0, 1, 2, 3], package.Ints(BlendTestPackage.Stream(0, 0, "points")));
        for (var set = 0; set < 3; set++)
        {
            var expected = set == 0
                ? vertices.SelectMany(vertex => new[] { vertex.TexCoord.X, vertex.TexCoord.Y })
                : document.Meshes[0].Primitives[0].AdditionalTextureCoordinates[set - 1].Values
                    .SelectMany(uv => new[] { uv.X, uv.Y });
            Assert.Equal(expected,
                package.Floats(BlendTestPackage.Stream(0, 0, "uv" + set.ToString(CultureInfo.InvariantCulture))));
        }

        Assert.False(package.Has(BlendTestPackage.Stream(0, 0, "uv3")));

        Assert.Equal(
            vertices.SelectMany(vertex => new[] { vertex.Color.X, vertex.Color.Y, vertex.Color.Z, vertex.Color.W }),
            package.Floats(BlendTestPackage.Stream(2, 0, "color")));
        Assert.Equal(Enumerable.Repeat(0, 24), package.Ints(BlendTestPackage.Stream(2, 0, "skin.joints")));
        Assert.Equal(Enumerable.Range(0, 24).Select(index => index % 6 == 0 ? 1f : 0f),
            package.Floats(BlendTestPackage.Stream(2, 0, "skin.weights")));
        Assert.Equal(6,
            package.Root.GetProperty("meshes")[2].GetProperty("primitives")[0].GetProperty("influences")
                .GetProperty("influencesPerVertex").GetInt32());

        Assert.Equal(vertices.SelectMany(vertex =>
        {
            var p = vertex.Position + Vector3.UnitZ;
            return new[] { p.X, p.Y, p.Z };
        }), package.Floats(BlendTestPackage.Stream(1, 0, "morph_0000.positions")));
        Assert.Equal(Enumerable.Repeat(MorphDelta, 4).SelectMany(delta => delta),
            package.Floats(BlendTestPackage.Stream(1, 0, "morph_0001.deltas")));
        Assert.False(package.Has(BlendTestPackage.Stream(1, 0, "morph_0000.deltas")));
        Assert.False(package.Has(BlendTestPackage.Stream(1, 0, "morph_0001.positions")));

        var attributes = document.Meshes[0].Primitives[0].Attributes;
        Assert.Equal(attributes[0].CopyContent(), package.Read(BlendTestPackage.Stream(0, 0, "attr_0000")));
        Assert.Equal(attributes[1].CopyContent(), package.Read(BlendTestPackage.Stream(0, 0, "attr_0001")));
        var attributeManifest =
            package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes");
        Assert.Equal(2, attributeManifest.GetArrayLength());
        Assert.Equal("bmt_face_flags", attributeManifest[1].GetProperty("name").GetString());
        Assert.Equal(2, attributeManifest[1].GetProperty("byteStride").GetInt32());
        Assert.Equal(SceneAttributeDomain.Face.ToString(), attributeManifest[1].GetProperty("domain").GetString(),
            true);
        Assert.Equal(SceneColorEncoding.UnsignedShortNormalized.ToString(),
            package.Root.GetProperty("meshes")[2].GetProperty("primitives")[0].GetProperty("colorEncoding").GetString(),
            true);
    }

    /// <summary>
    ///     Images are stored once by digest with a real extension; the legacy PNG is hashed once; the missing image has
    ///     an entry but no file.
    /// </summary>
    [Fact]
    public async Task ImagesAreStoredOnceByDigestAndMissingImagesHaveNoFile()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.Rich();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var imageEntries = package.Names.Where(name => name.StartsWith("images/", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, imageEntries.Count);

        var sharedSha = document.Images[0].Source!.Original!.Sha256;
        Assert.Equal(sharedSha, document.Images[1].Source!.Original!.Sha256);
        Assert.Contains("images/" + sharedSha + ".png", imageEntries);
        Assert.Equal(document.Images[0].Source!.Original!.CopyContent(), package.Read("images/" + sharedSha + ".png"));

        var legacyBytes = document.Images[2].CopyContent();
        var legacySha = Convert.ToHexStringLower(SHA256.HashData(legacyBytes));
        Assert.Contains("images/" + legacySha + ".png", imageEntries);
        Assert.Equal(legacyBytes, package.Read("images/" + legacySha + ".png"));

        var ddxSha = document.Images[4].Source!.StandardPayload!.Payload.Sha256;
        Assert.Contains("images/" + ddxSha + ".dds", imageEntries);

        var manifestImages = package.Root.GetProperty("images").EnumerateArray().ToList();
        Assert.Equal(5, manifestImages.Count);
        Assert.Equal(sharedSha, manifestImages[0].GetProperty("sha256").GetString());
        Assert.Equal(sharedSha, manifestImages[1].GetProperty("sha256").GetString());
        Assert.Equal(legacySha, manifestImages[2].GetProperty("sha256").GetString());
        Assert.Equal("not found in any archive", manifestImages[3].GetProperty("missing").GetString());
        Assert.False(manifestImages[3].TryGetProperty("sha256", out _));
        Assert.Equal(ddxSha, manifestImages[4].GetProperty("sha256").GetString());
        Assert.DoesNotContain(imageEntries, name => name.Contains("missing", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The control: flipping one face corner changes the corner stream and nothing in the position stream.</summary>
    [Fact]
    public async Task FlippingOneFaceCornerChangesOnlyTheCornerStream()
    {
        using var tree = new BlendTestTree();
        using var original = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich(), name: "original.zip");
        using var flipped =
            await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich([0, 1, 3, 2]), name: "flipped.zip");
        Assert.NotEqual(original.Ints(BlendTestPackage.Stream(0, 0, "faces.corners")),
            flipped.Ints(BlendTestPackage.Stream(0, 0, "faces.corners")));
        Assert.Equal([0, 1, 3, 2], flipped.Ints(BlendTestPackage.Stream(0, 0, "faces.corners")));
        Assert.Equal(original.Floats(BlendTestPackage.Stream(0, 0, "position")),
            flipped.Floats(BlendTestPackage.Stream(0, 0, "position")));
        Assert.NotEqual(original.Bytes, flipped.Bytes);
    }
}
