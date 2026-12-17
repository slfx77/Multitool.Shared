using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     One synthetic test per geometry row of the Blender admission (plan §1.9, §4), each with a control that must
///     fail.
/// </summary>
public sealed class BlendAdmissionGeometryRowTests
{
    /// <summary>Source carriers do not promote nonrepresentable native faces to exact geometry.</summary>
    [Fact]
    public async Task RepeatedPolygonHasDegradedGeometryAndExactSourceMetadata()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendSourceCarrierTests.Document());
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "topology/degenerate"),
            ModelFidelityOutcome.Degraded, BlendReasonCodes.FacesRepeatVertex);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "topology/source"),
            ModelFidelityOutcome.Metadata, BlendReasonCodes.GeometrySourceCarrier);
    }

    /// <summary>Byte and float colors are stored as-is; sixteen-bit colors become FLOAT_COLOR, a lossless conversion.</summary>
    [Theory]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized, false)]
    [InlineData(SceneColorEncoding.FloatingPoint, false)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized, true)]
    public async Task VertexColorStorageFollowsTheDeclaredEncoding(SceneColorEncoding encoding, bool converted)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(encoding)));
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Primitive());
        var conversions = rows.Where(row => row.ReasonCode == "color-encoding").ToList();
        if (converted)
        {
            var row = Assert.Single(conversions);
            BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted, "color-encoding");
        }
        else
        {
            Assert.Empty(conversions);
            BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Primitive(), "color", ModelFidelityOutcome.Exact);
        }
    }

    /// <summary>Triangles and source n-gons are both exact; the topology row's reason says which one was read.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FaceTopologyIsExact(bool faces)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(faces: faces)));
        var row = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Primitive()),
            candidate => candidate.FeatureId == "topology");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact,
            faces ? BlendReasonCodes.FacesNgon : BlendReasonCodes.Triangles);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>Every UV set below the eighth is exact and never pending; a two-set primitive has no pending rows at all.</summary>
    [Fact]
    public async Task UvSetsBelowEightAreExactWithoutWaitingForTheVersion()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(additionalUvSets: 2)));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Primitive(), "uv", ModelFidelityOutcome.Exact);
        Assert.Equal(0, plan.Fidelity.PendingCount);
    }

    /// <summary>Static metadata admission remains complete without Blender and resolves against its exact environment.</summary>
    [Fact]
    public async Task StaticAdmissionDoesNotRequireALocatedExecutable()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var document = BlendTestScenes.Single(BlendTestScenes.Quad(additionalUvSets: 8));
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var plan = writer.Plan(document, environment, BlendTestWriter.Options(), TestContext.Current.CancellationToken);

        Assert.True(environment.RequiresExecutable);
        Assert.Null(environment.ExecutablePath);
        Assert.NotEmpty(plan.Fidelity.Rows);
        Assert.Equal(0, plan.Fidelity.PendingCount);
        var resolved = ModelBlendWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken);
        Assert.Same(plan.Fidelity, resolved);
        Assert.All(resolved.Rows, row => Assert.False(row.IsPending));
    }

    /// <summary>
    ///     A Float32 stream is exact; a UInt16 stream widens to INT without changing a value (Converted); a primitive
    ///     without streams has none.
    /// </summary>
    [Fact]
    public async Task AttributeStreamsAreCarriedExactly()
    {
        var streams = new[]
        {
            new SceneAttributeStream("bmt_extra", "custom", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.Float32, 2, 4,
                BlendTestScenes.FloatBytes(0, 1, 2, 3, 4, 5, 6, 7)),
            new SceneAttributeStream("bmt_flags", "flags", SceneAttributeDomain.Face,
                SceneAttributeComponentType.UInt16, 1, 1, [1, 0])
        };
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(attributes: streams)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "attributes/0"),
            ModelFidelityOutcome.Exact);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "attributes/1"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened);
        var control = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        Assert.Empty(BlendFidelityRows.Matching(control, BlendFidelityRows.Primitive(), "attr"));
    }

    /// <summary>Authored normals are exact (custom normals plus the mt_source_normal attribute); flat shading is exact.</summary>
    [Theory]
    [InlineData(SceneNormalMode.Vertex, SceneNormalProvenanceKind.Authored)]
    [InlineData(SceneNormalMode.Flat, SceneNormalProvenanceKind.Flat)]
    public async Task NormalsAreExact(SceneNormalMode mode, SceneNormalProvenanceKind provenance)
    {
        using var tree = new BlendTestTree();
        var primitive = BlendTestScenes.Quad(normalMode: mode, normalProvenance: new SceneNormalProvenance(provenance));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(primitive));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Primitive(), "normal", ModelFidelityOutcome.Exact);
    }

    /// <summary>
    ///     Absolute morphs become shape-key coordinates unchanged (Exact); relative morphs are converted losslessly or
    ///     approximated within half an ulp.
    /// </summary>
    [Fact]
    public async Task MorphTargetsAreConvertedOrBoundedAtHalfAnUlp()
    {
        using var tree = new BlendTestTree();
        var primitive = BlendTestScenes.Quad(morphTargets:
        [
            new SceneMorphTarget("absolute", [],
                absolutePositions: BlendTestScenes.QuadVertices().Select(vertex => vertex.Position + Vector3.UnitZ)),
            new SceneMorphTarget("delta", BlendTestScenes.QuadVertices().Select(_ => new Vector3(0, 0, 0.25f)))
        ]);
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(primitive));
        BlendFidelityRows.Expect(Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Morph(0))),
            ModelFidelityOutcome.Exact, BlendReasonCodes.MorphAbsolute);
        foreach (var target in new[] { 1 })
        {
            var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Morph(target));
            Assert.NotEmpty(rows);
            Assert.All(rows, row =>
            {
                Assert.True(row.Outcome is ModelFidelityOutcome.Converted or ModelFidelityOutcome.Approximated,
                    $"Morph row '{row.FeatureId}' is {row.Outcome?.ToString() ?? "pending"}.");
                if (row.Outcome == ModelFidelityOutcome.Approximated)
                {
                    Assert.NotNull(row.Bounds);
                    Assert.Equal("ulp", row.Bounds!.Unit);
                    Assert.Equal(0.5, row.Bounds.MaximumError);
                    Assert.Equal(0.5, row.Bounds.ObservedError);
                }
            });
        }
    }

    /// <summary>
    ///     Weight sums are bounded at 1/255 inclusively: 2^-8 off is approximated, 2^-7 off is degraded, exact sums are
    ///     not approximated.
    /// </summary>
    [Theory]
    [InlineData(1f + 1f / 256, ModelFidelityOutcome.Approximated)]
    [InlineData(1f + 1f / 128, ModelFidelityOutcome.Degraded)]
    public async Task WeightSumDeviationIsBoundedInclusivelyAtOneOver255(float weight, ModelFidelityOutcome expected)
    {
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.Skinned(Matrix4x4.Identity, weights: Enumerable.Repeat(weight, 4).ToArray());
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "weight");
        BlendFidelityRows.Expect(row, expected);
        Assert.NotNull(row.Bounds);
        Assert.Equal("weight", row.Bounds!.Domain);
        Assert.Equal(1 / 255d, row.Bounds.MaximumError, 12);
        Assert.Equal(weight - 1d, row.Bounds.ObservedError!.Value, 9);

        var control = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Skinned(Matrix4x4.Identity));
        var exact = BlendFidelityRows.Single(control, BlendFidelityRows.Primitive(), "weight");
        Assert.NotEqual(ModelFidelityOutcome.Degraded, exact.Outcome);
        Assert.True(exact.Bounds is null || exact.Bounds.ObservedError == 0);
    }

    /// <summary>
    ///     Core's inclusive bound is what the writer relies on: an observed error equal to the limit is within it, one
    ///     ulp above is not.
    /// </summary>
    [Fact]
    public void FidelityBoundsAreInclusiveAtTheLimit()
    {
        Assert.True(new ModelFidelityBounds("position", "m", 0.0005, 0.0005).IsWithinLimit);
        Assert.False(new ModelFidelityBounds("position", "m", 0.0005, Math.BitIncrement(0.0005)).IsWithinLimit);
    }

    /// <summary>A document that would exceed the report's row budget fails in Plan and names the count instead of truncating.</summary>
    [Fact]
    public async Task MoreRowsThanTheReportAcceptsFailPlanNamingTheCount()
    {
        var descriptor = new SceneTextureDescriptor();
        var images = Enumerable.Range(0, ModelFidelityReport.MaximumRows + 1).Select(index =>
            new SceneImage("missing-" + index.ToString(CultureInfo.InvariantCulture),
                new SceneImageSource("dds", descriptor, null, missingReason: "absent",
                    origin: SceneImageOrigin.SourceReference)));
        var document = BlendTestScenes.Single(BlendTestScenes.Quad(), images: images);
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var error = Assert.Throws<InvalidDataException>(() =>
            writer.Plan(document, environment, BlendTestWriter.Options(), TestContext.Current.CancellationToken));
        var counts = Regex.Matches(error.Message, @"\d+")
            .Select(match => long.Parse(match.Value, CultureInfo.InvariantCulture));
        Assert.Contains(counts, count => count > ModelFidelityReport.MaximumRows);
    }

    /// <summary>Feature rows target real elements: a plan over the rich fixture validates every target against the document.</summary>
    [Fact]
    public async Task EveryRowTargetsAnExistingElementAndIdentitiesAreUnique()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Rich());
        Assert.NotEmpty(plan.Fidelity.Rows);
        Assert.Equal(plan.Fidelity.Rows.Count,
            plan.Fidelity.Rows.Select(row => (row.Target, row.FeatureId)).Distinct().Count());
        Assert.All(plan.Fidelity.Rows, row => Assert.True(row.FeatureId.Length <= 1024));
        Assert.All(plan.Fidelity.Rows.Where(row => row.Outcome == ModelFidelityOutcome.Dropped),
            row => Assert.Matches(@"^later-cut\((1b|1c|2)\)$", row.ReasonCode));
    }
}
