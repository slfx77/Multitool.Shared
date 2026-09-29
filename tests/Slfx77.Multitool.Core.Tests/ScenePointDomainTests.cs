// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit mesh-scoped source-point domains without inferring sharing from equal primitive counts.</summary>
public sealed class ScenePointDomainTests
{
    private static readonly int[] ExpectedPointIndices = [1, 3, 5];

    /// <summary>Material or attribute splits share one declared source count, including unused and sparse points.</summary>
    /// <param name="pointCount">The original domain extent, independent of its few referenced vertices.</param>
    [Theory]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public void SharedDomainCountsOnceAndRetainsSplitVertexAttributes(int pointCount)
    {
        var first = Primitive("first", "source-points", pointCount);
        var second = Primitive("second", "source-points", pointCount, differentUvs: true);
        var document = Document(new SceneMesh("split", [first, second]));

        var info = Inspect(document);

        Assert.Equal(pointCount, info.Vertices);
        Assert.Equal(2, info.Faces);
        Assert.NotEqual(first.Vertices[0].TexCoord, second.Vertices[0].TexCoord);
        Assert.Equal(first.Vertices[0].Position, second.Vertices[0].Position);
        Assert.Equal(3, first.Vertices.Count);
        Assert.Equal(3, second.Vertices.Count);
    }

    /// <summary>Absent, different and case-distinct identities keep equally sized primitive domains independent.</summary>
    /// <param name="firstDomain">The first declaration, or null for the legacy independent domain.</param>
    /// <param name="secondDomain">The second independent declaration.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("first", "second")]
    [InlineData("points", "POINTS")]
    public void EqualPointCountsDoNotImplySharedDomains(string? firstDomain, string? secondDomain)
    {
        var document = Document(new SceneMesh("independent",
            [Primitive("first", firstDomain), Primitive("second", secondDomain, offset: Vector3.UnitX * 10)]));

        var info = Inspect(document);

        Assert.Equal(14, info.Vertices);
        Assert.Equal(2, info.Faces);
    }

    /// <summary>The same identity in different meshes does not require matching sizes or matching source positions.</summary>
    [Fact]
    public void DomainIdentityIsScopedToEachMesh()
    {
        var document = Document(
            new SceneMesh("first", [Primitive("first", "points")]),
            new SceneMesh("second", [Primitive("second", "points", 9, Vector3.UnitX)]));

        var info = Inspect(document);

        Assert.Equal(16, info.Vertices);
        Assert.Equal(2, info.Faces);
    }

    /// <summary>Opting into sharing rejects contradictory original-domain declarations before inspection or composition.</summary>
    /// <param name="mismatch">Whether the second primitive contradicts the domain's count or a referenced point's position.</param>
    [Theory]
    [InlineData("count")]
    [InlineData("position")]
    public void SharedDomainConflictsFailStructuralValidation(string mismatch)
    {
        var second = Primitive("second", "points", mismatch == "count" ? 8 : 7,
            mismatch == "position" ? Vector3.UnitX : Vector3.Zero);
        var document = Document(new SceneMesh("conflict", [Primitive("first", "points"), second]));

        var failure = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));

        Assert.Contains(mismatch == "count" ? "point count" : "position", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Blank labels cannot accidentally opt independent primitives into a shared source domain.</summary>
    /// <param name="identity">The invalid explicit declaration; null remains the supported independent default.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" \t")]
    public void ExplicitDomainIdentityCannotBeBlank(string identity)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ScenePointIndices(7, [1, 3, 5], sourceDomainId: identity));
        Assert.Null(new ScenePointIndices(7, [1, 3, 5]).SourceDomainId);
    }

    /// <summary>
    ///     Composition shares the immutable declaration while preserving its mesh scope, and exact dumps retain the
    ///     identity.
    /// </summary>
    [Fact]
    public void CompositionAndDumpPreservePointDomainIdentity()
    {
        var first = Document(new SceneMesh("first",
            [Primitive("front", "points"), Primitive("back", "points", differentUvs: true)]));
        var second = Document(new SceneMesh("second",
            [Primitive("front", "points", 9), Primitive("back", "points", 9)]));
        var result = ModelSceneComposer.Compose("domains",
            [
                new ModelScenePlacement("first", first, Matrix4x4.Identity),
                new ModelScenePlacement("second", second, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Document.Meshes.Count);
        Assert.Same(first.Meshes[0].Primitives[0].PointIndices, result.Document.Meshes[0].Primitives[0].PointIndices);
        Assert.Same(second.Meshes[0].Primitives[0].PointIndices, result.Document.Meshes[1].Primitives[0].PointIndices);
        Assert.Equal(16, Inspect(result.Document).Vertices);
        using var dump = ModelDumpJsonTestHelper.Dump(result.Document);
        var meshes = dump.RootElement.GetProperty("document").GetProperty("meshes");
        for (var mesh = 0; mesh < 2; mesh++)
        {
            for (var primitive = 0; primitive < 2; primitive++)
            {
                var points = meshes[mesh].GetProperty("primitives")[primitive].GetProperty("pointIndices");
                Assert.Equal("points", points.GetProperty("sourceDomainId").GetString());
                Assert.Equal(mesh == 0 ? 7 : 9, points.GetProperty("pointCount").GetInt32());
                Assert.Equal(ExpectedPointIndices, ModelDumpJsonTestHelper.Integers(points.GetProperty("values")));
            }
        }
    }

    /// <summary>Creates one triangle whose point identities remain independent of split vertex attributes.</summary>
    /// <param name="name">The primitive label.</param>
    /// <param name="domain">Optional mesh-scoped source identity.</param>
    /// <param name="pointCount">The complete original domain, including unreferenced points.</param>
    /// <param name="offset">An optional position change used to check conflicting or independent domains.</param>
    /// <param name="differentUvs">Whether this primitive carries another seam's texture coordinates.</param>
    /// <returns>A primitive with three sparse original point identities.</returns>
    private static ScenePrimitive Primitive(string name, string? domain, int pointCount = 7,
        Vector3 offset = default, bool differentUvs = false)
    {
        var uv = differentUvs ? Vector2.One : Vector2.Zero;
        SceneVertex[] vertices =
        [
            new(offset, Vector3.UnitZ, Vector4.One, uv),
            new(offset + Vector3.UnitX, Vector3.UnitZ, Vector4.One, uv),
            new(offset + Vector3.UnitY, Vector3.UnitZ, Vector4.One, uv)
        ];
        return new ScenePrimitive(name, vertices, [0, 1, 2])
            { PointIndices = new ScenePointIndices(pointCount, [1, 3, 5], sourceDomainId: domain) };
    }

    /// <summary>Creates one original mesh instance per declaration without any material or animation interpretation.</summary>
    /// <param name="meshes">The independent mesh scopes in original order.</param>
    /// <returns>A complete structurally checkable source document.</returns>
    private static ModelDocument Document(params SceneMesh[] meshes)
    {
        return new ModelDocument("fixture", "point domains",
            [new SceneDefinition("scene", Enumerable.Range(0, meshes.Length))],
            meshes.Select((mesh, index) => new SceneNode(mesh.Name, Matrix4x4.Identity, meshIndex: index)), meshes);
    }

    /// <summary>Uses the structural admission required by the metadata-only inspection contract.</summary>
    /// <param name="document">The complete original or composed scene.</param>
    /// <returns>Point and face accounting after every declared domain is validated.</returns>
    private static ModelInfoDocument Inspect(ModelDocument document)
    {
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        return new ModelInfoDocument(document, TestContext.Current.CancellationToken);
    }
}
