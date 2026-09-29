// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that reflection-only losses disappear only for proven nonreflecting rigid instances.</summary>
public sealed class BlendReflectedNormalQualificationTests
{
    /// <summary>Both source face conventions need no reflected-normal loss when reflection cannot occur.</summary>
    /// <param name="rule">The source convention whose visibility implementation remains independent.</param>
    [Theory]
    [InlineData(SceneReflectedFaceRule.AuthoredFront)]
    [InlineData(SceneReflectedFaceRule.DrawnWinding)]
    public void PositiveRigidInstancesKeepOrdinaryShadingSeparate(SceneReflectedFaceRule rule)
    {
        var document = Document([Placement(Vector3.One)], rule);
        var plan = BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
        var row = Assert.Single(plan.Fidelity.Rows, IsNormalRow);
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Equal(BlendReasonCodes.ReflectedFacesInapplicable, row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Contains("does not qualify ordinary lighting", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Shared geometry and duplicate labels retain independent placement classification.</summary>
    [Fact]
    public void RepeatedMeshKeepsPositiveAndNegativeInstanceResults()
    {
        var source = Document([Placement(Vector3.One), Placement(new Vector3(-1, 1, 1))], roots: [0, 1]);
        var rows = Rows(source);
        Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(rows, row => row.Target.Index == 0).Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, Assert.Single(rows, row => row.Target.Index == 1).Outcome);
    }

    /// <summary>Positive roots do not hide reflected ancestors, zero scale or reflected output conversion.</summary>
    [Fact]
    public void HierarchyAndOutputConversionAreIncluded()
    {
        var source = Document([new SceneNode("parent", Matrix4x4.CreateScale(-1, 1, 1), [1]), Placement(Vector3.One)]);
        AssertDegraded(Assert.Single(Rows(source)));
        AssertDegraded(Assert.Single(Rows(Document([Placement(Vector3.Zero)]))));
        AssertDegraded(Assert.Single(Rows(Document([Placement(Vector3.One)]), Matrix4x4.CreateScale(-1, 1, 1))));
    }

    /// <summary>All-time scale bounds admit safe interpolation but retain a cubic's interior reflection loss.</summary>
    /// <param name="overshoot">Whether the source cubic crosses zero between positive keys.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimatedScaleClassificationIncludesInteriorExtrema(bool overshoot)
    {
        var amount = overshoot ? 12f : 0.5f;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1],
            [0, 0, 0, 1, 1, 1, -amount, 0, 0, amount, 0, 0, 1, 1, 1, 0, 0, 0], SceneInterpolation.CubicSpline);
        var source = Document([Placement(Vector3.One)],
            animations: [new SceneAnimation("scale", [], transformTracks: [track])]);
        Assert.Equal(overshoot ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Metadata,
            Assert.Single(Rows(source)).Outcome);
    }

