// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies original-node presentation retains placement identity and bounded invariant source facts.</summary>
public sealed class ModelInspectionSourcePresentationTests
{
    private static readonly IStringCatalog English = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

    /// <summary>Repeated model instances show original references while keeping their distinct picked targets and composition indices.</summary>
    [Fact]
    public void DuplicatePlacementsShowOriginalModelWithoutChangingPickedDomain()
    {
        var model = Source();
        var composition = ModelSceneComposer.Compose("level",
            [new("first", model, Matrix4x4.CreateTranslation(100, 0, 0)),
             new("second", model, Matrix4x4.CreateTranslation(200, 0, 0))],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        var domain = Domain(composition.Document);
        for (var placement = 0; placement < 2; placement++)
        {
            var target = new InspectionTarget(domain, placement);
            var composedIndex = composition.Placements[placement].NodeOffset;
            Assert.True(ModelInspectionSourceResolver.TryResolve(composition.Document, composition, domain, target,
                composedIndex, domain.SourceIdentity, domain.SourceGeneration, out var source));
            var detail = ModelInspectionSourcePresentation.Create(source!, domain, target, TestContext.Current.CancellationToken);
            Assert.Same(domain, detail.Domain);
            Assert.Same(target, detail.Target);
            Assert.Equal("same-node", detail.Title.Resolve(English));
            Assert.Equal("original-model", Value(detail.Facts, "Source model"));
            Assert.Equal("original:42", Value(detail.Facts, "Source identity"));
            Assert.Equal("0", Value(detail.Facts, "Original node index"));
            Assert.Equal(composedIndex.ToString(CultureInfo.InvariantCulture), Value(detail.Facts, "Composed node index"));
            Assert.Equal(placement == 0 ? "first" : "second", Value(detail.Facts, "Placement identity"));
            Assert.Equal("1.25, 2.5, 3.75, 1", Value(Section(detail, "Authored local transform").Properties, "Row 3"));
            Assert.Equal("1", Value(Section(detail, "Original node references").Properties, "Child 0 node index"));
            Assert.Equal("0", Value(Section(detail, "Primitive 0").Properties, "Material index"));
            Assert.Equal("source-material", Value(Section(detail, "Primitive 0").Properties, "Material name"));
            Assert.Equal("3", Value(Section(detail, "Primitive 0").Properties, "Stored vertices"));
            Assert.Equal("1", Value(Section(detail, "Primitive 0").Properties, "Triangles"));
            Assert.Equal("1", Value(Section(detail, "Original skin").Properties, "Joint 0 node index"));
            Assert.Empty(detail.Links);
            Assert.Null(detail.Text);
        }
    }

    /// <summary>Language changes affect shared captions without modifying source strings, identifiers or numeric spellings.</summary>
    [Fact]
    public void CaptionsLocalizeButSourceValuesAndDiagnosticCodesRemainInvariant()
    {
        var model = Source();
        var detail = Details(model);
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("fr-FR"), pseudoLocalize: true);
        Assert.NotEqual(detail.Caption!.Resolve(English), detail.Caption.Resolve(pseudo));
        foreach (var row in detail.Facts)
        {
            Assert.NotEqual(row.Name.Resolve(English), row.Name.Resolve(pseudo));
            if (row.Value.Resolve(English) != "None")
                Assert.Equal(row.Value.Resolve(English), row.Value.Resolve(pseudo));
        }
        var transform = Section(detail, "Authored local transform");
        foreach (var row in transform.Properties)
            Assert.Equal(row.Value.Resolve(English), row.Value.Resolve(pseudo));
        var metadata = Section(detail, "Node metadata");
        Assert.Equal("001 {unchanged}", Value(metadata.Properties, "key"));
        Assert.Equal("1.25", Value(metadata.Properties, "number"));
        Assert.Equal("Nested object (not expanded)", Value(metadata.Properties, "nested"));
        Assert.Equal("Array of 2 item(s) (not expanded)", Value(metadata.Properties, "array"));
        var warning = Assert.Single(Section(detail, "Source diagnostics").Properties);
        Assert.Equal("source.warning", warning.Name.Resolve(pseudo));
        Assert.Equal("original warning {value}", warning.Value.Resolve(pseudo));
        Assert.DoesNotContain(detail.Sections.SelectMany(section => section.Properties),
            row => row.Value.Resolve(English).Contains("hidden-json-value", StringComparison.Ordinal));
    }

