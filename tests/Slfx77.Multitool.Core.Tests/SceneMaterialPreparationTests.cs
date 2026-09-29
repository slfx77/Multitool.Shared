// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained adapter preparation requirements before any writer or renderer can consume a material.</summary>
public sealed class SceneMaterialPreparationTests
{
    /// <summary>Existing source materials acquire neither a preparation marker nor a corresponding inspection row.</summary>
    [Fact]
    public void OrdinarySourceDoesNotAcquirePreparationRequirements()
    {
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert);
        var summary = SceneMaterialSummary.Derive("ordinary", source);
        var document = Document(summary.Material);

        Assert.Null(source.RequiredPreparation);
        Assert.DoesNotContain(summary.Issues, issue => issue.Feature == "source-preparation");
        Assert.Empty(new ModelInfoDocument(document, TestContext.Current.CancellationToken)
            .MaterialPreparationRequirements);
        SceneValidation.RequirePreparedMaterials(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Nonblank codes and reasons retain their exact text, including whitespace and the maximum legal lengths.</summary>
    [Fact]
    public void RequirementRetainsExactTextAndInclusiveMaximumLengths()
    {
        const string code = " fixture.prepare ";
        const string reason = "  Resolve source alpha\nbefore rendering.  ";
        var original = new SceneMaterialPreparationRequirement(code, reason);
        var maximumCode = new string('c', SceneMaterialPreparationRequirement.MaximumCodeLength);
        var maximumReason = new string('r', SceneMaterialPreparationRequirement.MaximumReasonLength);
        var maximum = new SceneMaterialPreparationRequirement(maximumCode, maximumReason);

        Assert.Equal(code, original.Code);
        Assert.Equal(reason, original.Reason);
        Assert.Equal(maximumCode, maximum.Code);
        Assert.Equal(maximumReason, maximum.Reason);
    }

    /// <summary>Null, empty and whitespace-only requirements cannot masquerade as actionable adapter instructions.</summary>
    /// <param name="blank">The invalid text supplied independently as the code and reason.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public void RequirementRejectsBlankCodeAndReason(string? blank)
    {
        var codeFailure = Assert.ThrowsAny<ArgumentException>(() =>
            new SceneMaterialPreparationRequirement(blank!, "Prepare the original source."));
        var reasonFailure = Assert.ThrowsAny<ArgumentException>(() =>
            new SceneMaterialPreparationRequirement("fixture.prepare", blank!));

        Assert.Equal("code", codeFailure.ParamName);
        Assert.Equal("reason", reasonFailure.ParamName);
    }

    /// <summary>Each retained text field rejects its first excessive character instead of truncating original evidence.</summary>
    [Fact]
    public void RequirementRejectsOversizedCodeAndReason()
    {
        var codeFailure = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialPreparationRequirement(
                new string('c', SceneMaterialPreparationRequirement.MaximumCodeLength + 1), "Prepare."));
        var reasonFailure = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialPreparationRequirement("fixture.prepare",
                new string('r', SceneMaterialPreparationRequirement.MaximumReasonLength + 1)));

