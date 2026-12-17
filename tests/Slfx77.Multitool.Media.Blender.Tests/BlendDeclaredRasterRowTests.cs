// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks the Blender writer's rows and manifest members for a declared blend cutoff and back-face lighting rule,
///     in their state before the importer builds either: carried, reported, and never claimed as drawn.
/// </summary>
public sealed class BlendDeclaredRasterRowTests
{
    /// <summary>A portable blend cutoff is carried in the material row and reported as not yet applied.</summary>
    [Fact]
    public async Task APortableBlendCutoffIsCarriedAndDegraded()
    {
        using var tree = new BlendTestTree();
        var material = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = 16f / 255
        };

        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(material));

        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "alphaCutoff"),
            ModelFidelityOutcome.Degraded, BlendReasonCodes.AlphaBlendCutoffUnapplied);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "alphaMode"),
            ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaBlend);
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.WithMaterial(material));
        var written = package.Root.GetProperty("materials")[0];
        Assert.Equal(16f / 255, written.GetProperty("blendAlphaCutoff").GetSingle());
        var bytes = package.Read("manifest.json");
        var manifest = JsonSerializer.Deserialize(bytes, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        Assert.NotNull(manifest);
        Assert.Equal(16f / 255, manifest.Materials[0].BlendAlphaCutoff);
        Assert.Equal(bytes,
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest));
    }

    /// <summary>A blend whose own alpha test is declared and enabled needs no cutoff row; its alpha-test row compares it.</summary>
    [Fact]
    public async Task ADeclaredAlphaTestNeedsNoCutoffRow()
    {
        using var tree = new BlendTestTree();
        var sourceAlpha = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
        var inverse = new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);
        var state = new SceneRenderState(new SceneBlendState(new SceneBlendEquation(sourceAlpha, inverse),
            new SceneBlendEquation(SceneBlendTerm.One, inverse)), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));
        var material = new SceneMaterial("tested", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = .5f,
            RenderState = state
        };

        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(material));

        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(), "alphaCutoff"));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "alphaTest"),
            ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaTestCompare);
    }

    /// <summary>The reversed rule is Blender's own; the authored rule is degraded until the importer draws it.</summary>
    /// <param name="lighting">The declared rule.</param>
    /// <param name="outcome">The expected outcome.</param>
    /// <param name="reason">The expected reason code.</param>
    [Theory]
    [InlineData(SceneBackFaceLighting.ReversedNormal, ModelFidelityOutcome.Exact,
        BlendReasonCodes.BackFaceLightingReversed)]
    [InlineData(SceneBackFaceLighting.AuthoredNormal, ModelFidelityOutcome.Degraded,
        BlendReasonCodes.BackFaceLightingUnrepresented)]
    public async Task BackFaceLightingIsReportedAndKeptInTheRenderState(SceneBackFaceLighting lighting,
        ModelFidelityOutcome outcome, string reason)
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(cull: SceneCullMode.None, backFaceLighting: lighting);
        var source = BlendTestScenes.WithMaterial(BlendTestScenes.WithState("sided", state));

        var plan = await BlendTestWriter.PlanAsync(tree, source);

        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "backFaceLighting"),
            outcome, reason);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(lighting.ToString(), package.Root.GetProperty("materials")[0].GetProperty("renderState")
            .GetProperty("backFaceLighting").GetString());
    }

    /// <summary>Undeclared members add no row and no manifest member, so undeclared packages keep their bytes.</summary>
    [Fact]
    public async Task UndeclaredMembersAddNothing()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(cull: SceneCullMode.None);
        var source = BlendTestScenes.WithMaterial(BlendTestScenes.WithState("plain", state));

        var plan = await BlendTestWriter.PlanAsync(tree, source);

        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(), "alphaCutoff"));
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(), "backFaceLighting"));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var written = package.Root.GetProperty("materials")[0];
        Assert.False(written.TryGetProperty("blendAlphaCutoff", out _));
        Assert.False(written.GetProperty("renderState").TryGetProperty("backFaceLighting", out _));
    }
}
