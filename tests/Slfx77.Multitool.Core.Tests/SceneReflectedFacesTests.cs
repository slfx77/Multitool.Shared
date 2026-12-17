// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact reflection metadata, conservative legacy admission and composition ownership.</summary>
public sealed class SceneReflectedFacesTests
{
    /// <summary>The source declaration and its verbatim evidence survive the reflection-free exact dump writer.</summary>
    [Fact]
    public void ExactDumpRetainsRuleAndEvidenceWithoutClaimingRendererSupport()
    {
        const string evidence = "  source PC path\r\nno determinant compensation  ";
        var declaration = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding,
            SceneValueProvenance.ReverseEngineered, evidence);
        var document = Document(declaration);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        using var json = ModelDumpJsonTestHelper.Dump(document);
        var retained = json.RootElement.GetProperty("document").GetProperty("reflectedFaces");
        Assert.Equal("DrawnWinding", retained.GetProperty("rule").GetString());
        Assert.Equal("ReverseEngineered", retained.GetProperty("provenance").GetString());
        Assert.Equal(evidence, retained.GetProperty("evidence").GetString());
        Assert.Same(declaration, document.ReflectedFaces);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Neither a raw rule nor an unknown provenance number becomes a declared behavior.</summary>
    [Fact]
    public void UndefinedValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneReflectedFaces((SceneReflectedFaceRule)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront,
            (SceneValueProvenance)99));
    }

    /// <summary>Equal independently allocated declarations compose without replacing their original evidence.</summary>
    [Fact]
    public void CompositionRetainsTheCommonDeclaration()
    {
        var first = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.Assumed,
            "assumption");
        var second = new SceneReflectedFaces(first.Rule, first.Provenance, first.Evidence);
        var result = Compose(Document(first), Document(second));
        Assert.Same(first, result.Document.ReflectedFaces);
        Assert.Equal(SceneValueProvenance.Assumed, result.Document.ReflectedFaces!.Provenance);
    }

    /// <summary>Composition cannot flatten different source policies or upgrade one source's evidence.</summary>
    /// <param name="difference">The particular incompatible declaration.</param>
    [Theory]
    [InlineData("unknown")]
    [InlineData("rule")]
    [InlineData("provenance")]
    [InlineData("evidence")]
    public void CompositionRejectsConflictingSourceDeclarations(string difference)
    {
        var first = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.Assumed, "same");
        var second = difference switch
        {
            "unknown" => null,
            "rule" => new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront, first.Provenance, first.Evidence),
            "provenance" => new SceneReflectedFaces(first.Rule, SceneValueProvenance.ReverseEngineered, first.Evidence),
            _ => new SceneReflectedFaces(first.Rule, first.Provenance, "different")
        };
        Assert.Throws<NotSupportedException>(() => Compose(Document(first), Document(second)));
        Assert.Throws<NotSupportedException>(() => Compose(Document(second), Document(first)));
    }

    /// <summary>Builds a one-node source with no fabricated geometry or reflection policy.</summary>
    private static ModelDocument Document(SceneReflectedFaces? declaration)
    {
        return new ModelDocument("fixture", "reflection", [new SceneDefinition("scene", [0])],
                [new SceneNode("root", Matrix4x4.Identity)], [])
            { ReflectedFaces = declaration };
    }

    /// <summary>Composes two separate source occurrences with explicit unit placement.</summary>
    private static ModelCompositionResult Compose(ModelDocument first, ModelDocument second)
    {
        return ModelSceneComposer.Compose("combined",
            [
                new ModelScenePlacement("first", first, Matrix4x4.Identity),
                new ModelScenePlacement("second", second, Matrix4x4.Identity)
            ],
            new SceneUnits(1), cancellationToken: TestContext.Current.CancellationToken);
    }
}