        Assert.Equal("code", codeFailure.ParamName);
        Assert.Equal("reason", reasonFailure.ParamName);
    }

    /// <summary>Ordinary field derivation exposes the original adapter requirement without consuming or resolving it.</summary>
    [Fact]
    public void SummaryRetainsRequirementAndItsExplanation()
    {
        var requirement = new SceneMaterialPreparationRequirement("fixture.alpha-routing",
            "Resolve palette alpha and original material flags before rendering.");
        var source = new SceneMaterialSource(new Vector4(.25f), true, SceneLightingModel.Lambert,
            requiredPreparation: requirement);

        var summary = SceneMaterialSummary.Derive("same name", source);

        Assert.Same(source, summary.Material.Source);
        Assert.Same(requirement, summary.Material.Source!.RequiredPreparation);
        Assert.Equal(source.BaseColor, summary.Material.BaseColor);
        var issue = Assert.Single(summary.Issues, item => item.Feature == "source-preparation");
        Assert.Contains(requirement.Code, issue.Description, StringComparison.Ordinal);
        Assert.Contains(requirement.Reason, issue.Description, StringComparison.Ordinal);
    }

    /// <summary>Unresolved source state is structurally valid, but the legacy rendering contract still rejects it.</summary>
    [Fact]
    public void UnresolvedPreparationPassesStructureButNotLegacyAdmission()
    {
        var requirement = new SceneMaterialPreparationRequirement("fixture.palette", "Resolve the original palette.");
        var document = Document(Material(requirement));

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Same(requirement, document.Materials[0].Source!.RequiredPreparation);
    }

    /// <summary>The common consumption guard reports the material's ordinal and original requirement before interpretation.</summary>
    [Fact]
    public void PreparedMaterialGuardRejectsUnresolvedSourceAndObservesCancellation()
    {
        var requirement = new SceneMaterialPreparationRequirement("fixture.external-texture",
            "Resolve the exact external image occurrence.");
        var document = Document(new SceneMaterial("same name", Vector4.One), Material(requirement));

        var failure = Assert.Throws<NotSupportedException>(() =>
            SceneValidation.RequirePreparedMaterials(document, TestContext.Current.CancellationToken));

        Assert.Contains("Material 1", failure.Message, StringComparison.Ordinal);
        Assert.Contains(requirement.Code, failure.Message, StringComparison.Ordinal);
        Assert.Contains(requirement.Reason, failure.Message, StringComparison.Ordinal);
        Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.RequirePreparedMaterials(document, new CancellationToken(true)));
    }

    /// <summary>
    ///     Repeated placements share resource domains, while independent source copies retain their own preparation
    ///     identity.
    /// </summary>
    [Fact]
    public void CompositionPreservesRequirementsThroughMaterialCopiesAndPlacements()
    {
        var firstRequirement = new SceneMaterialPreparationRequirement("fixture.first", "Prepare first source.");
        var secondRequirement = new SceneMaterialPreparationRequirement("fixture.second", "Prepare second source.");
        var first = Document(Material(firstRequirement));
        var second = Document(Material(secondRequirement));

        var composed = ModelSceneComposer.Compose("combined",
            [
                new ModelScenePlacement("first", first, Matrix4x4.Identity),
                new ModelScenePlacement("repeated", first, Matrix4x4.CreateTranslation(5, 0, 0)),
                new ModelScenePlacement("independent", second, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            new SceneUnits(1, SceneValueProvenance.Authored),
            cancellationToken: TestContext.Current.CancellationToken);

        SceneValidation.ValidateStructure(composed.Document, TestContext.Current.CancellationToken);
        Assert.Equal(2, composed.Document.Materials.Count);
        Assert.Equal(composed.Placements[0].MaterialOffset, composed.Placements[1].MaterialOffset);
        Assert.NotEqual(composed.Placements[0].MaterialOffset, composed.Placements[2].MaterialOffset);
        foreach (var placement in composed.Placements)
        {
            var original = placement.Placement.Model.Materials[0];
            var material = composed.Document.Materials[placement.MaterialOffset];
            Assert.NotSame(original.Source, material.Source);
            Assert.Same(original.Source!.RequiredPreparation, material.Source!.RequiredPreparation);
            Assert.Equal(placement.MaterialOffset,
                composed.Document.Meshes[placement.MeshOffset].Primitives[0].MaterialIndex);
            var summary = SceneMaterialSummary.Derive(material.Name, material.Source, material.RenderState);
            Assert.Contains(summary.Issues, issue => issue.Feature == "source-preparation" &&
                                                     issue.Description.Contains(
                                                         original.Source.RequiredPreparation!.Code,
                                                         StringComparison.Ordinal));
        }

        Assert.Same(firstRequirement, first.Materials[0].Source!.RequiredPreparation);
        Assert.Same(secondRequirement, second.Materials[0].Source!.RequiredPreparation);
    }

    /// <summary>Inspection exposes source material ordinals even when labels and immutable requirement objects repeat.</summary>
    [Fact]
    public void InspectionRetainsDistinctMaterialOrdinalsWithoutAWriter()
    {
        var requirement = new SceneMaterialPreparationRequirement("fixture.inspect", "Prepare only after inspection.");
        var document = Document(new SceneMaterial("same name", Vector4.One), Material(requirement),
            Material(requirement));
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        var info = new ModelInfoDocument(document, TestContext.Current.CancellationToken);

        Assert.Equal([1, 2], info.MaterialPreparationRequirements.Select(item => item.MaterialIndex));
        Assert.All(info.MaterialPreparationRequirements, item => Assert.Same(requirement, item.Requirement));
        Assert.Equal(3, info.Vertices);
        Assert.Equal(1, info.Faces);
        var retained =
            Assert.IsAssignableFrom<IList<ModelMaterialPreparationInfo>>(info.MaterialPreparationRequirements);
        Assert.True(retained.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => retained.RemoveAt(0));
        Assert.Same(requirement, document.Materials[1].Source!.RequiredPreparation);
    }

    /// <summary>Inspection admits its inclusive row limit and refuses an additional requirement instead of dropping it.</summary>
    [Fact]
    public void InspectionBoundsPreparationRows()
    {
        var material = Material(new SceneMaterialPreparationRequirement("c", "r"));
        var limit = ModelInfoDocument.MaximumMaterialPreparationRequirements;
        var legal = Document(Enumerable.Repeat(material, limit).ToArray());

        var info = new ModelInfoDocument(legal, TestContext.Current.CancellationToken);

        Assert.Equal(limit, info.MaterialPreparationRequirements.Count);
        Assert.Equal(limit - 1, info.MaterialPreparationRequirements[^1].MaterialIndex);
        var excessive = Document(Enumerable.Repeat(material, limit + 1).ToArray());
        Assert.Throws<InvalidDataException>(() =>
            new ModelInfoDocument(excessive, TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated references count toward retained text admission instead of bypassing the aggregate character budget.</summary>
    [Fact]
    public void InspectionBoundsPreparationTextAcrossRepeatedRequirements()
    {
        var requirement = new SceneMaterialPreparationRequirement(
            new string('c', SceneMaterialPreparationRequirement.MaximumCodeLength),
            new string('r', SceneMaterialPreparationRequirement.MaximumReasonLength));
        var material = Material(requirement);
        var charactersPerRow = requirement.Code.Length + requirement.Reason.Length;
        var legalRows = ModelInfoDocument.MaximumMaterialPreparationTextCharacters / charactersPerRow;
        Assert.InRange(legalRows, 1, ModelInfoDocument.MaximumMaterialPreparationRequirements - 1);

        var legal = new ModelInfoDocument(Document(Enumerable.Repeat(material, legalRows).ToArray()),
            TestContext.Current.CancellationToken);

        Assert.Equal(legalRows, legal.MaterialPreparationRequirements.Count);
        var excessive = Document(Enumerable.Repeat(material, legalRows + 1).ToArray());
        Assert.Throws<InvalidDataException>(() =>
            new ModelInfoDocument(excessive, TestContext.Current.CancellationToken));
    }

    /// <summary>Retains one unresolved adapter requirement alongside otherwise ordinary unlit source factors.</summary>
    /// <param name="requirement">The exact immutable adapter instruction used by the fixture.</param>
    /// <returns>A source-retaining material whose display name deliberately provides no unique identity.</returns>
    private static SceneMaterial Material(SceneMaterialPreparationRequirement requirement)
    {
        return SceneMaterial.FromSource("same name", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert, requiredPreparation: requirement));
    }

    /// <summary>Places one triangle using material zero while retaining every additional material for source inspection.</summary>
    /// <param name="materials">The exact material index domain, including deliberately unused and duplicate-name entries.</param>
    /// <returns>A small document with no image bytes, writer registry or renderer dependencies.</returns>
    private static ModelDocument Document(params SceneMaterial[] materials)
    {
        return new ModelDocument("fixture", "same name", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("triangle", ScenePoseTestScenes.Vertices(), [0, 1, 2],
                        0)
                ])
            ], materials);
    }
}
