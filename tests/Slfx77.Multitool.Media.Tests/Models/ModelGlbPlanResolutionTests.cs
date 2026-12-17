// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises public no-write fidelity resolution through actual bounded image and geometry preparation.</summary>
public sealed class ModelGlbPlanResolutionTests
{
    /// <summary>Actual TGA preparation resolves the original pixel row and leaves the source and planned report unchanged.</summary>
    [Fact]
    public async Task ResolvePreparesPixelsWithFixedIdentitiesAndUnchangedSource()
    {
        var source = Fixture();
        var image = source.Images[0];
        var primitive = source.Meshes[0].Primitives[0];
        var originalBytes = image.Source!.Original!.Content.ToArray();
        var originalVertices = primitive.Vertices.ToArray();
        var originalIndices = primitive.Indices.ToArray();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var originalRows = plan.Fidelity.Rows.ToArray();
        Assert.True(plan.Fidelity.PendingCount > 0);

        var resolved = new ModelWriterRegistry([writer]).ResolveFidelity(plan, TestContext.Current.CancellationToken);
        var repeated = ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken);

        Assert.Equal(0, resolved.PendingCount);
        Assert.Equal(originalRows.Select(row => (row.Target, row.FeatureId)),
            resolved.Rows.Select(row => (row.Target, row.FeatureId)));
        var pixels = Assert.Single(resolved.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 0) && row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Converted, pixels.Outcome);
        Assert.Equal("image.level-zero-png", pixels.ReasonCode);
        Assert.Equal(resolved.Rows, repeated.Rows);
        Assert.Equal(originalRows, plan.Fidelity.Rows);
        Assert.True(plan.Fidelity.PendingCount > 0);
        Assert.Same(source, plan.Document);
        Assert.Same(image, source.Images[0]);
        Assert.Equal(originalBytes, image.Source!.Original!.Content.ToArray());
        Assert.Equal(originalVertices, primitive.Vertices);
        Assert.Equal(originalIndices, primitive.Indices);
        Assert.Equal("TGA", image.Source!.Original!.Container);
    }

    /// <summary>Even equivalent preflights from the same writer cannot replace the exact planned environment.</summary>
    [Fact]
    public async Task ResolveRejectsNullAndSubstitutedEnvironments()
    {
        var writer = new ModelGlbWriter();
        var otherWriter = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var sameWriterReplacement =
            await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var otherEnvironment =
            await otherWriter.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(Fixture(), environment, options, TestContext.Current.CancellationToken);

        Assert.Throws<ArgumentNullException>(() =>
            ModelGlbWriter.ResolvePlan(null!, environment, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            ModelGlbWriter.ResolvePlan(plan, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            ModelGlbWriter.ResolvePlan(plan, sameWriterReplacement, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            ModelGlbWriter.ResolvePlan(plan, otherEnvironment, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new ModelWriterRegistry([otherWriter])
            .ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.True(plan.Fidelity.PendingCount > 0);
    }

    /// <summary>Cancellation leaves the original plan usable by a later independent resolution.</summary>
    [Fact]
    public async Task CanceledResolutionCanRetryTheSamePlan()
    {
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(Fixture(), environment, options, TestContext.Current.CancellationToken);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await canceled.CancelAsync();

        Assert.Throws<OperationCanceledException>(() =>
            new ModelWriterRegistry([writer]).ResolveFidelity(plan, canceled.Token));
        Assert.True(plan.Fidelity.PendingCount > 0);
        Assert.Equal(0,
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken).PendingCount);
    }

    /// <summary>Source retention and decoded preparation both obey the issuing writer's image budget.</summary>
    /// <param name="retainOnly">Whether the budget admits the encoded source but no decoded or encoded output.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResolveHonorsThePreflightImageBudget(bool retainOnly)
    {
        var source = Fixture();
        var originalBytes = source.Images[0].Source!.Original!.Content.ToArray();
        var writer = new ModelGlbWriter(retainOnly ? originalBytes.LongLength : 1);
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() =>
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken));
        Assert.True(plan.Fidelity.PendingCount > 0);
        Assert.Equal(originalBytes, source.Images[0].Source!.Original!.Content.ToArray());
    }

    /// <summary>Resolution propagates unsupported source behavior instead of reporting a completed pixel-only subset.</summary>
    [Fact]
    public async Task ResolveRejectsAnUnsupportedPlan()
    {
        var minimum = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.Min);
        var material = new SceneMaterial("minimum", Vector4.One, new SceneTextureBinding(0, 0))
        {
            RenderState = new SceneRenderState(new SceneBlendState(minimum, minimum),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false))
        };
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(Fixture(material), environment, options, TestContext.Current.CancellationToken);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "material.alpha-lowering-unavailable");

        Assert.Throws<NotSupportedException>(() =>
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a static triangle sampling a complete one-pixel uncompressed TGA, requiring real PNG preparation.</summary>
    /// <param name="material">An optional material used to exercise unsupported admission.</param>
    /// <returns>An owned source document with authored coordinates and unchanged encoded input bytes.</returns>
    private static ModelDocument Fixture(SceneMaterial? material = null)
    {
        byte[] tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 0x28, 33, 22, 11, 44];
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("fixture", "no-write resolution", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [material ?? new SceneMaterial("sampled", Vector4.One, new SceneTextureBinding(0, 0))],
            [
                new SceneImage("pixel",
                    new SceneImageSource("TGA", new SceneTextureDescriptor(1, 1), new SceneImagePayload("TGA", tga)))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
