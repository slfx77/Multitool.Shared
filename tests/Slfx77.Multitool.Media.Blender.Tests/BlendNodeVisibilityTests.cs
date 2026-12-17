// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks hidden rest protocol admission independently from the numeric animation layout.</summary>
public sealed class BlendNodeVisibilityTests
{
    /// <summary>Static and animated packages require the importer revision that retains hidden rest and descendants.</summary>
    /// <param name="animated">Whether the source also toggles its hidden parent through a numeric clip.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HiddenRestRetainsItsSourceValueAndSelectsRequiredPackageVersion(bool animated)
    {
        using var tree = new BlendTestTree();
        var source = Document(false, animated);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Contains(plan.Fidelity.Rows,
            row => row.ReasonCode == "node.hidden-rest" && row.Outcome == ModelFidelityOutcome.Converted);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(
            animated
                ? BlenderPackageManifest.AnimationSourceMetadataPackageVersion
                : BlenderPackageManifest.NodeVisibilityPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(animated ? 4 : 2, package.Root.GetProperty("evaluationVersion").GetInt32());
        var nodes = package.Root.GetProperty("nodes");
        Assert.False(nodes[0].GetProperty("visible").GetBoolean());
        Assert.False(nodes[1].TryGetProperty("visible", out _));
        Assert.Equal(0, nodes[1].GetProperty("parent").GetInt32());
        Assert.False(source.Nodes[0].Visible);
    }

    /// <summary>Visible defaults do not require a new schema or change historical static packages.</summary>
    [Fact]
    public async Task VisibleDefaultsKeepTheExistingStaticPackageRevision()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(true, false));
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.All(package.Root.GetProperty("nodes").EnumerateArray(),
            node => Assert.False(node.TryGetProperty("visible", out _)));
    }

    /// <summary>Builds a hidden transform parent whose drawable child remains locally visible.</summary>
    /// <param name="visible">The parent's authored rest state.</param>
    /// <param name="animated">Whether a source visibility clip can reveal the parent.</param>
    /// <returns>A complete minimal drawable document with ordinary coordinates.</returns>
    private static ModelDocument Document(bool visible, bool animated)
    {
        return BlendTestDocuments.Single(new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2], 0),
            [new SceneMaterial("plain", Vector4.One)],
            nodes:
            [
                new SceneNode("parent", Matrix4x4.Identity, [1]) { Visible = visible },
                new SceneNode("child", Matrix4x4.Identity, meshIndex: 0)
            ],
            animations: animated
                ?
                [
                    new SceneAnimation("toggle", [], propertyTracks:
                    [
                        new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                            new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
                    ])
                ]
                : [],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }
}