    /// <summary>Positive joint determinants are not evidence about the orientation of arbitrarily deformed triangles.</summary>
    [Fact]
    public void PositiveJointAndMorphGeometryStayUnqualified()
    {
        var skin = Document([Placement(Vector3.One, 0), new SceneNode("joint", Matrix4x4.Identity)],
            roots: [0, 1], skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity])], skinned: true);
        AssertDegraded(Assert.Single(Rows(skin)));
        AssertDegraded(Assert.Single(Rows(Document([Placement(Vector3.One)], morphed: true))));
    }

    /// <summary>The Blender root's missing source-basis reflection stays explicit even when emitted objects are positive.</summary>
    [Fact]
    public void LeftHandedSourceConversionIsNotQualifiedByPositiveEmission()
    {
        var basis = new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.LeftHanded);
        AssertDegraded(Assert.Single(Rows(Document([Placement(Vector3.One)], basis: basis))));
    }

    /// <summary>A source billboard reflection remains unqualified for the billboard and every geometry descendant.</summary>
    [Fact]
    public void BillboardReflectionCannotUseItsPositiveRestMatrix()
    {
        var billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 42, null, null, null, null,
            Vector3.UnitX);
        var parent = new SceneNode("billboard", Matrix4x4.Identity, [1]) { Billboard = billboard };
        AssertDegraded(Assert.Single(Rows(Document([parent, Placement(Vector3.One)]))));
    }

    /// <summary>Creates one exact geometry placement with authored TRS and optional skin identity.</summary>
    /// <param name="scale">Its rest scale.</param>
    /// <param name="skinIndex">Optional palette identity.</param>
    /// <returns>The immutable placement.</returns>
    private static SceneNode Placement(Vector3 scale, int? skinIndex = null)
    {
        return new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, scale), meshIndex: 0,
            skinIndex: skinIndex);
    }

    /// <summary>Creates a lit single-sided triangle with optional independent deformation channels.</summary>
    /// <param name="nodes">The exact placement hierarchy.</param>
    /// <param name="rule">The declared face convention.</param>
    /// <param name="roots">The scene roots; node zero when omitted.</param>
    /// <param name="animations">Independent source clips.</param>
    /// <param name="skins">Optional palettes.</param>
    /// <param name="skinned">Whether vertices carry one complete skin lane.</param>
    /// <param name="morphed">Whether a retained morph could require per-triangle deformation qualification.</param>
    /// <param name="basis">The exact source basis, or the existing right-handed test basis.</param>
    /// <returns>A structurally validated document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes,
        SceneReflectedFaceRule rule = SceneReflectedFaceRule.DrawnWinding, IEnumerable<int>? roots = null,
        IEnumerable<SceneAnimation>? animations = null, IEnumerable<SceneSkin>? skins = null,
        bool skinned = false, bool morphed = false, SceneSourceBasis? basis = null)
    {
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2], 0,
            morphTargets: morphed
                ? [new SceneMorphTarget("shape", [Vector3.Zero, -2 * Vector3.UnitX, Vector3.Zero])]
                : null,
            skinInfluences: skinned ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null);
        var document = new ModelDocument("fixture", "normal qualification",
                [new SceneDefinition("scene", roots ?? [0])], nodes,
                [new SceneMesh("mesh", [primitive], morphWeights: morphed ? [0] : null)],
                [new SceneMaterial("lit", Vector4.One, unlit: false, doubleSided: false)], animations: animations,
                skins: skins,
                units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: basis ?? BlendTestScenes.YUp)
            { ReflectedFaces = new SceneReflectedFaces(rule) };
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        return document;
    }

    /// <summary>Runs the same reflection classifier used by full Blender admission and selects independent normal rows.</summary>
    /// <param name="document">The validated source.</param>
    /// <param name="root">Optional actual conversion parent.</param>
    /// <returns>One normal qualification per lit single-sided instance.</returns>
    private static List<ModelFidelityRow> Rows(ModelDocument document, Matrix4x4? root = null)
    {
        var rows = new List<ModelFidelityRow>();
        BlendReflectedFaceAdmission.AddRows(document, rows, root, TestContext.Current.CancellationToken);
        return rows.Where(IsNormalRow).ToList();
    }

    /// <summary>Recognizes the exact primitive-zero reflected-normal feature independently of visibility.</summary>
    /// <param name="row">One fidelity row.</param>
    /// <returns>Whether it is the normal qualification under test.</returns>
    private static bool IsNormalRow(ModelFidelityRow row)
    {
        return row.FeatureId == "reflectedFaces/primitive/0/normals";
    }

    /// <summary>Checks the existing explicit limitation and conservative direction bound remain unchanged.</summary>
    /// <param name="row">The normal row that could not be qualified.</param>
    private static void AssertDegraded(ModelFidelityRow row)
    {
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.ReflectedFaceNormals, row.ReasonCode);
        Assert.Equal(180, row.Bounds!.ObservedError);
    }
}
