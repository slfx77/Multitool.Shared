// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded GLB fidelity summaries without discarding source identities or measured losses.</summary>
public sealed class ModelGltfFidelitySummaryTests
{
    private const int RepeatedCount = 2300;
    private static readonly string RepeatedDescription = new('r', 220);

    /// <summary>A retail-shaped morph domain publishes compact evidence while retaining every row in the operation result.</summary>
    [Fact]
    public async Task SeventyFramesAcrossNineteenPrimitivesKeepCompleteWriterEvidence()
    {
        var source = Source(70, 19, absolute: true);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-fidelity-summary-").FullName;
        try
        {
            var path = Path.Combine(directory, "morphs.glb");
            var result =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
            var morphRows = result.Fidelity.Rows.Where(row => row.Target.Kind == SceneElementKind.MorphTarget)
                .ToArray();
            Assert.Equal(19 * 70 * 2, morphRows.Length);
            var graph = ModelRoot.Load(path);
            var carrier = graph.Extras!["multitoolFidelity"]!;
            AssertSummary(carrier, result.Fidelity.Rows.Count);
            Assert.Equal(result.Fidelity.Rows.Count, RepresentedCount(carrier));
            var mesh = Assert.Single(graph.LogicalMeshes);
            Assert.Equal(19, mesh.Primitives.Count);
            Assert.All(mesh.Primitives, primitive => Assert.Equal(70, primitive.MorphTargetsCount));
            for (var primitive = 0; primitive < 19; primitive++)
            {
                var identity = new SceneElementRef(SceneElementKind.MorphTarget, 0, primitive, 69);
                var last = Assert.Single(morphRows,
                    row => row.Target == identity && row.FeatureId == "geometry/morph-positions");
                Assert.True(last.Bounds!.ObservedError > 0);
                var retained =
                    Assert.Single(carrier["rows"]!.AsArray(), row => Matches(row!, identity, last.FeatureId))!;
                Assert.Equal(last.Outcome!.ToString(), retained["outcome"]!.GetValue<string>());
                Assert.Equal(last.Bounds.MaximumError, retained["bounds"]!["maximumError"]!.GetValue<double>());
                Assert.Equal(last.Bounds.ObservedError, retained["bounds"]!["observedError"]!.GetValue<double>());
                Assert.NotNull(source.Meshes[0].Primitives[primitive].MorphTargets[69].AbsolutePositions);
                Assert.Empty(source.Meshes[0].Primitives[primitive].MorphTargets[69].PositionDeltas);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Small carriers retain the existing per-row schema and do not gain summary-only version fields.</summary>
    [Fact]
    public void SmallCarrierRetainsOriginalSchema()
    {
        var graph = Graph();
        ModelFidelityRow[] rows = [Row(0), Row(1)];
        ModelGltfCarriers.Apply(graph, Source(2), rows, TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        Assert.Null(carrier["schemaVersion"]);
        Assert.Null(carrier["mode"]);
        Assert.Null(carrier["groups"]);
        Assert.Null(carrier["sourceRowCount"]);
        Assert.Equal(2, carrier["rows"]!.AsArray().Count);
    }

    /// <summary>
    ///     Grouping retains sparse target identity and the worst known error rather than averaging or filling missing
    ///     ordinals.
    /// </summary>
    [Fact]
    public void SparseRangesRetainExactIdentityAndWorstBound()
    {
        var rows = RepeatedRows().ToList();
        int[] targets = [RepeatedCount, RepeatedCount + 1, RepeatedCount + 4, RepeatedCount + 8, RepeatedCount + 9];
        for (var index = 0; index < targets.Length; index++)
        {
            rows.Add(
                Row(targets[index], "sparse", bounds: new ModelFidelityBounds("position", "meters", 1, index / 8d)));
        }

        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(RepeatedCount + 10), rows, TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Count);
        var group = Assert.Single(carrier["groups"]!.AsArray(),
            item => item!["featureId"]!.GetValue<string>() == "sparse")!;
        Assert.Equal(5, group["targets"]!["count"]!.GetValue<int>());
        Assert.Equal(targets, ExpandedTargets(group));
        Assert.Equal(3, group["targets"]!["morphTargetRanges"]!.AsArray().Count);
        Assert.Equal(1d, group["bounds"]!["maximumError"]!.GetValue<double>());
        Assert.Equal(.5d, group["bounds"]!["observedError"]!.GetValue<double>());
        Assert.Equal(rows.Count, RepresentedCount(carrier));

        var reordered = Graph();
        ModelGltfCarriers.Apply(reordered, Source(RepeatedCount + 10), rows.AsEnumerable().Reverse().ToArray(),
            TestContext.Current.CancellationToken);
        Assert.Equal(carrier.ToJsonString(), reordered.Extras!["multitoolFidelity"]!.ToJsonString());
    }

    /// <summary>Every semantic grouping boundary remains separate, including unknown measurements and nested mesh identity.</summary>
    [Fact]
    public void GroupingDoesNotMergeDifferentClaimsOrDomains()
    {
        var rows = RepeatedRows().ToList();
        const int variants = 13;
        for (var variant = 0; variant < variants; variant++)
        {
            for (var item = 0; item < 2; item++)
            {
                var bounds = variant == 7
                    ? null
                    : new ModelFidelityBounds(variant == 3 ? "other domain" : "position",
                        variant == 4 ? "other unit" : "meters", variant == 2 ? 2 : 1,
                        variant == 6 ? null : item == 0 ? .25 : .75);
                rows.Add(Row(RepeatedCount + variant * 2 + item, variant == 9 ? "other feature" : "partition",
                    variant == 5 ? "Different claim." : "Same claim.", bounds,
                    variant == 12 ? null :
                    variant == 1 ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
                    variant == 8 ? "other.reason" : "test.reason", variant == 11 ? 1 : 0,
                    variant == 10 ? 1 : 0));
            }
        }

        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(RepeatedCount + variants * 2, 2, 2), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Count);
        var groups = carrier["groups"]!.AsArray().Where(item => item!["featureId"]!.GetValue<string>() != "repeated")
            .ToArray();
        Assert.Equal(variants, groups.Length);
        for (var variant = 0; variant < variants; variant++)
        {
            var first = rows[RepeatedCount + variant * 2];
            var group = Assert.Single(groups,
                item => ExpandedTargets(item!).Contains(first.Target.MorphTargetIndex!.Value))!;
            Assert.Equal(2, group["targets"]!["count"]!.GetValue<int>());
            Assert.Equal(first.Target.Index, group["targets"]!["index"]!.GetValue<int>());
            Assert.Equal(first.Target.PrimitiveIndex, group["targets"]!["primitiveIndex"]!.GetValue<int>());
            Assert.Equal(first.FeatureId, group["featureId"]!.GetValue<string>());
            Assert.Equal(first.ReasonCode, group["reasonCode"]!.GetValue<string>());
            Assert.Equal(first.Description, group["description"]!.GetValue<string>());
            Assert.Equal(first.Outcome?.ToString() ?? "Pending", group["outcome"]!.GetValue<string>());
            if (first.Bounds is null)
            {
                Assert.Null(group["bounds"]);
            }
            else
            {
                Assert.Equal(first.Bounds.Domain, group["bounds"]!["domain"]!.GetValue<string>());
                Assert.Equal(first.Bounds.Unit, group["bounds"]!["unit"]!.GetValue<string>());
                Assert.Equal(first.Bounds.MaximumError, group["bounds"]!["maximumError"]!.GetValue<double>());
                if (first.Bounds.ObservedError is null)
                {
                    Assert.Null(group["bounds"]!["observedError"]);
                }
                else
                {
                    Assert.Equal(.75d, group["bounds"]!["observedError"]!.GetValue<double>());
                }
            }
        }

        Assert.Equal(rows.Count, RepresentedCount(carrier));
    }

    /// <summary>Invalid identities after an oversized prefix still fail validation before replacing root extras.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SummaryCannotHideDuplicateOrOutOfDomainTargets(bool duplicate)
    {
        var rows = RepeatedRows().ToList();
        rows.Add(duplicate ? rows[0] : Row(RepeatedCount));
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();
        Assert.Throws<ArgumentException>(() => ModelGltfCarriers.Apply(graph, Source(RepeatedCount), rows,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>Unique claims cannot be compressed, and cancellation never publishes a partially prepared summary.</summary>
    [Fact]
    public void UncompressibleEvidenceAndCancellationPreserveGraph()
    {
        var source = Source(RepeatedCount);
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();
        var uniqueRows = Enumerable.Range(0, RepeatedCount)
            .Select(index => Row(index, description: new string('r', 2048) + index)).ToArray();
        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, source, uniqueRows,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, graph.Extras!.ToJsonString());
        var partialCompression = uniqueRows.Concat(RepeatedRows()).ToArray();
        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, source, partialCompression,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, graph.Extras!.ToJsonString());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfCarriers.Apply(graph, source, RepeatedRows(), cancellation.Token));
        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>Retail-shaped per-primitive evidence fits without changing targets, Unicode text or existing group schemas.</summary>
    /// <param name="primitiveCount">The number of primitives, including a domain larger than the fixed row reservation can fit.</param>
    /// <param name="includeElementGroup">Whether the final reservation includes a compact material declaration.</param>
    [Theory]
    [InlineData(878, false)]
    [InlineData(878, true)]
    [InlineData(1450, false)]
    [InlineData(1450, true)]
    public void ManyPrimitivesRetainEveryClaimAfterJsonReservation(int primitiveCount, bool includeElementGroup)
    {
        var description = new string('r', 200) + " \u00e9 \u6f22 \U00010400 <>&\"\\\n";
        var bounds = new ModelFidelityBounds("position \u00e9", "m\"", 1, .25);
        var rows = Enumerable.Range(0, primitiveCount).SelectMany(primitive =>
            Enumerable.Range(0, 3).Select(feature => new ModelFidelityRow(
                new SceneElementRef(SceneElementKind.Primitive, 0, primitive), "geometry/" + feature,
                ModelFidelityOutcome.Exact, "geometry.retained", description, bounds))).ToList();
        if (includeElementGroup)
        {
            rows.Add(ElementRow(SceneElementKind.Material, 0));
            rows.Add(ElementRow(SceneElementKind.Material, 1));
        }

        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(0, primitiveCount, materialCount: 2), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        var retained = carrier["rows"]!.AsArray();
        Assert.Equal(primitiveCount * 3, retained.Count);
        for (var index = 0; index < retained.Count; index++)
        {
            var row = retained[index]!;
            var original = rows[index];
            Assert.True(Matches(row, original.Target, original.FeatureId));
            Assert.Equal(original.Description, row["description"]!.GetValue<string>());
            Assert.Equal(original.Outcome!.ToString(), row["outcome"]!.GetValue<string>());
            Assert.Equal(original.ReasonCode, row["reasonCode"]!.GetValue<string>());
            Assert.Equal(bounds.Domain, row["bounds"]!["domain"]!.GetValue<string>());
            Assert.Equal(bounds.Unit, row["bounds"]!["unit"]!.GetValue<string>());
            Assert.Equal(bounds.MaximumError, row["bounds"]!["maximumError"]!.GetValue<double>());
            Assert.Equal(bounds.ObservedError, row["bounds"]!["observedError"]!.GetValue<double>());
        }

        if (includeElementGroup)
        {
            AssertSummary(carrier, rows.Count, 3);
            Assert.Equal(rows.Count, RepresentedCount(carrier));
            Assert.Equal(new[] { 0, 1 }, ExpandedIndices(Assert.Single(carrier["groups"]!.AsArray())!));
        }
        else
        {
            Assert.Null(carrier["schemaVersion"]);
            Assert.Null(carrier["groups"]);
        }

        Assert.InRange(Encoding.UTF8.GetByteCount(graph.Extras.ToJsonString()), 1,
            ModelGltfCarriers.MaximumMetadataBytes);
    }

    /// <summary>Escaping can exceed the carrier limit even when the source UTF-8 text fits; rejection remains atomic.</summary>
    /// <param name="character">A non-ASCII or HTML-sensitive character that default JSON encoding must escape.</param>
    [Theory]
    [InlineData('\u6f22')]
    [InlineData('<')]
    public void EscapedTextOverBudgetPreservesExistingExtras(char character)
    {
        const int count = 700;
        var description = new string(character, 1100);
        Assert.True((long)Encoding.UTF8.GetByteCount(description) * count < ModelGltfCarriers.MaximumMetadataBytes);
        Assert.True((long)JsonEncodedText.Encode(description).EncodedUtf8Bytes.Length * count >
                    ModelGltfCarriers.MaximumMetadataBytes);
        var rows = Enumerable.Range(0, count).Select(primitive => ElementRow(SceneElementKind.Primitive, 0,
            description, primitive: primitive)).ToArray();
        var graph = Graph();
        var before = graph.Extras!.ToJsonString();
        Assert.Throws<NotSupportedException>(() => ModelGltfCarriers.Apply(graph, Source(0, count), rows,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, graph.Extras!.ToJsonString());
    }

    /// <summary>
    ///     Repeated claims over other target kinds group only when the morph-only summary cannot fit: one schema-3 group with
    ///     exact sparse index ranges, a different claim on a skipped index kept as its own row, every row still represented.
    /// </summary>
    [Fact]
    public void RepeatedElementClaimsGroupByIndexRangesAsSchemaThree()
    {
        int[] skipped = [7, 8, 900];
        var grouped = Enumerable.Range(0, RepeatedCount).Where(index => !skipped.Contains(index)).ToArray();
        var rows = grouped.Select(index => ElementRow(SceneElementKind.Material, index)).ToList();
        rows.Add(ElementRow(SceneElementKind.Material, 7, "Different claim."));
        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(1, materialCount: RepeatedCount), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Count, 3);
        var group = Assert.Single(carrier["groups"]!.AsArray())!;
        Assert.Equal("Material", group["targets"]!["kind"]!.GetValue<string>());
        Assert.Null(group["targets"]!["index"]);
        Assert.Null(group["targets"]!["morphTargetRanges"]);
        Assert.Equal(grouped.Length, group["targets"]!["count"]!.GetValue<int>());
        Assert.Equal(grouped, ExpandedIndices(group));
        Assert.Equal(3, group["targets"]!["indexRanges"]!.AsArray().Count);
        var single = Assert.Single(carrier["rows"]!.AsArray())!;
        Assert.Equal(7, single["target"]!["index"]!.GetValue<int>());
        Assert.Equal("Different claim.", single["description"]!.GetValue<string>());
        Assert.Equal(rows.Count, RepresentedCount(carrier));
    }

    /// <summary>A morph summary that fits keeps its schema-2 form; repeated element claims beside it stay single rows.</summary>
    [Fact]
    public void MorphSummaryThatFitsKeepsSchemaTwoAndSingleElementRows()
    {
        var rows = RepeatedRows().ToList();
        rows.Add(ElementRow(SceneElementKind.Material, 0, "Same claim."));
        rows.Add(ElementRow(SceneElementKind.Material, 1, "Same claim."));
        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(RepeatedCount, materialCount: 2), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Count);
        Assert.All(carrier["groups"]!.AsArray(),
            group => Assert.Equal("MorphTarget", group!["targets"]!["kind"]!.GetValue<string>()));
        Assert.Equal(2, carrier["rows"]!.AsArray()
            .Count(row => row!["target"]!["kind"]!.GetValue<string>() == "Material"));
        Assert.Equal(rows.Count, RepresentedCount(carrier));
    }

    /// <summary>
    ///     A primitive group keeps one primitive index and ranges over meshes, and the source-normal provenance both splits
    ///     groups and travels with each one.
    /// </summary>
    [Fact]
    public void PrimitiveGroupsKeepPrimitiveIndexAndNormalProvenance()
    {
        const string feature = "geometry/source-normal-provenance";
        var half = RepeatedCount / 2;
        var rows = Enumerable.Range(0, RepeatedCount)
            .Select(mesh => ElementRow(SceneElementKind.Primitive, mesh, feature: feature, primitive: 0)).ToArray();
        var graph = Graph();
        ModelGltfCarriers.Apply(graph, ProvenanceSource(RepeatedCount, half), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Length, 3);
        var groups = carrier["groups"]!.AsArray();
        Assert.Equal(2, groups.Count);
        Assert.All(groups, group =>
        {
            Assert.Equal("Primitive", group!["targets"]!["kind"]!.GetValue<string>());
            Assert.Equal(0, group["targets"]!["primitiveIndex"]!.GetValue<int>());
        });
        var authored = Assert.Single(groups,
            group => group!["sourceNormalProvenance"]!["kind"]!.GetValue<string>() == "Authored")!;
        Assert.Equal(Enumerable.Range(0, half), ExpandedIndices(authored));
        var derived = Assert.Single(groups,
            group => group!["sourceNormalProvenance"]!["kind"]!.GetValue<string>() == "DerivedSmooth")!;
        Assert.Equal("test.smooth", derived["sourceNormalProvenance"]!["ruleId"]!.GetValue<string>());
        Assert.Equal(Enumerable.Range(half, RepeatedCount - half), ExpandedIndices(derived));
        Assert.Equal(rows.Length, RepresentedCount(carrier));
    }

    /// <summary>
    ///     Degraded materials with render state retain their individual declarations when the serialized records fit.
    ///     The same claims on materials without render state still group.
    /// </summary>
    [Fact]
    public void RenderStateMaterialsNeverGroup()
    {
        var rows = Enumerable.Range(0, RepeatedCount)
            .Select(index => ElementRow(SceneElementKind.Material, index)).ToArray();
        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(1, materialCount: RepeatedCount, renderState: true), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        Assert.Null(carrier["groups"]);
        Assert.Equal(rows.Length, carrier["rows"]!.AsArray().Count);
        var states = graph.Extras["multitoolRenderState"]!.AsArray();
        Assert.Equal(rows.Length, states.Count);
        Assert.Equal(Enumerable.Range(0, rows.Length),
            states.Select(state => state!["target"]!["index"]!.GetValue<int>()));
        Assert.InRange(Encoding.UTF8.GetByteCount(graph.Extras.ToJsonString()), 1,
            ModelGltfCarriers.MaximumMetadataBytes);

        ModelGltfCarriers.Apply(graph, Source(1, materialCount: RepeatedCount), rows,
            TestContext.Current.CancellationToken);
        AssertSummary(graph.Extras!["multitoolFidelity"]!, rows.Length, 3);
    }

    /// <summary>
    ///     Claims that differ only in a per-target SHA-256 (a produced image's payload hash) group under one template; the
    ///     tokens are kept in target order, so every original description is rebuilt exactly. A description that already
    ///     holds the placeholder text is compared exactly and stays apart (the control).
    /// </summary>
    [Fact]
    public void HashedClaimsGroupUnderOneTemplateAndRebuildExactly()
    {
        var rows = Enumerable.Range(0, RepeatedCount).Select(index => ElementRow(SceneElementKind.Image, index,
            RepeatedDescription + " Selected SHA-256: " + Hash(index) + ". Original SHA-256: absent.")).ToList();
        rows.Add(ElementRow(SceneElementKind.Image, RepeatedCount,
            "Literal " + ModelGltfFidelitySummary.HashPlaceholder));
        rows.Add(ElementRow(SceneElementKind.Image, RepeatedCount + 1,
            "Literal " + ModelGltfFidelitySummary.HashPlaceholder));
        var graph = Graph();
        ModelGltfCarriers.Apply(graph, Source(1, imageCount: RepeatedCount + 2), rows,
            TestContext.Current.CancellationToken);
        var carrier = graph.Extras!["multitoolFidelity"]!;
        AssertSummary(carrier, rows.Count, 3);
        var groups = carrier["groups"]!.AsArray();
        Assert.Equal(2, groups.Count);
        var hashed = Assert.Single(groups, group => group!["descriptionValues"] is not null)!;
        Assert.Equal(RepeatedCount, hashed["targets"]!["count"]!.GetValue<int>());
        Assert.Equal(ModelGltfFidelitySummary.HashPlaceholder,
            hashed["descriptionValues"]!["placeholder"]!.GetValue<string>());
        var template = hashed["description"]!.GetValue<string>();
        var values = hashed["descriptionValues"]!["values"]!.AsArray();
        var indices = ExpandedIndices(hashed);
        Assert.Equal(indices.Length, values.Count);
        for (var position = 0; position < indices.Length; position++)
        {
            var rebuilt = template;
            foreach (var token in values[position]!.AsArray())
            {
                var at = rebuilt.IndexOf(ModelGltfFidelitySummary.HashPlaceholder, StringComparison.Ordinal);
                rebuilt = rebuilt[..at] + token!.GetValue<string>() +
                          rebuilt[(at + ModelGltfFidelitySummary.HashPlaceholder.Length)..];
            }

            Assert.Equal(rows[indices[position]].Description, rebuilt);
        }

        var literal = Assert.Single(groups, group => group!["descriptionValues"] is null)!;
        Assert.Equal("Literal " + ModelGltfFidelitySummary.HashPlaceholder, literal["description"]!.GetValue<string>());
        Assert.Equal(rows.Count, RepresentedCount(carrier));
    }

    /// <summary>
    ///     Counts original rows represented by singletons and compact groups without equating groups with source
    ///     features.
    /// </summary>
    /// <param name="carrier">The emitted summarized fidelity object.</param>
    /// <returns>The exact represented source-row count.</returns>
    private static int RepresentedCount(JsonNode carrier)
    {
        return carrier["rows"]!.AsArray().Count +
               carrier["groups"]!.AsArray().Sum(group => group!["targets"]!["count"]!.GetValue<int>());
    }

    /// <summary>Checks the explicit version boundary and complete source-row count of a summarized carrier.</summary>
    /// <param name="carrier">The emitted fidelity object.</param>
    /// <param name="count">The complete original report size.</param>
    /// <param name="schema">The expected schema: 2 for morph groups only, 3 once element groups are present.</param>
    private static void AssertSummary(JsonNode carrier, int count, int schema = 2)
    {
        Assert.Equal(schema, carrier["schemaVersion"]!.GetValue<int>());
        Assert.Equal("Summarized", carrier["mode"]!.GetValue<string>());
        Assert.Equal(count, carrier["sourceRowCount"]!.GetValue<int>());
        Assert.NotEmpty(carrier["groups"]!.AsArray());
    }

    /// <summary>Expands inclusive compact ranges independently to detect invented gaps or lost last targets.</summary>
    /// <param name="group">One emitted morph-target evidence group.</param>
    /// <returns>Every represented target ordinal in stored order.</returns>
    private static int[] ExpandedTargets(JsonNode group)
    {
        return group["targets"]!["morphTargetRanges"]!.AsArray()
            .SelectMany(range => Enumerable.Range(range![0]!.GetValue<int>(),
                range[1]!.GetValue<int>() - range[0]!.GetValue<int>() + 1))
            .ToArray();
    }

    /// <summary>Expands an element group's inclusive index ranges.</summary>
    /// <param name="group">One emitted element evidence group.</param>
    /// <returns>Every represented target index in stored order.</returns>
    private static int[] ExpandedIndices(JsonNode group)
    {
        return group["targets"]!["indexRanges"]!.AsArray()
            .SelectMany(range => Enumerable.Range(range![0]!.GetValue<int>(),
                range[1]!.GetValue<int>() - range[0]!.GetValue<int>() + 1))
            .ToArray();
    }

    /// <summary>Matches an ungrouped row by the original complete nested source identity.</summary>
    /// <param name="row">An emitted singleton fidelity row.</param>
    /// <param name="target">The expected complete source identity.</param>
    /// <param name="feature">The expected feature key within that target.</param>
    /// <returns>Whether all indexed identity fields and the feature agree.</returns>
    private static bool Matches(JsonNode row, SceneElementRef target, string feature)
    {
        return row["featureId"]!.GetValue<string>() == feature &&
               row["target"]!["kind"]!.GetValue<string>() == target.Kind.ToString() &&
               row["target"]!["index"]?.GetValue<int>() == target.Index &&
               row["target"]!["primitiveIndex"]?.GetValue<int>() == target.PrimitiveIndex &&
               row["target"]!["morphTargetIndex"]?.GetValue<int>() == target.MorphTargetIndex;
    }

    /// <summary>Creates repeated safe claims large enough to exceed the existing conservative per-row reservation.</summary>
    /// <returns>Unique target rows whose claims can be grouped without changing their meaning.</returns>
    private static ModelFidelityRow[] RepeatedRows()
    {
        return Enumerable.Range(0, RepeatedCount)
            .Select(index => Row(index, "repeated", RepeatedDescription)).ToArray();
    }

    /// <summary>Creates one independently indexed morph claim with caller-controlled grouping boundaries.</summary>
    /// <param name="index">The original morph-target ordinal.</param>
    /// <param name="feature">The feature within that target.</param>
    /// <param name="description">The exact claim text.</param>
    /// <param name="bounds">Optional numerical evidence.</param>
    /// <param name="outcome">The claim severity, or null while pending.</param>
    /// <param name="reason">The invariant reason key.</param>
    /// <param name="mesh">The original mesh index.</param>
    /// <param name="primitive">The primitive within that mesh.</param>
    /// <returns>One validated row with no inferred target or error.</returns>
    private static ModelFidelityRow Row(int index, string feature = "position", string description = "Same claim.",
        ModelFidelityBounds? bounds = null, ModelFidelityOutcome? outcome = ModelFidelityOutcome.Degraded,
        string reason = "test.reason", int mesh = 0, int primitive = 0)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.MorphTarget, mesh, primitive, index), feature,
            outcome, reason, description,
            bounds);
    }

    /// <summary>Creates one claim over a non-morph target large enough, repeated, to exceed the reservation.</summary>
    /// <param name="kind">The target kind.</param>
    /// <param name="index">The target index (the mesh index of a primitive).</param>
    /// <param name="description">The exact claim text.</param>
    /// <param name="feature">The feature within that target.</param>
    /// <param name="primitive">The primitive index of a primitive target, else null.</param>
    /// <returns>One validated row.</returns>
    private static ModelFidelityRow ElementRow(SceneElementKind kind, int index, string? description = null,
        string feature = "element", int? primitive = null)
    {
        return new ModelFidelityRow(new SceneElementRef(kind, index, primitive), feature, ModelFidelityOutcome.Degraded,
            "test.reason", description ?? RepeatedDescription);
    }

    /// <summary>A distinct lowercase SHA-256-shaped token for one target.</summary>
    /// <param name="index">The target index.</param>
    /// <returns>Sixty-four lowercase hex characters.</returns>
    private static string Hash(int index)
    {
        return Convert.ToHexStringLower(SHA256.HashData(BitConverter.GetBytes(index)));
    }

    /// <summary>A placeholder image; only its index is a fidelity target here.</summary>
    /// <returns>An image whose bytes are never decoded by the carrier.</returns>
    private static SceneImage PlaceholderImage()
    {
        return new SceneImage("image", [0x89, 0x50, 0x4E, 0x47]);
    }

    /// <summary>A document of single-primitive meshes, the first <paramref name="authored" /> with authored normals.</summary>
    /// <param name="meshCount">The number of meshes.</param>
    /// <param name="authored">How many leading meshes declare authored normals; the rest declare a derived rule.</param>
    /// <returns>A source whose primitives carry normal provenance.</returns>
    private static ModelDocument ProvenanceSource(int meshCount, int authored)
    {
        var meshes = Enumerable.Range(0, meshCount).Select(index => new SceneMesh("mesh",
        [
            new ScenePrimitive("triangle",
            [
                new SceneVertex(new Vector3(1, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(1, 1, 0), Vector3.UnitX, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(1, 0, 1), Vector3.UnitX, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2])
            {
                NormalProvenance = index < authored
                    ? new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
                    : new SceneNormalProvenance(SceneNormalProvenanceKind.DerivedSmooth, "test.smooth")
            }
        ]));
        return new ModelDocument("synthetic", "fidelity summary", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            meshes, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Creates a preexisting root marker to verify metadata replacement remains atomic.</summary>
    /// <returns>A fresh graph with observable existing extras.</returns>
    private static ModelRoot Graph()
    {
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["before"] = "retain on failure" };
        return graph;
    }

    /// <summary>Creates bounded triangle geometry with shared immutable target buffers and exact nested identity domains.</summary>
    /// <param name="targetCount">The number of targets in each primitive.</param>
    /// <param name="primitiveCount">The number of distinct indexed primitives in each mesh.</param>
    /// <param name="meshCount">The number of distinct indexed meshes.</param>
    /// <param name="absolute">Whether to produce absolute positions with a measured loss in the last target.</param>
    /// <param name="materialCount">The number of plain materials.</param>
    /// <param name="renderState">Whether every material carries a render state.</param>
    /// <param name="imageCount">The number of tiny placeholder images.</param>
    /// <returns>A structurally valid source document retaining authored target identity.</returns>
    private static ModelDocument Source(int targetCount, int primitiveCount = 1, int meshCount = 1,
        bool absolute = false, int materialCount = 0, bool renderState = false, int imageCount = 0)
    {
        var targets = Enumerable.Range(0, targetCount).Select(index => absolute
            ? new SceneMorphTarget("frame", [], absolutePositions: index == targetCount - 1
                ? [new Vector3(.1f, 0, 0), new Vector3(.1f, 1, 0), new Vector3(.1f, 0, 1)]
                : [new Vector3(2, 0, 0), new Vector3(2, 1, 0), new Vector3(2, 0, 1)])
            : new SceneMorphTarget("frame", [Vector3.Zero, Vector3.Zero, Vector3.Zero])).ToArray();
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(new Vector3(1, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(1, 1, 0), Vector3.UnitX, Vector4.One, Vector2.UnitX),
            new SceneVertex(new Vector3(1, 0, 1), Vector3.UnitX, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], morphTargets: targets);
        var mesh = new SceneMesh("mesh", Enumerable.Repeat(primitive, primitiveCount));
        return new ModelDocument("synthetic", "fidelity summary", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            Enumerable.Repeat(mesh, meshCount),
            Enumerable.Range(0, materialCount).Select(index => new SceneMaterial("material", Vector4.One)
            {
                RenderState = renderState ? new SceneRenderState() : null
            }),
            Enumerable.Range(0, imageCount).Select(_ => PlaceholderImage()),
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
