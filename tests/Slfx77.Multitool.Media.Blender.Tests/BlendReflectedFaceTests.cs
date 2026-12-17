// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks effective culling, per-placement reflection policy, explicit gaps and the version-seven package
///     boundary.
/// </summary>
public sealed class BlendReflectedFaceTests
{
    /// <summary>Front winding and the requested culled side compose independently before reflection compensation.</summary>
    /// <param name="cull">The explicit culled orientation.</param>
    /// <param name="front">The authored front winding.</param>
    /// <param name="reverse">The expected material corner reversal.</param>
    [Theory]
    [InlineData(SceneCullMode.Back, SceneFaceWinding.CounterClockwise, false)]
    [InlineData(SceneCullMode.Back, SceneFaceWinding.Clockwise, true)]
    [InlineData(SceneCullMode.Front, SceneFaceWinding.CounterClockwise, true)]
    [InlineData(SceneCullMode.Front, SceneFaceWinding.Clockwise, false)]
    public void MaterialCullAndFrontFaceSelectBaseReversal(SceneCullMode cull, SceneFaceWinding front, bool reverse)
    {
        var material = Material(new SceneRenderState(cull: cull, frontFace: front), true);
        Assert.Equal((true, reverse, false), BlendReflectedFaceAdmission.Culling(material));
        var row = Assert.Single(VisibilityRows(Document(material)));
        Assert.Equal(BlendReasonCodes.ReflectedFacesRigidDrawn, row.ReasonCode);
        Assert.Contains($"base material winding reversal is {reverse}", row.Description, StringComparison.Ordinal);
        Assert.Contains("XOR", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Explicit cull overrides stencil draw orientation, which otherwise overrides the portable double-sided flag.</summary>
    [Fact]
    public void EffectiveCullingUsesDeclaredPrecedence()
    {
        var stencil = new SceneStencilState(SceneStencilDrawMode.Clockwise);
        var explicitNone = Material(new SceneRenderState(stencil: stencil, cull: SceneCullMode.None));
        Assert.Equal((false, false, false), BlendReflectedFaceAdmission.Culling(explicitNone));
        Assert.Equal((true, true, false),
            BlendReflectedFaceAdmission.Culling(Material(new SceneRenderState(stencil: stencil), true)));
        Assert.Equal((false, false, false),
            BlendReflectedFaceAdmission.Culling(
                Material(new SceneRenderState(stencil: new SceneStencilState(SceneStencilDrawMode.Both)))));
        Assert.Equal((false, false, false), BlendReflectedFaceAdmission.Culling(Material(doubleSided: true)));
        Assert.Equal((true, false, false), BlendReflectedFaceAdmission.Culling(Material()));
        Assert.Equal((true, false, true),
            BlendReflectedFaceAdmission.Culling(Material(new SceneRenderState(cull: SceneCullMode.FrontAndBack))));

        var plan = Plan(Document(explicitNone));
        var stencilRow = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "renderState/stencil/drawMode");
        Assert.Equal(ModelFidelityOutcome.Metadata, stencilRow.Outcome);
        Assert.Equal(BlendReasonCodes.StencilDrawModeOverridden, stencilRow.ReasonCode);
        Assert.Contains("takes precedence", stencilRow.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Rigid and skinned declarations use separate algorithms; reflected joints do not establish authored-front skin
    ///     behavior.
    /// </summary>
    /// <param name="rule">The declared source policy.</param>
    /// <param name="skinned">Whether the instance deforms through a palette.</param>
    /// <param name="reason">The expected route or explicit limitation.</param>
    [Theory]
    [InlineData(SceneReflectedFaceRule.AuthoredFront, false, BlendReasonCodes.ReflectedFacesRigidAuthored)]
    [InlineData(SceneReflectedFaceRule.DrawnWinding, false, BlendReasonCodes.ReflectedFacesRigidDrawn)]
    [InlineData(SceneReflectedFaceRule.AuthoredFront, true, BlendReasonCodes.ReflectedFacesSkinnedAuthored)]
    [InlineData(SceneReflectedFaceRule.DrawnWinding, true, BlendReasonCodes.ReflectedFacesSkinnedDrawn)]
    public void SkinAndRigidPathsRemainDistinct(SceneReflectedFaceRule rule, bool skinned, string reason)
    {
        var row = Assert.Single(VisibilityRows(Document(Material(), rule, skinned)));
        Assert.Equal(reason, row.ReasonCode);
        if (skinned && rule == SceneReflectedFaceRule.AuthoredFront)
        {
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Contains("uniform joint determinant signs", row.Description, StringComparison.Ordinal);
            Assert.Equal("fraction", row.Bounds!.Unit);
            Assert.Equal(0, row.Bounds.MaximumError);
            Assert.Equal(1, row.Bounds.ObservedError);
        }
        else
        {
            Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
            Assert.Null(row.Bounds);
            Assert.Contains("EEVEE and material preview", row.Description, StringComparison.Ordinal);
            Assert.Contains("Cycles is not qualified", row.Description, StringComparison.Ordinal);
            if (skinned)
            {
                Assert.Contains("after deformation", row.Description, StringComparison.Ordinal);
                Assert.Contains("reflected output root", row.Description, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>Visibility admission does not promote a pending normal-preservation probe into a shading certificate.</summary>
    [Fact]
    public void NormalsHaveASeparateQualificationRow()
    {
        var rows = Rows(Document(Material(unlit: false)));
        var visibility = Assert.Single(rows, row => row.FeatureId == "reflectedFaces/primitive/0");
        var normals = Assert.Single(rows, row => row.FeatureId == "reflectedFaces/primitive/0/normals");
        Assert.Equal(ModelFidelityOutcome.Converted, visibility.Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, normals.Outcome);
        Assert.Equal(BlendReasonCodes.ReflectedFaceNormals, normals.ReasonCode);
        Assert.Equal("degrees", normals.Bounds!.Unit);
        Assert.Equal(180, normals.Bounds.ObservedError);
    }

    /// <summary>Both-sided and explicitly nondrawn geometry have no orientation-selective visibility to correct.</summary>
    [Fact]
    public void BothSidedAndNoDrawInstancesAreInapplicable()
    {
        ModelDocument[] sources =
        [
            Document(Material(doubleSided: true)),
            Document(Material(new SceneRenderState(cull: SceneCullMode.FrontAndBack))),
            Document(Material(), noDrawNode: true),
            Document(Material(), noDrawPrimitive: true)
        ];
        foreach (var source in sources)
        {
            var row = Assert.Single(Rows(source));
            Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
            Assert.Equal(BlendReasonCodes.ReflectedFacesInapplicable, row.ReasonCode);
            Assert.Null(row.Bounds);
        }

        var culled = Material(new SceneRenderState(cull: SceneCullMode.FrontAndBack));
        var current = Assert.Single(Plan(Document(culled)).Fidelity.Rows, row => row.FeatureId == "renderState/cull");
        Assert.Equal(ModelFidelityOutcome.Converted, current.Outcome);
        Assert.Contains("independently of its transform controller", current.Description, StringComparison.Ordinal);
        var legacy = Assert.Single(Plan(Document(culled, null)).Fidelity.Rows,
            row => row.FeatureId == "renderState/cull");
        Assert.Equal(ModelFidelityOutcome.Degraded, legacy.Outcome);
    }

    /// <summary>A missing material remains a declared culling gap instead of acquiring an unverified default.</summary>
    [Fact]
    public void MissingMaterialRemainsExplicit()
    {
        var row = Assert.Single(Rows(Document(null)));
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.ReflectedFacesMissingMaterial, row.ReasonCode);
        Assert.Equal(1, row.Bounds!.ObservedError);
    }

    /// <summary>Repeated labels and a shared mesh do not collapse the identities of oppositely transformed placements.</summary>
    [Fact]
    public void SharedMeshPlacementsReceiveIndependentRows()
    {
        var source = new ModelDocument("fixture", "placements", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateScale(-1, 1, 1), meshIndex: 0)
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2], 0)])],
            [Material()]) { ReflectedFaces = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding) };
        var rows = VisibilityRows(source);
        Assert.Equal(2, rows.Count);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 0), rows[0].Target);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 1), rows[1].Target);
        Assert.All(rows, row => Assert.Contains("evaluated final", row.Description, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Reflection construction and original clip metadata select their required package schema while the established
    ///     static or numeric evaluation layout remains explicit.
    /// </summary>
    /// <param name="animated">Whether the document supplies a native numeric clip.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReflectionPackagesSelectRequiredVersionAndRetainExactEvidence(bool animated)
    {
        var evidence = "  renderer evidence\r\n" + new string('x', 9000) + "\t";
        var document = Document(Material(), evidence: evidence, animated: animated);
        var plan = Plan(document);
        var declaration = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "reflectedFaces");
        Assert.Equal(ModelFidelityOutcome.Metadata, declaration.Outcome);
        Assert.True(declaration.Description.Length < 8192);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(
            animated
                ? BlenderPackageManifest.AnimationSourceMetadataPackageVersion
                : BlenderPackageManifest.ReflectedFacesPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(animated ? 4 : 2, package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.Equal(evidence, package.Root.GetProperty("reflectedFaces").GetProperty("evidence").GetString());
    }

    /// <summary>Absence of a source reflection policy preserves the established package and supplies no reflection inference.</summary>
    [Fact]
    public async Task AbsentDeclarationRetainsExistingBehavior()
    {
        var document = Document(Material(), null);
        Assert.Empty(Rows(document));
        Assert.DoesNotContain(Plan(document).Fidelity.Rows,
            row => row.FeatureId.StartsWith("reflectedFaces", StringComparison.Ordinal));
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.False(package.Root.TryGetProperty("evaluationVersion", out _));
    }

    /// <summary>Constructs one effective material without changing its source culling declarations.</summary>
    /// <param name="state">Optional exact raster state.</param>
    /// <param name="doubleSided">The portable fallback.</param>
    /// <param name="unlit">Whether lighting is inactive.</param>
    /// <returns>An immutable material.</returns>
    private static SceneMaterial Material(SceneRenderState? state = null, bool doubleSided = false, bool unlit = true)
    {
        return new SceneMaterial("material", Vector4.One, doubleSided: doubleSided, unlit: unlit)
            { RenderState = state };
    }

    /// <summary>Creates one indexed triangle placement and an optional reflected skin, without sampling or invoking Blender.</summary>
    /// <param name="material">The declared material, or null to retain the missing-material case.</param>
    /// <param name="rule">The optional document-wide source policy.</param>
    /// <param name="skinned">Binds all vertices to one reflected joint.</param>
    /// <param name="noDrawNode">Marks the placement nondrawn.</param>
    /// <param name="noDrawPrimitive">Marks its primitive nondrawn.</param>
    /// <param name="evidence">Verbatim source evidence.</param>
    /// <param name="animated">Adds one native translation clip.</param>
    /// <returns>A structurally complete fixture.</returns>
    private static ModelDocument Document(SceneMaterial? material,
        SceneReflectedFaceRule? rule = SceneReflectedFaceRule.DrawnWinding,
        bool skinned = false, bool noDrawNode = false, bool noDrawPrimitive = false, string? evidence = null,
        bool animated = false)
    {
        return new ModelDocument("fixture", "reflection", [new SceneDefinition("scene", skinned ? [0, 1] : [0])],
            skinned
                ?
                [
                    new SceneNode("placement", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                            meshIndex: 0, skinIndex: 0)
                        { Role = noDrawNode ? SceneNodeRole.NoDraw : null },
                    new SceneNode("joint", Matrix4x4.CreateScale(-1, 1, 1))
                ]
                :
                [
                    new SceneNode("placement", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(-1, 1, 1)),
                            meshIndex: 0)
                        { Role = noDrawNode ? SceneNodeRole.NoDraw : null }
                ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
                            material is null ? null : 0,
                            skinInfluences: skinned ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null)
                        { Purpose = noDrawPrimitive ? ScenePrimitivePurpose.NoDraw : ScenePrimitivePurpose.Render }
                ])
            ],
            material is null ? [] : [material],
            skins: skinned ? [new SceneSkin("skin", [1], [Matrix4x4.Identity])] : [],
            animations: animated
                ?
                [
                    new SceneAnimation("move", [], transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])
                    ], durationSeconds: 1)
                ]
                : [],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp)
        {
            ReflectedFaces = rule is { } declared
                ? new SceneReflectedFaces(declared, SceneValueProvenance.ReverseEngineered, evidence)
                : null
        };
    }

    /// <summary>Runs only the portable reflection classifier over a structurally validated fixture.</summary>
    /// <param name="document">The immutable test document.</param>
    /// <returns>Every per-instance reflection row.</returns>
    private static List<ModelFidelityRow> Rows(ModelDocument document)
    {
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        var rows = new List<ModelFidelityRow>();
        BlendReflectedFaceAdmission.AddRows(document, rows, token: TestContext.Current.CancellationToken);
        return rows;
    }

    /// <summary>Selects visibility rows without conflating the independent normal qualification.</summary>
    /// <param name="document">The test document.</param>
    /// <returns>The exact primitive-zero row for each placement.</returns>
    private static List<ModelFidelityRow> VisibilityRows(ModelDocument document)
    {
        return Rows(document).Where(row => row.FeatureId == "reflectedFaces/primitive/0").ToList();
    }

    /// <summary>Uses the actual shared admission path without locating or launching Blender.</summary>
    /// <param name="document">The test document.</param>
    /// <returns>The complete writer plan.</returns>
    private static BlendWritePlan Plan(ModelDocument document)
    {
        return BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
    }
}
