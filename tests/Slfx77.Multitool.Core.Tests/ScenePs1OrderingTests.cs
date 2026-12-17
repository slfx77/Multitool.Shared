// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     PS1 ordering keys equal NeversoftMultitool's (PsxSceneOrdering.Key at 15eff26e) for the same faces, and a
///     document's ordering records are complete, of one rule and on rigid primitives.
/// </summary>
public sealed class ScenePs1OrderingTests
{
    private static readonly SceneMaterialRule Provenance =
        new("ps1-ordering.fixture", SceneValueProvenance.Assumed, "synthetic fixture");

    private static readonly ScenePs1OrderingRule Rule = new(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry);

    /// <summary>The defaults are the console's table and NMT's far-entry policy, with the sky behind every far entry.</summary>
    [Fact]
    public void TheDefaultsAreTheConsolesTableAndNmtsFarEntries()
    {
        Assert.Equal(4096, Rule.EntryCount);
        Assert.Equal(2, Rule.EntryShift);
        Assert.Equal(0x3FFF, Rule.TableReach);
        Assert.Equal(0x7FFF, Rule.BackgroundDepth);
        Assert.Equal(3967, Rule.FarEntries);
        Assert.Equal(8063, Rule.BackgroundEntry);
        Assert.Equal(8063, ScenePs1OrderingRule.MaximumEntry);
        Assert.Equal(ScenePs1OrderingCornerDepth.FarthestCorner, Rule.CornerDepth);
    }

    /// <summary>
    ///     The literal keys are NMT's arithmetic on the same faces (eye at the origin looking down +Z, 16 raw units per
    ///     document unit), computed outside Shared.
    /// </summary>
    [Theory]
    [InlineData(25, 25, 25, 25, 0, 7, 0f, 13107207u)] // raw 400: entry 100
    [InlineData(25, 25, 25, 25, 64, 7, 0f, 15204359u)] // biased 464: entry 116
    [InlineData(10, 25.5f, 12, 3, 0, 3, 0f, 13369347u)] // the farthest corner, raw 408: entry 102
    [InlineData(25, 25, 25, 25, 0, 7, 10f, 18350087u)] // placed 10 units deeper, raw 560: entry 140
    [InlineData(2500, 2500, 2500, 2500, 0, 9, 0f, 579993609u)] // raw 40000, past the reach: far entry 4425
    [InlineData(1e6f, 1e6f, 1e6f, 1e6f, 0, 9, 0f, 870055945u)] // far entry 6638
    [InlineData(-10, -10, -10, -10, 0, 1, 0f, 1u)] // negative, clamped to entry 0
    public void KeysEqualNmtsForTheSameFaces(float z0, float z1, float z2, float z3, int bias, int rank, float placed,
        uint expected)
    {
        var world = Matrix4x4.CreateTranslation(0, 0, placed);

        Assert.Equal(expected, Rule.Key(Quad(z0, z1, z2, z3), world, bias, rank, false, Vector3.Zero, Vector3.UnitZ));
    }

    /// <summary>A build without the clamp sends a negative biased depth to the last entry.</summary>
    [Fact]
    public void AnUnclampedBuildSendsANegativeDepthToTheLastEntry()
    {
        var rule = new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.LastEntry);

