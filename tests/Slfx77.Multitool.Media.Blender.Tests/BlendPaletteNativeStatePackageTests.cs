// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the palette native-target revision through real package planning and zip serialization.</summary>
public sealed class BlendPaletteNativeStatePackageTests
{
    private const string Payload = "{ \"sourceName\" : \"same\", \"ordinal\": 1, \"ordinal\": 2 }";

    /// <summary>
    ///     Palette native targets require their schema while animation metadata selects its newer schema; existing
    ///     evaluation, facing and reflection data remain intact.
    /// </summary>
    /// <param name="existingVersion">The construction or evaluation revision required before palette native rows are added.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task PaletteNativeTargetsSelectRequiredVersionWithoutChangingExistingEvaluation(int existingVersion)
    {
        using var tree = new BlendTestTree();
        using var original =
            await BlendTestPackage.WriteAsync(tree, Document(existingVersion, false), name: "original.zip");
        using var package =
            await BlendTestPackage.WriteAsync(tree, Document(existingVersion, true), name: "palette.zip");

        Assert.Equal(
            existingVersion == 4 ? BlenderPackageManifest.AnimationSourceMetadataPackageVersion : existingVersion,
            original.Root.GetProperty("packageVersion").GetInt32());
        if (existingVersion == 4)
        {
            Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
                original.Root.GetProperty("evaluationVersion").GetInt32());
        }
        else if (existingVersion < 5)
        {
            Assert.False(original.Root.TryGetProperty("evaluationVersion", out _));
        }
        else
        {
            Assert.Equal(2, original.Root.GetProperty("evaluationVersion").GetInt32());
        }

        Assert.Equal(
            existingVersion == 4
                ? BlenderPackageManifest.AnimationSourceMetadataPackageVersion
                : BlenderPackageManifest.PaletteNativeStatePackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(existingVersion is 3 or 4 ? existingVersion : 2,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.Equal(original.Root.GetProperty("nodes").GetRawText(), package.Root.GetProperty("nodes").GetRawText());
        Assert.Equal(original.Root.GetProperty("skins").GetRawText(), package.Root.GetProperty("skins").GetRawText());
        if (existingVersion == 3)
        {
            Assert.Equal(1.000004f, package.Root.GetProperty("skins")[0].GetProperty("inverseBinds")[0][0].GetSingle());
        }

        if (existingVersion == 4)
        {
            Assert.Equal(original.Root.GetProperty("animations").GetRawText(),
                package.Root.GetProperty("animations").GetRawText());
            foreach (var name in original.Names.Where(name => name.StartsWith("streams/", StringComparison.Ordinal)))
            {
                Assert.Equal(original.Read(name), package.Read(name));
            }
        }

        if (existingVersion == 7)
        {
            Assert.Equal(original.Root.GetProperty("reflectedFaces").GetRawText(),
                package.Root.GetProperty("reflectedFaces").GetRawText());
        }
        else
        {
            Assert.False(package.Root.TryGetProperty("reflectedFaces", out _));
        }

        var native = package.Root.GetProperty("nativeStates");
        Assert.Equal(2, native.GetArrayLength());
        Assert.Equal("Palette", native[0].GetProperty("target").GetProperty("kind").GetString());
        Assert.Equal(1, native[0].GetProperty("target").GetProperty("index").GetInt32());
        Assert.Equal(0, native[1].GetProperty("target").GetProperty("index").GetInt32());
        Assert.Equal("fixture.palette", native[0].GetProperty("kind").GetString());
        Assert.Equal(17, native[0].GetProperty("version").GetInt32());
        Assert.Equal(Payload, native[0].GetProperty("payload").GetRawText());
        Assert.Equal("archive:3", native[0].GetProperty("sourceLocation").GetProperty("sourceIdentity").GetString());
        Assert.Equal("palette:second",
            native[0].GetProperty("sourceLocation").GetProperty("elementIdentity").GetString());
        Assert.True(native[0].GetProperty("hasRawContent").GetBoolean());
        Assert.Equal(3, native[0].GetProperty("rawByteLength").GetInt32());
        Assert.False(native[0].TryGetProperty("rawContent", out _));
        Assert.False(package.Root.TryGetProperty("palettes", out _));
        // The source snapshot retains each typed palette, so the rows are carrier Metadata, never Dropped.
        var retained = package.Root.GetProperty("fidelity").EnumerateArray()
            .Where(row => row.GetProperty("featureId").GetString() == "source/palette").ToArray();
        Assert.Equal(2, retained.Length);
        Assert.All(retained, row => Assert.Equal("Metadata", row.GetProperty("outcome").GetString()));
        Assert.All(retained,
            row => Assert.Equal(BlendReasonCodes.PaletteSourceCarrier, row.GetProperty("reasonCode").GetString()));
        int[] expectedIndices = [0, 1];
        Assert.Equal(expectedIndices,
            retained.Select(row => row.GetProperty("target").GetProperty("index").GetInt32()));
        Assert.Equal(1, package.Root.GetProperty("sourceSnapshotSchemaVersion").GetInt32());
        using var snapshot =
            JsonDocument.Parse(package.Read(package.Root.GetProperty("sourceSnapshotPath").GetString()!));
        Assert.Equal(2, snapshot.RootElement.GetProperty("document").GetProperty("palettes").GetArrayLength());
    }

    /// <summary>Creates each established package route with typed palettes and optionally ordered palette native rows.</summary>
    private static ModelDocument Document(int version, bool native)
    {
        var billboard = version is 5 or 6 or 7
            ? new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null,
                Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
                version == 5 ? new Vector3(1, 1, 0) : null)
            : null;
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            skinInfluences: version == 3 ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null);
        var palette = new ScenePalette("same", ScenePaletteEncoding.Unknown, "opaque", null, [],
            new ScenePaletteRule("source.unknown", SceneValueProvenance.Unknown));
        byte[] raw = [1, 7, 255];
        return new ModelDocument("fixture", "palette native states", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                        meshIndex: 0, skinIndex: version == 3 ? 0 : null)
                    { Billboard = billboard }
            ], [new SceneMesh("mesh", [primitive])],
            animations: version == 4
                ?
                [
                    new SceneAnimation("move", [], transformTracks:
                        [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])])
                ]
                : [],
            skins: version == 3 ? [new SceneSkin("rounded", [0], [Matrix4x4.CreateScale(1.000004f)])] : [],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp,
            nativeStates: native
                ?
                [
                    new SceneNativeState(new SceneElementRef(SceneElementKind.Palette, 1), "fixture.palette", 17,
                        Payload,
                        new SceneSourceLocation("archive:3", "palette:second", 29, 3), raw),
                    new SceneNativeState(new SceneElementRef(SceneElementKind.Palette, 0), "fixture.palette", 18, "{}")
                ]
                : [],
            palettes: [palette, palette])
        {
            ReflectedFaces = version == 7
                ? new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.ReverseEngineered,
                    " exact reflection evidence ")
                : null
        };
    }
}
