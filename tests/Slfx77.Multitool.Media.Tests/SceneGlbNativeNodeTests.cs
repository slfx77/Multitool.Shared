using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks full rest matrices through actual export/import, hierarchy evaluation and bounded malformed input.</summary>
public sealed class SceneGlbNativeNodeTests
{
    /// <summary>Shear and singular scale remain authored matrices through repeated native GLB interchange.</summary>
    /// <param name="singular">Whether one authored axis has zero scale.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactMatricesAndChildPlacementSurvive(bool singular)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Scene(singular);
        var imported = SceneGlbImporter.Read(Encode(source), "reopened", "actual:glb", cancellationToken: token);
        var again = SceneGlbImporter.Read(Encode(imported), "again", cancellationToken: token);
        foreach (var document in new[] { imported, again })
        {
            Assert.Null(document.Nodes[0].LocalTrs);
            Assert.Equal(source.Nodes[0].LocalTransform, document.Nodes[0].LocalTransform);
            Assert.Equal(source.Nodes[0].Children, document.Nodes[0].Children);
            Assert.Equal("same", document.Nodes[0].Name);
            Assert.Equal("same", document.Nodes[1].Name);
            var evaluator = new ScenePoseEvaluator(document, token);
            var pose = evaluator.CreateWorkspace(0, token);
            evaluator.EvaluateRest(pose, token);
            Assert.Equal(source.Nodes[1].LocalTransform * source.Nodes[0].LocalTransform, pose.WorldMatrices.Span[1]);
        }

        Assert.Equal("actual:glb", imported.SourceIdentity);
        Assert.Contains("sourceRest", imported.Nodes[0].ExtrasJson, StringComparison.Ordinal);
    }

    /// <summary>Ambiguous overrides and invalid affine data fail before a scene is returned.</summary>
    /// <param name="kind">One independently malformed protocol condition.</param>
    [Theory]
    [InlineData("duplicate")]
    [InlineData("node")]
    [InlineData("transform")]
    [InlineData("nonaffine")]
    [InlineData("shape")]
    [InlineData("misplaced")]
    public void ConflictingRestMetadataIsMalformed(string kind)
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene(false)), root =>
        {
            var protocol = root["extras"]!["multitoolNodeMatrices"]!;
            var entries = protocol["nodes"]!.AsArray();
            switch (kind)
            {
                case "duplicate": entries.Add(entries[0]!.DeepClone()); break;
                case "node": entries[0]!["node"] = 99; break;
                case "transform": root["nodes"]![0]!["translation"] = new JsonArray(1, 0, 0); break;
                case "nonaffine": entries[0]!["matrix"]![3] = 1; break;
                case "shape": entries[0]!["matrix"] = new JsonArray(1); break;
                case "misplaced": root["nodes"]![0]!["extras"]!["multitoolNodeMatrices"] = protocol.DeepClone(); break;
            }
        });
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, kind,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A newer version is explicit unsupported behavior, while duplicate known declarations are malformed.</summary>
    [Fact]
    public void RevisionsAndDuplicateProtocolKeysDoNotSilentlyOverride()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Encode(Scene(false));
        var newer = GlbImportFixture.Edit(original, root => root["extras"]!["multitoolNodeMatrices"]!["version"] = 3);
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(newer, "revision", cancellationToken: token));
        var length = BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(12));
        var json = Encoding.UTF8.GetString(original, 20, length);
        const string key = "\"multitoolNodeMatrices\":";
        var duplicate =
            GlbImportFixture.ReplaceJson(original, json.Replace(key, key + "null," + key, StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(duplicate, "duplicate", cancellationToken: token));
    }

    /// <summary>Protocol arrays obey the same collection ceiling as ordinary schema arrays.</summary>
    [Fact]
    public void NestedProtocolCollectionsRemainBounded()
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene(false)), root =>
        {
            var entries = root["extras"]!["multitoolNodeMatrices"]!["nodes"]!.AsArray();
            var value = entries[0]!.DeepClone();
            while (entries.Count < 17)
            {
                entries.Add(value.DeepClone());
            }
        });
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "over budget",
            limits: new SceneGlbImportLimits { MaximumCollectionCount = 16 },
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("collection limit", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Builds two duplicate-name nodes whose child position depends on the complete affine parent.</summary>
    private static ModelDocument Scene(bool singular)
    {
        var rest = Matrix4x4.Identity;
        rest.M12 = 3;
        rest.M41 = 7;
        if (singular)
        {
            rest.M11 = 0;
        }

        return new ModelDocument("fixture", "native rest", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("same", rest, [1], extrasJson: "{\"sourceRest\":17}"),
            new SceneNode("same", Matrix4x4.CreateTranslation(2, 1, 0))
        ], []);
    }

    /// <summary>Uses the production viewer export intent because interchange deliberately cannot simplify raw affine matrices.</summary>
    private static byte[] Encode(ModelDocument document)
    {
        return GltfExporter.Encode(
            SceneGltfBuilder.Build(document, GltfExportIntent.Viewer, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }
}
