// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks clearcoat preservation through the production dump's generated material and source metadata.</summary>
public sealed class ClearcoatDumpTests
{
    /// <summary>Portable maps and exact source scalars remain distinct even when summary derivation clips source values.</summary>
    [Fact]
    public void GeneratedMetadataRetainsSourceScalarsRolesAndBindings()
    {
        var roles = new[]
        {
            SceneTextureLayerRole.Clearcoat, SceneTextureLayerRole.ClearcoatRoughness,
            SceneTextureLayerRole.ClearcoatNormal
        };
        var equation = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        var layers = roles.Select((role, index) => new SceneTextureLayer(role,
            new SceneTextureBinding(index, 2 - index)
            {
                TextureCoordinateSet = index % 2,
                Transform = new SceneTextureTransform(new Vector2(index, .25f), new Vector2(2, -1), .125f * index)
                    { TextureCoordinateOverride = 1 }
            }, SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One)).ToArray();
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            layers, clearcoatFactor: 2, clearcoatRoughnessFactor: .375f, clearcoatNormalScale: -2);
        using var json = Dump(ClearcoatMaterialTests.Document(SceneMaterial.FromSource("coated source", source)));
        var material = json.RootElement.GetProperty("document").GetProperty("materials")[0];
        Assert.Equal(1f, material.GetProperty("clearcoatFactor").GetSingle());
        Assert.Equal(.375f, material.GetProperty("clearcoatRoughnessFactor").GetSingle());
        Assert.Equal(-2f, material.GetProperty("clearcoatNormalScale").GetSingle());
        Assert.Equal(JsonValueKind.Null, material.GetProperty("normalTexture").ValueKind);
        var retained = material.GetProperty("source");
        Assert.Equal(2f, retained.GetProperty("clearcoatFactor").GetSingle());
        Assert.Equal(.375f, retained.GetProperty("clearcoatRoughnessFactor").GetSingle());
        Assert.Equal(-2f, retained.GetProperty("clearcoatNormalScale").GetSingle());
        var names = new[] { "clearcoatTexture", "clearcoatRoughnessTexture", "clearcoatNormalTexture" };
        for (var index = 0; index < roles.Length; index++)
        {
            var layer = retained.GetProperty("layers")[index];
            Assert.Equal(roles[index].ToString(), layer.GetProperty("role").GetString());
            AssertBinding(index, material.GetProperty(names[index]));
            AssertBinding(index, layer.GetProperty("binding"));
        }
    }

    /// <summary>Checks independent image, sampler, coordinate selection and transform storage.</summary>
    /// <param name="index">The independently authored map occurrence.</param>
    /// <param name="binding">The actual generated JSON binding.</param>
    private static void AssertBinding(int index, JsonElement binding)
    {
        Assert.Equal(index, binding.GetProperty("imageIndex").GetInt32());
        Assert.Equal(2 - index, binding.GetProperty("samplerIndex").GetInt32());
        Assert.Equal(index % 2, binding.GetProperty("textureCoordinateSet").GetInt32());
        var transform = binding.GetProperty("transform");
        Assert.Equal(1, transform.GetProperty("textureCoordinateOverride").GetInt32());
        Assert.Equal(.125f * index, transform.GetProperty("rotation").GetSingle());
        Singles([index, .25f], transform.GetProperty("offset"));
        Singles([2, -1], transform.GetProperty("scale"));
    }
}
