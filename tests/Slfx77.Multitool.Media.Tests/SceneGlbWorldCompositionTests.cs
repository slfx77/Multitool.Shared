// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks actual native node-policy persistence, strict protocol admission and standard export refusal.</summary>
public sealed class SceneGlbWorldCompositionTests
{
    /// <summary>Static-only scenes retain both policy-only TRS and complete raw-matrix entries through two binary roundtrips.</summary>
    /// <param name="rawMatrix">Whether the tagged node needs a native matrix override as well as its policy.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VersionTwoPreservesStaticPolicyAndOriginalRestRepresentation(bool rawMatrix)
    {
        var source = Scene(rawMatrix);
        var bytes = Encode(source);
        using (var json = JsonDocument.Parse(GlbSourceAdmission.JsonChunk(bytes, new SceneGlbImportLimits())))
        {
            var protocol = json.RootElement.GetProperty("extras").GetProperty("multitoolNodeMatrices");
            Assert.Equal(2, protocol.GetProperty("version").GetInt32());
            var entry = Assert.Single(protocol.GetProperty("nodes").EnumerateArray());
            Assert.Equal(1, entry.GetProperty("node").GetInt32());
            Assert.Equal("GRANNY1_PC53", entry.GetProperty("worldComposition").GetString());
            Assert.Equal(rawMatrix, entry.TryGetProperty("matrix", out _));
        }

        var imported = SceneGlbImporter.Read(bytes, "first", cancellationToken: TestContext.Current.CancellationToken);
        var second = SceneGlbImporter.Read(Encode(imported), "second",
            cancellationToken: TestContext.Current.CancellationToken);
        foreach (var actual in new[] { imported, second })
        {
            Assert.Empty(actual.Animations);
            Assert.Equal(SceneWorldComposition.Standard, actual.Nodes[0].WorldComposition);
            Assert.Equal(SceneWorldComposition.Granny1Pc53, actual.Nodes[1].WorldComposition);
            Assert.Equal(source.Nodes[1].LocalTrs, actual.Nodes[1].LocalTrs);
            Assert.Equal(source.Nodes[1].LocalTransform, actual.Nodes[1].LocalTransform);
            Assert.Equal(Rest(source), Rest(actual));
        }
    }