        Assert.Equal(536739841u,
            rule.Key(Quad(-10, -10, -10, -10), Matrix4x4.Identity, 0, 1, false, Vector3.Zero, Vector3.UnitZ));
    }

    /// <summary>The sky sits at 0x7FFF: in the console's last entry it takes the sky entry, otherwise its own.</summary>
    [Fact]
    public void TheSkyTakesTheSkyEntryWhereTheConsolePaintsItFirst()
    {
        var corners = Quad(1, 1, 1, 1);

        Assert.Equal(1056964607u,
            Rule.Key(corners, Matrix4x4.Identity, 0, ScenePs1OrderingRule.RankLimit - 1, true, Vector3.Zero, Vector3.UnitZ));
        Assert.Equal(418250757u, Rule.Key(corners, Matrix4x4.Identity, -20000, 5, true, Vector3.Zero, Vector3.UnitZ));
    }

    /// <summary>Zero far entries keeps the console's single last entry for faces past the reach.</summary>
    [Fact]
    public void ZeroFarEntriesKeepsTheConsolesLastEntry()
    {
        var rule = new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry, farEntries: 0);
        var key = rule.Key(Quad(2500, 2500, 2500, 2500), Matrix4x4.Identity, 0, 9, false, Vector3.Zero, Vector3.UnitZ);

        Assert.Equal(4095u, key >> ScenePs1OrderingRule.RankBits);
        Assert.Equal(4096, rule.BackgroundEntry);
    }

    /// <summary>Depths rise with the key, stay normal and stay below one at the largest key.</summary>
    [Fact]
    public void DepthsFollowTheKeyBelowOne()
    {
        var largest = (uint)ScenePs1OrderingRule.MaximumEntry << ScenePs1OrderingRule.RankBits |
                      (uint)(ScenePs1OrderingRule.RankLimit - 1);

        Assert.True(float.IsNormal(ScenePs1OrderingRule.Depth(0)));
        Assert.True(ScenePs1OrderingRule.Depth(1) > ScenePs1OrderingRule.Depth(0));
        Assert.True(ScenePs1OrderingRule.Depth(largest) < 1f);
        Assert.True(ScenePs1OrderingRule.Depth(largest) > ScenePs1OrderingRule.Depth(largest - 1));
    }

    /// <summary>A rule outside the key and a record whose streams disagree are refused.</summary>
    [Fact]
    public void ARuleOrRecordOutsideTheKeyIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry, farEntries: 3968));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry, backgroundEntry: 8062));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePs1OrderingRule(Provenance, 0, ScenePs1OrderingNegativeDepth.FirstEntry));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry, entryShift: 4));
        Assert.Throws<ArgumentException>(() => new ScenePs1Ordering(Rule, Quad(1, 1, 1, 1), [0, 0], [0, 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePs1Ordering(Rule, Quad(1, 1, 1, 1), [0], [ScenePs1OrderingRule.RankLimit]));
        Assert.Throws<ArgumentException>(() => new ScenePs1Ordering(Rule, Quad(float.NaN, 1, 1, 1), [0], [0]));
    }

    /// <summary>Equal rules from different instances order one document.</summary>
    [Fact]
    public void ACompleteOrderedDocumentPasses()
    {
        var other = new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.FirstEntry);

        Assert.Empty(ScenePs1GpuValidation.Check(Document(Record(Rule), Record(other))));
        // Raw 400 at rank 0: entry 100.
        Assert.Equal(13107200u,
            Record(Rule, 25).Key(0, Matrix4x4.Identity, false, Vector3.Zero, Vector3.UnitZ));
    }

    /// <summary>Ordering is all or nothing, covers every triangle, keeps one rule and stays off skinned geometry.</summary>
    [Fact]
    public void IncompleteOrMixedOrderingIsRefused()
    {
        var clamped = new ScenePs1OrderingRule(Provenance, 16, ScenePs1OrderingNegativeDepth.LastEntry);
        var two = new ScenePs1Ordering(Rule, [.. Quad(1, 1, 1, 1), .. Quad(1, 1, 1, 1)], [0, 0], [0, 1]);

        Assert.Contains(ScenePs1GpuValidation.Check(Document(Record(Rule), null)),
            static problem => problem.Contains("has no PS1 ordering", StringComparison.Ordinal));
        Assert.Contains(ScenePs1GpuValidation.Check(Document(Record(Rule), two)),
            static problem => problem.Contains("2 PS1 ordering records for 1 triangles", StringComparison.Ordinal));
        Assert.Contains(ScenePs1GpuValidation.Check(Document(Record(Rule), Record(clamped))),
            static problem => problem.Contains("another PS1 ordering-table rule", StringComparison.Ordinal));
        Assert.Contains(ScenePs1GpuValidation.Check(Document(Record(Rule), Record(Rule), programs: false)),
            static problem => problem.Contains("without PS1 GPU programs", StringComparison.Ordinal));
    }

    /// <summary>The model dump writes the record with its rule; the streams go through the dump's list converter.</summary>
    [Fact]
    public void TheDumpCarriesTheRecordAndItsRule()
    {
        using var dump = ModelDumpJsonTestHelper.Dump(Document(Record(Rule, 25), Record(Rule)));
        var ordering = dump.RootElement.GetProperty("document").GetProperty("meshes")[0].GetProperty("primitives")[0]
            .GetProperty("ps1Ordering");

        Assert.Equal(ScenePs1Ordering.CornerValues, ordering.GetProperty("corners").GetArrayLength());
        Assert.Equal(25f, ordering.GetProperty("corners")[2].GetSingle());
        Assert.Equal(0, ordering.GetProperty("ranks")[0].GetInt32());
        Assert.Equal(8063, ordering.GetProperty("rule").GetProperty("backgroundEntry").GetInt32());
    }

    /// <summary>A winding flip keeps each triangle's place, so the record stays with the primitive.</summary>
    [Fact]
    public void ReplacedIndicesOfTheSameCountKeepTheRecord()
    {
        var primitive = Document(Record(Rule), Record(Rule)).Meshes[0].Primitives[0];

        Assert.Same(primitive.Ps1Ordering, primitive.WithTriangleIndices([0, 2, 1]).Ps1Ordering);
        Assert.Same(primitive.Ps1Ordering, primitive.WithMaterialIndex(1).Ps1Ordering);
        Assert.Null(primitive.WithTriangleIndices([0, 2, 1, 0, 1, 2]).Ps1Ordering);
    }

    private static float[] Quad(float z0, float z1, float z2, float z3) =>
        [0, 0, z0, 1, 0, z1, 1, 1, z2, 0, 1, z3];

    private static ScenePs1Ordering Record(ScenePs1OrderingRule rule, float depth = 1) =>
        new(rule, Quad(depth, depth, depth, depth), [0], [0]);

    private static ModelDocument Document(ScenePs1Ordering? first, ScenePs1Ordering? second, bool programs = true)
    {
        var program = new ScenePs1GpuProgram(Provenance, SceneTextureCoordinateInterpolation.ScreenLinear, true, true);

        SceneMaterial Material(string name)
        {
            return programs
                ? SceneMaterial.FromSource(name,
                    new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, null) { Ps1Gpu = program })
                : new SceneMaterial(name, Vector4.One);
        }

        ScenePrimitive Primitive(int material, ScenePs1Ordering? ordering)
        {
            SceneVertex[] vertices =
            [
                new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ];
            return new ScenePrimitive("triangle", vertices, [0, 1, 2], material)
            {
                Attributes = [Stream(ScenePs1GpuProgram.PacketColorSemantic, 4), Stream(ScenePs1GpuProgram.PrimitiveFlagsSemantic, 3)],
                Ps1Ordering = ordering
            };
        }

        return new ModelDocument("fixture", "ps1-ordering", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Primitive(0, first), Primitive(1, second)])],
            [Material("first"), Material("second")], [], []);
    }

    private static SceneAttributeStream Stream(string semantic, int components) =>
        new(semantic, semantic, SceneAttributeDomain.Vertex, SceneAttributeComponentType.Float32, components, 3,
            new byte[3 * components * 4]);
}
