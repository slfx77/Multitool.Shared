// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks projected bind packaging and the publication boundary with a deterministic process replacement.</summary>
public sealed class BlendBindProjectionWriteTests
{
    /// <summary>The package carries original inverse binds beside the explicit projection, without rewriting its source.</summary>
    [Fact]
    public async Task PackageRetainsOriginalAndProjectedMatricesSeparately()
    {
        using var tree = new BlendTestTree();
        var document = NearRigidDocument();
        var writer = BlendTestWriter.Create(tree);
        var plan = (BlendWritePlan)writer.Plan(document, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestWriter.Options(), TestContext.Current.CancellationToken);
        var projection = Assert.IsType<BlendBindProjection>(Assert.Single(plan.Recipe.BindProjections));
        var path = Path.Combine(tree.OutputDirectory, "projection.zip");
        await ModelBlendWriter.WritePackageAsync(plan, path, TestContext.Current.CancellationToken);
        using var package = new BlendTestPackage(path);
        Assert.Equal(BlenderPackageManifest.BindProjectionPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        var skin = package.Root.GetProperty("skins")[0];
        Assert.Equal(1.000004f, skin.GetProperty("inverseBinds")[0][0].GetSingle());
        var projected = skin.GetProperty("bindProjection");
        Assert.Equal(1f, projected.GetProperty("restMatrices")[0][0].GetSingle());
        Assert.Equal(projection.JointWorldMatrices[0],
            projected.GetProperty("jointWorldMatrices")[0].EnumerateArray().Select(static value => value.GetDouble()));
        Assert.Equal(projection.MaximumAllowedErrorMeters,
            projected.GetProperty("maximumAllowedErrorMeters").GetDouble());
        Assert.Equal(1.000004f, document.Skins[0].InverseBindMatrices[0].M11);
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(document, plan.Options, plan.Fidelity,
            plan.Recipe.ImagePacking));
    }

    /// <summary>Missing or out-of-budget evaluated measurements cannot publish a staged file over an existing output.</summary>
    /// <param name="summary">The synthetic process's retained output, with absent or invalid measured evidence.</param>
    [Theory]
    [InlineData("Blender exited without a measurement.")]
    [InlineData(
        "{\"schema\":\"multitool.blender-import/1\",\"bindProjectionErrors\":[{\"skinIndex\":0,\"maximumErrorMeters\":0.001}]}")]
    public async Task InvalidMeasurementPreservesExistingOutput(string summary)
    {
        using var tree = new BlendTestTree();
        string? stagedFile = null;
        string? packageFile = null;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packageFile = package;
                stagedFile = staged;
                File.WriteAllBytes(staged, "BLENDER-v500 staged"u8.ToArray());
                return Task.FromResult(new BlenderRunResult(string.Empty, summary, null));
            }
        };
        var plan = writer.Plan(NearRigidDocument(),
            BlendTestDocuments.LocatedEnvironment(tree.CreateExecutable("tool")),
            BlendTestWriter.Options(overwrite: true), TestContext.Current.CancellationToken);
        var output = Path.Combine(tree.OutputDirectory, "retained.blend");
        var original = "BLENDER-v500 original"u8.ToArray();
        File.WriteAllBytes(output, original);
        await Assert.ThrowsAsync<InvalidDataException>(() => writer.WriteAsync(new ModelWriteRequest(plan, output),
            TestContext.Current.CancellationToken));
        Assert.Equal(original, File.ReadAllBytes(output));
        Assert.NotNull(stagedFile);
        Assert.NotNull(packageFile);
        Assert.False(File.Exists(stagedFile));
        Assert.False(Directory.Exists(Path.GetDirectoryName(packageFile)));
    }

    /// <summary>Successful publication returns the actual measured error rather than the plan's analytical estimate.</summary>
    [Fact]
    public async Task SuccessfulWriteReturnsMeasuredResidual()
    {
        using var tree = new BlendTestTree();
        const double measured = 0.0001;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, _, staged, _) =>
            {
                File.WriteAllBytes(staged, "BLENDER-v500 measured"u8.ToArray());
                return Task.FromResult(new BlenderRunResult(string.Empty,
                    "{\"schema\":\"multitool.blender-import/1\",\"bindProjectionErrors\":[{\"skinIndex\":0,\"maximumErrorMeters\":0.0001}]}",
                    null));
            }
        };
        var plan = writer.Plan(NearRigidDocument(),
            BlendTestDocuments.LocatedEnvironment(tree.CreateExecutable("tool")),
            BlendTestWriter.Options(), TestContext.Current.CancellationToken);
        var originalRow = plan.Fidelity.Rows.Single(static row => row.FeatureId == "bind");
        Assert.NotEqual(measured, originalRow.Bounds!.ObservedError);
        var output = Path.Combine(tree.OutputDirectory, "measured.blend");
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var row = result.Fidelity.Rows.Single(static value => value.FeatureId == "bind");
        Assert.Equal(BlendReasonCodes.BindProjected, row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(measured, row.Bounds!.ObservedError);
        Assert.Equal(originalRow.Bounds.ObservedError,
            plan.Fidelity.Rows.Single(static value => value.FeatureId == "bind").Bounds!.ObservedError);
        Assert.True(File.Exists(output));
    }

    /// <summary>Builds a static triangle whose small stored bind scale fits the positional budget at unit distance.</summary>
    /// <returns>A source with original non-rigid bits, no morphs and exact unit weights.</returns>
    private static ModelDocument NearRigidDocument()
    {
        var primitive = new ScenePrimitive("weighted", BlendTestDocuments.Triangle(), [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        return BlendTestDocuments.Single(primitive,
            nodes: [new SceneNode("joint and mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            skins: [new SceneSkin("rounded", [0], [Matrix4x4.CreateScale(1.000004f)])]);
    }
}