    /// <summary>Ordinary raw matrices keep the existing version-one wire contract and default arithmetic.</summary>
    [Fact]
    public void OrdinaryNativeMatricesRemainVersionOne()
    {
        var source = Scene(true, SceneWorldComposition.Standard);
        var bytes = Encode(source);
        using var json = JsonDocument.Parse(GlbSourceAdmission.JsonChunk(bytes, new SceneGlbImportLimits()));
        Assert.Equal(1,
            json.RootElement.GetProperty("extras").GetProperty("multitoolNodeMatrices").GetProperty("version")
                .GetInt32());
        var imported =
            SceneGlbImporter.Read(bytes, "ordinary", cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(imported.Nodes, node => Assert.Equal(SceneWorldComposition.Standard, node.WorldComposition));
        Assert.Equal(Rest(source), Rest(imported));
    }

    /// <summary>A policy-bearing raw identity remains matrix-only even when standard glTF omits default transform fields.</summary>
    [Fact]
    public void StaticRawIdentityDoesNotAcquireInferredComponents()
    {
        var source = new ModelDocument("fixture", "raw identity", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", Matrix4x4.Identity) { WorldComposition = SceneWorldComposition.Granny1Pc53 }], []);
        var imported = SceneGlbImporter.Read(Encode(source), "identity",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Null(imported.Nodes[0].LocalTrs);
        Assert.Equal(Matrix4x4.Identity, imported.Nodes[0].LocalTransform);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, imported.Nodes[0].WorldComposition);
    }

    /// <summary>Explicit sidecar interchange can preserve node arithmetic even without any animation sidecar.</summary>
    [Fact]
    public void ExplicitSidecarIntentRetainsPolicyOnlyNodes()
    {
        var source = Scene(false);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(source, GltfExportIntent.InterchangeWithMatrixSidecar,
            TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        var imported =
            SceneGlbImporter.Read(bytes, "sidecar", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, imported.Nodes[1].WorldComposition);
        Assert.Equal(Rest(source), Rest(imported));
    }

    /// <summary>Standard publication refuses unbounded parent-arithmetic changes before writing any output.</summary>
    [Fact]
    public async Task StandardWritersReportStaticArithmeticLimitation()
    {
        var source = Scene(false);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var row = Assert.Single(plan.Fidelity.Rows, item => item.ReasonCode == "node.world-composition-unsupported");
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 1), row.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.False(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
    }

    /// <summary>Unknown revisions and policy names remain unsupported rather than silently using standard arithmetic.</summary>
    /// <param name="fault">One independently unsupported protocol declaration.</param>
    [Theory]
    [InlineData("version")]
    [InlineData("policy")]
    [InlineData("numeric-name")]
    [InlineData("version-one-policy")]
    public void UnknownPolicySemanticsAreRejected(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene(false)), root =>
        {
            var protocol = root["extras"]!["multitoolNodeMatrices"]!;
            if (fault == "version")
            {
                protocol["version"] = 3;
            }
            else if (fault == "version-one-policy")
            {
                protocol["version"] = 1;
            }
            else
            {
                protocol["nodes"]![0]!["worldComposition"] = fault == "policy" ? "FUTURE_NATIVE" : "1";
            }
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Duplicate identities, absent payloads and nonstring policies cannot publish a partial scene.</summary>
    /// <param name="fault">One independently malformed protocol declaration.</param>
    [Theory]
    [InlineData("duplicate")]
    [InlineData("node")]
    [InlineData("number")]
    [InlineData("empty")]
    [InlineData("conflicting-matrix")]
    public void MalformedPolicyEntriesAreRejected(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene(false)), root =>
        {
            var entries = root["extras"]!["multitoolNodeMatrices"]!["nodes"]!.AsArray();
            var entry = entries[0]!;
            switch (fault)
            {
                case "duplicate": entries.Add(entry.DeepClone()); break;
                case "node": entry["node"] = 99; break;
                case "number": entry["worldComposition"] = 1; break;
                case "empty": entry.AsObject().Remove("worldComposition"); break;
                case "conflicting-matrix":
                    entry["matrix"] = new JsonArray(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1); break;
            }
        });
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a static mesh scene whose exact node identities are independent of duplicate names.</summary>
    /// <param name="rawMatrix">Whether the tagged child contains singular shear instead of explicit components.</param>
    /// <param name="policy">The exact child policy, standard by explicit request for the v1 regression.</param>
    /// <returns>A complete owned source scene with one ordinary parent.</returns>
    private static ModelDocument Scene(bool rawMatrix, SceneWorldComposition policy = SceneWorldComposition.Granny1Pc53)
    {
        var raw = Matrix4x4.Identity;
        raw.M11 = 0;
        raw.M12 = 3;
        var node = rawMatrix
            ? new SceneNode("same", raw, meshIndex: 0) { WorldComposition = policy }
            : new SceneNode("same", new SceneTrs(new Vector3(4, 5, 6), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0)
                { WorldComposition = policy };
        return new ModelDocument("fixture", "world policy", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", Matrix4x4.CreateTranslation(2, 3, 4), [1]), node],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)]);
    }

    /// <summary>Uses the actual native graph and binary writer.</summary>
    /// <param name="source">The owned scene.</param>
    /// <returns>An owned native GLB payload.</returns>
    private static byte[] Encode(ModelDocument source)
    {
        return GltfExporter.Encode(
            SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Evaluates source and readback through the same actual pose owner without baking rest matrices.</summary>
    /// <param name="source">The source or independently imported scene.</param>
    /// <returns>Copied complete rest world matrices.</returns>
    private static Matrix4x4[] Rest(ModelDocument source)
    {
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        return pose.WorldMatrices.ToArray();
    }
}