    /// <summary>Direct source inspection reports absent placement identity and retains reader-supplied provenance.</summary>
    [Fact]
    public void DirectModelsRetainNullPlacementAndProvenanceWithoutInventedPaths()
    {
        var detail = Details(Source());
        Assert.Equal("None", Value(detail.Facts, "Placement identity"));
        Assert.Equal("models/source.mesh", Value(detail.Facts, "Source relative path"));
        Assert.Equal(new string('a', 64), Value(detail.Facts, "Source SHA-256"));
    }

    /// <summary>Displayed invalid cross-references and incomplete triangle triples fail instead of reporting another object.</summary>
    /// <param name="failure">The deliberately malformed displayed reference.</param>
    [Theory]
    [InlineData("mesh")]
    [InlineData("skin")]
    [InlineData("child")]
    [InlineData("material")]
    [InlineData("joint")]
    [InlineData("skeleton")]
    [InlineData("triangles")]
    [InlineData("transform")]
    public void MalformedDisplayedReferencesFail(string failure)
    {
        var matrix = Matrix4x4.Identity;
        if (failure == "transform") matrix.M11 = float.NaN;
        var node = new SceneNode("node", matrix, children: failure == "child" ? [9] : [],
            meshIndex: failure == "mesh" ? 9 : 0, skinIndex: failure == "skin" ? 9 : 0);
        var skin = new SceneSkin("skin", failure == "joint" ? [9] : [0], [Matrix4x4.Identity],
            skeletonRootNodeIndex: failure == "skeleton" ? 9 : 0);
        var primitive = new ScenePrimitive("primitive", Vertices(), failure == "triangles" ? [0, 1] : [0, 1, 2],
            materialIndex: failure == "material" ? 9 : 0);
        var model = new ModelDocument("test", "model", [new SceneDefinition("scene", [0])], [node],
            [new SceneMesh("mesh", [primitive])], [new SceneMaterial("material", Vector4.One)], skins: [skin]);
        Assert.Throws<InvalidDataException>(() => Details(model));
    }

