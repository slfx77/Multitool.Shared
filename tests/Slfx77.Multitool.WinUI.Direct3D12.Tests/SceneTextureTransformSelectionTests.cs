using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks transformed per-map GPU staging while retaining vertex identity and authored tangent bases.</summary>
public sealed class SceneTextureTransformSelectionTests
{
    /// <summary>Eight maps can share one image while independently transforming their selected source coordinates.</summary>
    [Fact]
    public void MapsKeepIndependentTransformsAndAuthoredBasis()
    {
        var primitive = Primitive();
        var material = new SceneMaterial("maps", Vector4.One, Binding(1), unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0)
            {
                Transform = new SceneTextureTransform(new Vector2(4, -3), new Vector2(-1, 2))
                    { TextureCoordinateOverride = 1 }
            },
            OcclusionTexture = Binding(3), MetallicRoughnessTexture = Binding(4),
            SpecularTexture = Binding(5), EmissiveTexture = Binding(6), SpecularColorTexture = Binding(7),
            TransmissionTexture = new SceneTextureBinding(0, 0)
            {
                Transform = new SceneTextureTransform(new Vector2(8, -8), new Vector2(2, -3))
                    { TextureCoordinateOverride = 1 }
            }
        };
        var primary = primitive.Vertices[0].TexCoord;
        var selection = new SceneTextureCoordinateSelection(primitive, material);
        var mapped = selection.Read(0, primary);
        Assert.Equal(new Vector2(1.25f, -.25f), mapped.BaseColor);
        Assert.Equal(new Vector2(2, 3), mapped.Normal);
        Assert.Equal(new Vector2(3.25f, -2.25f), mapped.Occlusion);
        Assert.Equal(new Vector2(4.25f, -3.25f), mapped.MetallicRoughness);
        Assert.Equal(new Vector2(5.25f, -4.25f), mapped.Specular);
        Assert.Equal(new Vector2(6.25f, -5.25f), mapped.Emissive);
        Assert.Equal(new Vector2(7.25f, -6.25f), mapped.SpecularColor);
        Assert.Equal(new Vector2(12, -17), mapped.Transmission);
        Assert.Equal(new Vector2(.25f, .75f), primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(2, 3), primitive.AdditionalTextureCoordinates[0].Values[0]);
        var packed = SceneGpuVertex.FromRigidBasis(primitive.Vertices[0], Vector3.Zero, Vector3.UnitZ,
            new Vector4(1, 0, 0, -1), Matrix4x4.CreateScale(2, 3, 4), mapped);
        Assert.Equal(new Vector3(2, 0, 0), packed.Tangent);
        Assert.Equal(new Vector3(0, -3, 0), packed.Bitangent);
        Assert.Equal(mapped.Normal, packed.NormalTexCoord);
        Assert.Equal(mapped.Transmission, packed.TransmissionTexCoord);
        Assert.Equal(mapped, selection.Read(0, primary));
    }

    /// <summary>Large finite values may cancel without an overflowing intermediate discarding a representable UV.</summary>
    [Fact]
    public void FiniteCancellationDoesNotOverflowBeforeOffset()
    {
        var binding = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(-float.MaxValue, 0), new Vector2(float.MaxValue, 1)) };
        var channel = new SceneTextureCoordinateChannel(Primitive(), binding);
        Assert.Equal(new Vector2(float.MaxValue, 0), channel.Read(0, new Vector2(2, 0)));
    }

    /// <summary>Unrepresentable transformed UVs fail before upload rather than publishing nonfinite shader inputs.</summary>
    [Fact]
    public void UnrepresentableUvFailsWithoutMutatingTheSource()
    {
        var primitive = Primitive();
        var binding = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(Vector2.Zero, new Vector2(float.MaxValue, 1)) };
        var channel = new SceneTextureCoordinateChannel(primitive, binding);
        Assert.Throws<InvalidDataException>(() => channel.Read(0, new Vector2(2, 0)));
        Assert.Equal(new Vector2(.25f, .75f), primitive.Vertices[0].TexCoord);
    }

    /// <summary>A missing effective set cannot silently fall back to the binding's otherwise valid original domain.</summary>
    [Fact]
    public void MissingOverrideDomainIsRejected()
    {
        var binding = new SceneTextureBinding(0, 0)
            { Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 } };
        Assert.Throws<InvalidDataException>(() => new SceneTextureCoordinateChannel(Primitive(), binding));
    }

    /// <summary>Inactive transmission still validates its effective override rather than accepting a valid UV0 fallback.</summary>
    [Fact]
    public void ZeroTransmissionFactorDoesNotBypassOverrideDomainValidation()
    {
        var material = new SceneMaterial("inactive transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 0,
            TransmissionTexture = new SceneTextureBinding(0, 0)
            {
                Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 }
            }
        };

        Assert.Throws<InvalidDataException>(() => new SceneTextureCoordinateSelection(Primitive(), material));
    }

    /// <summary>Creates an independent translation using the same source image and sampler for every map.</summary>
    /// <param name="offset">Distinct U and negative V translation.</param>
    /// <returns>The original UV0 binding with its own immutable transform value.</returns>
    private static SceneTextureBinding Binding(float offset)
    {
        return new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(offset, -offset), Vector2.One) };
    }

    /// <summary>Supplies three original vertices and one distinguishable additional UV domain.</summary>
    /// <returns>Owned coordinates independent of all material maps.</returns>
    private static ScenePrimitive Primitive()
    {
        return new ScenePrimitive("triangle",
            Enumerable.Repeat(new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(.25f, .75f)), 3),
            [0, 1, 2],
            additionalTextureCoordinates: [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(2, 3), 3))]);
    }
}
