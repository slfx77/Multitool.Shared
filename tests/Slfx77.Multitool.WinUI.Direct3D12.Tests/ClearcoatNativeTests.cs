// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks independent coat domains and explicit native capability boundaries on complete source documents.</summary>
public sealed class ClearcoatNativeTests
{
    /// <summary>Each coat map retains its own transformed source coordinates without changing the base map or tangents.</summary>
    [Fact]
    public void IndependentCoatCoordinatesReachTheGpuVertex()
    {
        var primitive = Primitive(true);
        var material = new SceneMaterial("coat", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatTexture = new SceneTextureBinding(0, 0)
                { Transform = new SceneTextureTransform(new Vector2(2, -1), new Vector2(2, 3)) },
            ClearcoatRoughnessTexture = new SceneTextureBinding(0, 0)
            {
                TextureCoordinateSet = 1, Transform = new SceneTextureTransform(new Vector2(-3, 4), new Vector2(-2, 1))
            },
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0)
            {
                Transform = new SceneTextureTransform(new Vector2(7, -2), Vector2.One)
                    { TextureCoordinateOverride = 1 }
            }
        };
        var coordinates = new SceneTextureCoordinateSelection(primitive, material)
            .Read(0, primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(.25f, .75f), coordinates.BaseColor);
        Assert.Equal(new Vector2(2.5f, 1.25f), coordinates.Clearcoat);
        Assert.Equal(new Vector2(-7, 7), coordinates.ClearcoatRoughness);
        Assert.Equal(new Vector2(9, 1), coordinates.ClearcoatNormal);
        var vertex = SceneGpuVertex.FromRigidBasis(primitive.Vertices[0], Vector3.Zero, Vector3.UnitZ,
            primitive.Tangents!.Values[0], Matrix4x4.Identity, coordinates);
        Assert.Equal(coordinates.Clearcoat, vertex.ClearcoatTexCoord);
        Assert.Equal(coordinates.ClearcoatRoughness, vertex.ClearcoatRoughnessTexCoord);
        Assert.Equal(coordinates.ClearcoatNormal, vertex.ClearcoatNormalTexCoord);
        Assert.Equal(Vector3.UnitX, vertex.Tangent);
        Assert.Equal(Vector3.UnitY, vertex.Bitangent);
        Assert.Equal(new Vector2(.25f, .75f), primitive.Vertices[0].TexCoord);
    }

    /// <summary>Absent coat normals stay disabled even when base normals are mapped; coat strengths are independent.</summary>
    [Fact]
    public void FactorsAndNormalModesDoNotInheritBasePerturbation()
    {
        var material = new SceneMaterial("coat", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatFactor = .625f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = -.5f,
            NormalTexture = new SceneTextureBinding(0, 0), NormalScale = 9
        };
        Assert.Equal(new Vector4(.625f, .375f, -.5f, 0),
            SceneShaderConstants.CreateClearcoatFlags(material, Primitive(false)));
        var mapped = new SceneMaterial("mapped", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatFactor = .625f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = -.5f,
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0)
        };
        Assert.Equal(new Vector4(.625f, .375f, -.5f, 1),
            SceneShaderConstants.CreateClearcoatFlags(mapped, Primitive(true)));
        Assert.Equal(new Vector4(.625f, .375f, -.5f, 2),
            SceneShaderConstants.CreateClearcoatFlags(mapped, Primitive(false)));
        Assert.Equal(new Vector4(0, 0, 1, 0), SceneShaderConstants.CreateClearcoatFlags(null, Primitive(true)));
    }

    /// <summary>A coat-only normal requires authored tangents; a base map permits the existing derivative path.</summary>
    /// <param name="tangents">Whether the fixture retains authored tangents.</param>
    /// <param name="baseNormal">Whether the base normal map establishes a generated tangent-space path.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void QualifiedCoatNormalIsAdmitted(bool tangents, bool baseNormal)
    {
        var material = new SceneMaterial("coat", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0),
            NormalTexture = baseNormal ? new SceneTextureBinding(0, 0) : null
        };
        var document = Document(material, Primitive(tangents));
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        var pose = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken)
            .CreateWorkspace(0, TestContext.Current.CancellationToken);
        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);
        Assert.Same(material, pose.Document.Materials[0]);
    }

    /// <summary>Inactive factors do not make an unqualified authored coat map disappear during admission.</summary>
    [Fact]
    public void MissingTangentSpaceAndMissingUvDomainAreExplicitFailures()
    {
        var material = new SceneMaterial("coat", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0)
        };
        var failure = Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(
            Document(material, Primitive(false)), 0, TestContext.Current.CancellationToken));
        Assert.Contains("tangent space", failure.Message, StringComparison.Ordinal);
        var missing = new SceneMaterial("missing UV", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatRoughnessTexture = new SceneTextureBinding(0, 0)
                { Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 } }
        };
        Assert.Throws<InvalidDataException>(() => new SceneTextureCoordinateSelection(Primitive(true), missing));
    }

    /// <summary>Lambert cannot silently discard any coat declaration and cancellation retains its normal boundary.</summary>
    [Fact]
    public void UnsupportedProfileAndCancellationRemainFailures()
    {
        var material = new SceneMaterial("Lambert", Vector4.One, unlit: false) { ClearcoatFactor = .5f };
        Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(
            Document(material, Primitive(true)), 0, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => NativeSceneMaterialAdmission.Validate(
            Document(Material(), Primitive(true)), 0, cancellation.Token));
    }

    /// <summary>Exact ordered source roles remain distinct despite sharing an image, sampler and binding.</summary>
    [Fact]
    public void SourceRolesResolveExactCoatOccurrences()
    {
        var binding = new SceneTextureBinding(0, 0);
        var multiply = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var roles = new[]
        {
            SceneTextureLayerRole.Clearcoat, SceneTextureLayerRole.ClearcoatRoughness,
            SceneTextureLayerRole.ClearcoatNormal
        };
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            roles.Select(role => new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One)),
            clearcoatFactor: .5f, clearcoatRoughnessFactor: .25f, clearcoatNormalScale: .75f);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource("coated", source, state);
        NativeSceneMaterialAdmission.Validate(Document(material, Primitive(true)), 0,
            TestContext.Current.CancellationToken);
        for (var i = 0; i < roles.Length; i++)
        {
            Assert.Equal(i, SceneAnimatedMaterialSource.ResolveLayer(material, binding, roles[i]));
        }

        var mismatch = new SceneMaterial("mismatch", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, Source = source, RenderState = state,
            ClearcoatFactor = .75f, ClearcoatRoughnessFactor = .25f, ClearcoatNormalScale = .75f,
            ClearcoatTexture = binding, ClearcoatRoughnessTexture = binding, ClearcoatNormalTexture = binding
        };
        Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.Validate(mismatch, 0));
    }

    /// <summary>Creates a portable lit material without activating the coat implicitly.</summary>
    private static SceneMaterial Material()
    {
        return new SceneMaterial("coat", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness };
    }

    /// <summary>Creates a triangle with a distinct second UV domain and optional authored tangent basis.</summary>
    /// <param name="tangents">Whether the original vertices supply an authored basis.</param>
    private static ScenePrimitive Primitive(bool tangents)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(.25f, .75f)),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            tangents: tangents ? new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3)) : null,
            additionalTextureCoordinates: [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(2, 3), 3))]);
    }

    /// <summary>Builds a complete immutable scene; image bytes are not decoded by material admission.</summary>
    /// <param name="material">The exact source material to retain.</param>
    /// <param name="primitive">The complete source geometry and UV domains.</param>
    private static ModelDocument Document(SceneMaterial material, ScenePrimitive primitive)
    {
        return new ModelDocument("test", "coat",
            [new SceneDefinition("scene", [0])], [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])], [material],
            [
                new SceneImage("pixel", Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg=="))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)]);
    }
}