    /// <summary>Oversized metadata remains discoverable through an explicit omission row without parsing or dumping its payload.</summary>
    [Fact]
    public void OversizedMetadataIsExplicitAndDoesNotPreventBoundedNodeDetails()
    {
        var json = "{\"large\":\"" + new string('x', ModelInspectionSourcePresentation.MaximumMetadataCharacters) + "\"}";
        var model = new ModelDocument("test", "model", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, extrasJson: json)], []);
        var detail = Details(model);
        var row = Assert.Single(Section(detail, "Node metadata").Properties);
        Assert.Equal("Metadata display limit", row.Name.Resolve(English));
        Assert.Contains("Metadata omitted:", row.Value.Resolve(English), StringComparison.Ordinal);
        Assert.DoesNotContain(new string('x', 32), row.Value.Resolve(English), StringComparison.Ordinal);
    }

    /// <summary>Many individually admissible metadata scopes cannot multiply the total copied display payload without bound.</summary>
    [Fact]
    public void AggregateMetadataBudgetPreservesEarlierScopesAndMarksLaterOmissions()
    {
        const string prefix = "{\"value\":\"";
        const string suffix = "\"}";
        var json = prefix + new string('x', ModelInspectionSourcePresentation.MaximumMetadataCharacters - prefix.Length - suffix.Length) + suffix;
        var primitive = new ScenePrimitive("primitive", Vertices(), [0, 1, 2], extrasJson: json);
        var scopeCount = ModelInspectionSourcePresentation.MaximumAggregateMetadataCharacters /
            ModelInspectionSourcePresentation.MaximumMetadataCharacters;
        var model = new ModelDocument("test", "model", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", Enumerable.Repeat(primitive, scopeCount + 1))]);
        var detail = Details(model);
        for (var index = 0; index < scopeCount; index++)
            Assert.Equal("value", Assert.Single(Section(detail, $"Primitive {index} metadata").Properties).Name.Resolve(English));
        var omitted = Assert.Single(Section(detail, $"Primitive {scopeCount} metadata").Properties);
        Assert.Equal("Metadata display limit", omitted.Name.Resolve(English));
        Assert.Contains("0-character display limit", omitted.Value.Resolve(English), StringComparison.Ordinal);
    }

    /// <summary>Node reference rows share the document budget and cancellation does not return a partially populated detail view.</summary>
    [Fact]
    public void ExcessiveRowsForeignTargetsAndCancellationPreventPublication()
    {
        var model = new ModelDocument("test", "model", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, Enumerable.Repeat(0, StructuredDocument.MaximumRows))], []);
        Assert.Throws<ArgumentOutOfRangeException>(() => Details(model));
        var source = new ModelInspectionSource(model, 0, null, 0);
        var domain = Domain(model);
        Assert.Throws<ArgumentException>(() => ModelInspectionSourcePresentation.Create(source, domain,
            new InspectionTarget(Domain(model), 0), TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() => ModelInspectionSourcePresentation.Create(source, domain,
            new InspectionTarget(domain, 0), new CancellationToken(canceled: true)));
    }

    /// <summary>Creates an original model with a mesh, a joint, metadata and source provenance for presentation checks.</summary>
    /// <returns>A valid immutable scene with stable source-local references.</returns>
    private static ModelDocument Source() => new("original-format", "original-model", [new SceneDefinition("scene", [0])],
        [new SceneNode("same-node", Matrix4x4.CreateTranslation(1.25f, 2.5f, 3.75f), children: [1], meshIndex: 0,
            skinIndex: 0, extrasJson: "{\"key\":\"001 {unchanged}\",\"number\":1.25,\"nested\":{\"deep\":\"hidden-json-value\"},\"array\":[1,2]}"),
         new SceneNode("same-node", Matrix4x4.Identity)],
        [new SceneMesh("mesh", [new ScenePrimitive("primitive", Vertices(), [0, 1, 2], materialIndex: 0,
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]))])],
        [new SceneMaterial("source-material", Vector4.One)], sourceIdentity: "original:42",
        skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity], skeletonRootNodeIndex: 1)],
        diagnostics: [new SceneDiagnostic("source.warning", DocumentText.Raw("original warning {value}"))])
        { SourceProvenance = new SceneSourceProvenance("models/source.mesh", new string('a', 64)) };

    /// <summary>Supplies a finite triangle without unrelated rendering inputs.</summary>
    /// <returns>Three source vertices in authored order.</returns>
    private static SceneVertex[] Vertices() =>
        [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)];

    /// <summary>Creates a direct-model domain with two provider occurrences whose mapping remains provider-owned.</summary>
    /// <param name="model">The exact source catalog.</param>
    /// <returns>A new current inspection identity.</returns>
    private static InspectionDomain Domain(ModelDocument model) => new(new object(), 7, model, new object(), new object(), 2);

    /// <summary>Creates a direct-source detail view using the caller's test cancellation token.</summary>
    /// <param name="model">The original source model.</param>
    /// <returns>The complete original-node presentation.</returns>
    private static StructuredDocument Details(ModelDocument model)
    {
        var domain = Domain(model);
        return ModelInspectionSourcePresentation.Create(new ModelInspectionSource(model, 0, null, 0), domain,
            new InspectionTarget(domain, 0), TestContext.Current.CancellationToken);
    }

    /// <summary>Finds one independently expected English section caption.</summary>
    /// <param name="document">The complete presentation.</param>
    /// <param name="title">The expected display caption.</param>
    /// <returns>The uniquely matching section.</returns>
    private static DocumentSection Section(StructuredDocument document, string title) =>
        Assert.Single(document.Sections, section => section.Title.Resolve(English) == title);

    /// <summary>Finds the invariant value under one independently expected English field caption.</summary>
    /// <param name="rows">The copied presentation rows.</param>
    /// <param name="name">The expected field caption.</param>
    /// <returns>The displayed value for the uniquely matching field.</returns>
    private static string Value(IEnumerable<DocumentProperty> rows, string name) =>
        Assert.Single(rows, row => row.Name.Resolve(English) == name).Value.Resolve(English);
}
