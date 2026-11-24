using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     One synthetic test per scene-level row (plan §1.9): billboards, presentation, skins, layers, units, basis,
///     identity, images, animation.
/// </summary>
public sealed class BlendAdmissionSceneRowTests
{
    /// <summary>Resolved aims become converted constructions; typed rules separately retain their evaluation limits.</summary>
    [Theory]
    [InlineData(0ul, SceneBillboardAim.CameraPlane, false, SceneBillboardRoll.Camera)]
    [InlineData(1ul, SceneBillboardAim.CameraPosition, true, SceneBillboardRoll.FixedUp)]
    [InlineData(9ul, SceneBillboardAim.CameraPosition, false, SceneBillboardRoll.FixedUp)]
    public async Task ResolvedBillboardsAreConvertedToConstraints(ulong rawMode, SceneBillboardAim aim, bool lockedAxis,
        SceneBillboardRoll roll)
    {
        using var tree = new BlendTestTree();
        // Unlocked declarations use typed constructions. A lock without an explicit axis frame keeps the legacy route.
        var billboard = aim == SceneBillboardAim.CameraPlane
            ? new SceneBillboard(aim, null, true, Vector3.Zero, Vector3.Zero, rawMode, Vector3.UnitZ, Vector3.UnitY,
                roll)
            : new SceneBillboard(aim, lockedAxis ? Vector3.UnitZ : null, true, Vector3.Zero, Vector3.Zero, rawMode,
                Vector3.UnitY, Vector3.UnitZ, roll);
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(), billboard));
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Node());
        var construction = Assert.Single(rows, row => row.FeatureId == "billboard");
        BlendFidelityRows.Expect(construction, ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardConstraint);
        if (lockedAxis)
        {
            Assert.DoesNotContain(rows, row => row.FeatureId == "billboard/evaluation");
        }
        else
        {
            var limits = Assert.Single(rows, row => row.FeatureId == "billboard/evaluation");
            BlendFidelityRows.Expect(limits, ModelFidelityOutcome.Degraded, BlendReasonCodes.BillboardEvaluationLimits);
            Assert.NotNull(limits.Bounds);
            Assert.Equal("degrees", limits.Bounds.Unit);
            Assert.Equal(180d, limits.Bounds.MaximumError);
            Assert.Equal(180d, limits.Bounds.ObservedError);
        }
    }

    /// <summary>An unresolved raw mode (8) gets no constraint and degrades, the raw mode kept in native metadata.</summary>
    [Fact]
    public async Task UnresolvedBillboardModeIsDegraded()
    {
        using var tree = new BlendTestTree();
        var billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 8);
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(), billboard));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "billboard");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded);
        Assert.NotEqual("billboard-constraint", row.ReasonCode);
    }

    /// <summary>Sky and flipbook presentation are carried as mt_presentation metadata.</summary>
    [Fact]
    public async Task PresentationIsMetadata()
    {
        using var tree = new BlendTestTree();
        var presentation = new SceneNodePresentation(true, flipbook: new SceneFlipbookFrame("clouds", 1, 2, 0.5));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(), presentation: presentation));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "presentation"),
            ModelFidelityOutcome.Metadata);
        Assert.Empty(BlendFidelityRows.Matching(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()),
            BlendFidelityRows.Node(), "presentation"));
    }

    /// <summary>A node transform with reflection is converted; shear stays exact through matrix_parent_inverse.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NodeTransformsAreConvertedForReflectionAndExactOtherwise(bool reflected)
    {
        using var tree = new BlendTestTree();
        var transform = reflected ? Matrix4x4.CreateScale(-1, 1, 1) : Matrix4x4.CreateTranslation(1, 2, 3);
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(), nodeTransform: transform));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "transform");
        BlendFidelityRows.Expect(row, reflected ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact);
    }

    /// <summary>
    ///     A joint-local identity palette with no inverse binds is exact (mt_bind = jointLocalIdentity); a rigid inverse
    ///     bind is exact.
    /// </summary>
    [Fact]
    public async Task JointLocalAndRigidBindsAreExact()
    {
        using var tree = new BlendTestTree();
        var jointLocal =
            await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Skinned(null, SceneSkinBindMode.JointLocalIdentity));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(jointLocal, BlendFidelityRows.Skin(), "bind"),
            ModelFidelityOutcome.Exact);
        var rigid = new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, -1, 1);
        var rigidPlan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Skinned(rigid));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(rigidPlan, BlendFidelityRows.Skin(), "bind"),
            ModelFidelityOutcome.Exact);
    }

    /// <summary>Scaled binds retain their affine remainder, but no unmeasured constraint fidelity is claimed.</summary>
    [Theory]
    [InlineData(1d)]
    [InlineData(2d)]
    public async Task ScaledBindSplitsIntoAHelperEmpty(double scale)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Skinned(Matrix4x4.CreateScale(2)),
            BlendTestWriter.Options(scale));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Skin(), "bind");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.BindHelperEmpty);
        Assert.Null(row.Bounds!.ObservedError);
    }

    /// <summary>A strongly sheared bind on a far joint cannot be exact: it is bounded (approximated) or degraded, never exact.</summary>
    [Fact]
    public async Task ShearedBindIsNeverExact()
    {
        using var tree = new BlendTestTree();
        var shear = new Matrix4x4(1, 0.5f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Skinned(shear, jointPosition: new Vector3(10, 0, 0)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Skin(), "bind");
        Assert.True(row.Outcome is ModelFidelityOutcome.Approximated or ModelFidelityOutcome.Degraded,
            $"Sheared bind row is {row.Outcome?.ToString() ?? "pending"}.");
        Assert.NotNull(row.Bounds);
        Assert.Equal("position", row.Bounds!.Domain);
    }

    /// <summary>Every layer set is a collection, exact; a document without sets has no layer rows.</summary>
    [Fact]
    public async Task LayerSetsAreExactCollections()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithLayerSets());
        var rows = BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Document, "layerSets/",
            ModelFidelityOutcome.Exact);
        Assert.Contains(rows, row => row.FeatureId == "layerSets/lod0");
        Assert.Contains(rows, row => row.FeatureId == "layerSets/lod1");
        Assert.Empty(BlendFidelityRows.Matching(await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal()),
            BlendFidelityRows.Document, "layerSets/"));
    }

    /// <summary>Units and basis are one converted root (float32-rounded); source identity is metadata.</summary>
    [Fact]
    public async Task UnitsBasisAndIdentityAreDocumentRows()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Document, "units", ModelFidelityOutcome.Converted);
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Document, "basis", ModelFidelityOutcome.Converted);
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Document, "identity", ModelFidelityOutcome.Metadata);
    }

    /// <summary>
    ///     Image packing classes follow §5.3: originals of readable containers exact, DDX standard payloads converted,
    ///     recovery derivations degraded, palettized standard payloads converted, cube maps degraded.
    /// </summary>
    [Theory]
    [InlineData("png", ModelFidelityOutcome.Exact)]
    [InlineData("dds", ModelFidelityOutcome.Exact)]
    [InlineData("ddx-standard", ModelFidelityOutcome.Converted)]
    [InlineData("ddx-recovered", ModelFidelityOutcome.Degraded)]
    [InlineData("indexed", ModelFidelityOutcome.Converted)]
    [InlineData("cube", ModelFidelityOutcome.Degraded)]
    public async Task ImagePackingClassesFollowTheDesign(string kind, ModelFidelityOutcome expected)
    {
        using var tree = new BlendTestTree();
        var image = kind switch
        {
            "png" => BlendTestScenes.PngImage("img"),
            "dds" => BlendTestScenes.DdsImage("img"),
            "ddx-standard" => BlendTestScenes.DdxStandardImage("img"),
            "ddx-recovered" => BlendTestScenes.DdxRecoveredImage("img"),
            "indexed" => BlendTestScenes.IndexedImage("img"),
            _ => BlendTestScenes.DdsImage("img", true)
        };
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(), images: [image]));
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Image());
        Assert.NotEmpty(rows);
        Assert.DoesNotContain(rows, row => row.IsPending);
        Assert.Contains(rows, row => row.Outcome == expected);
        Assert.DoesNotContain(rows, row => row.ReasonCode == "image-missing");
    }

    /// <summary>
    ///     A missing image is one degraded "missing" row on its image target, and the control with bytes present has
    ///     none.
    /// </summary>
    [Fact]
    public async Task MissingImageIsDegradedOnItsOwnRow()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(),
            images: [BlendTestScenes.PngImage("present"), BlendTestScenes.MissingImage("absent")]));
        var row = BlendFidelityRows.ByReason(plan, BlendFidelityRows.Image(1), "image-missing");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, "image-missing");
        Assert.Equal("missing", row.FeatureId);
        Assert.DoesNotContain(BlendFidelityRows.Of(plan, BlendFidelityRows.Image()),
            candidate => candidate.ReasonCode == "image-missing");
    }

    /// <summary>A supported clip receives its native-curve conversion row without claiming lost animation.</summary>
    [Fact]
    public async Task RigidAnimationsReceiveNativeConversionRows()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Animated());
        var row = Assert.Single(BlendOrdinaryClipRows.Animation(plan));
        Assert.Equal("clip", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted, "animation-native-curves");
        BlendOrdinaryClipRows.ExpectPlanned(plan);
        BlendOrdinaryClipRows.ExpectRestNotMeasured(plan);
        Assert.Equal(0, plan.Fidelity.Count(ModelFidelityOutcome.Dropped));
        Assert.Equal(0,
            (await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal())).Fidelity.Count(ModelFidelityOutcome
                .Dropped));
    }
}
