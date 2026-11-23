// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharpGLTF.Reflection;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks numeric pointer channels through the maintained dependency's actual strict serializer and reader.</summary>
public sealed class SharpGltfAnimationPointerPatchTests
{
    private const string PointerExtension = "KHR_animation_pointer";
    private const string BaseColorPath = "/materials/0/pbrMetallicRoughness/baseColorFactor";

    private const string TransformPath =
        "/materials/0/pbrMetallicRoughness/baseColorTexture/extensions/KHR_texture_transform/";

    private const string StrengthPath = "/materials/0/extensions/KHR_materials_emissive_strength/emissiveStrength";
    private const string SpecularPath = "/materials/0/extensions/KHR_materials_specular/specularColorFactor";

    /// <summary>Scalar cubic derivatives and non-unit key intervals survive storage without runtime sampler assumptions.</summary>
    [Fact]
    public void ScalarCubicPointerRoundTrips()
    {
        AssertCubicRoundTrip(StrengthPath, DimensionType.SCALAR, 2f, 3f, 4f, .25f, -.5f);
    }

    /// <summary>Texture-transform pairs retain numeric component order and signed derivatives.</summary>
    [Fact]
    public void Vector2CubicPointerRoundTrips()
    {
        AssertCubicRoundTrip(TransformPath + "offset", DimensionType.VEC2,
            new Vector2(-2, 3), new Vector2(4, -5), new Vector2(6, 7), new Vector2(.25f, -.5f), new Vector2(-.75f, 1));
    }

    /// <summary>Emissive RGB stays a numeric vector rather than receiving direction normalization.</summary>
    [Fact]
    public void Vector3CubicPointerRoundTrips()
    {
        AssertCubicRoundTrip("/materials/0/emissiveFactor", DimensionType.VEC3,
            new Vector3(.1f, .2f, .3f), new Vector3(.2f, .4f, .6f), new Vector3(.3f, .5f, .7f),
            new Vector3(.01f, -.02f, .03f), new Vector3(-.03f, .02f, -.01f));
    }

    /// <summary>RGBA values with non-unit lengths and signed tangents never enter quaternion conversion.</summary>
    [Fact]
    public void Vector4CubicPointerRoundTripsWithoutNormalization()
    {
        AssertCubicRoundTrip(BaseColorPath, DimensionType.VEC4,
            new Vector4(.25f, .5f, .75f, 1), new Vector4(.5f, .75f, 1, .25f), new Vector4(.75f, 1, .25f, .5f),
            new Vector4(.01f, -.02f, .03f, -.04f), new Vector4(-.04f, .03f, -.02f, .01f));
    }

    /// <summary>Spec-defined defaults remain valid pointer targets when their enclosing material or extension object exists.</summary>
    /// <param name="path">A complete mutable property whose default is omitted from serialized JSON.</param>
    [Theory]
    [InlineData(BaseColorPath)]
    [InlineData("/materials/0/emissiveFactor")]
    [InlineData(StrengthPath)]
    [InlineData(SpecularPath)]
    [InlineData(TransformPath + "offset")]
    [InlineData(TransformPath + "scale")]
    [InlineData(TransformPath + "rotation")]
    public void OmittedDefaultFieldsKeepTheirExistingBackingObjects(string path)
    {
        var model = Fixture();
        FieldInfo.Verify(model, path);
        AssertOmittedDefault(model, path);
        var animation = model.CreateAnimation("default field");
        if (path == BaseColorPath)
        {
            animation.DangerousCreatePointerChannel(path,
                new Dictionary<float, Vector4> { [0] = Vector4.One, [1] = new(.5f) });
        }
        else if (path is StrengthPath || path.EndsWith("/rotation", StringComparison.Ordinal))
        {
            animation.DangerousCreatePointerChannel(path, new Dictionary<float, float> { [0] = 1, [1] = 2 });
        }
        else if (path.StartsWith(TransformPath, StringComparison.Ordinal))
        {
            animation.DangerousCreatePointerChannel(path,
                new Dictionary<float, Vector2> { [0] = Vector2.Zero, [1] = Vector2.One });
        }
        else
        {
            animation.DangerousCreatePointerChannel(path,
                new Dictionary<float, Vector3> { [0] = Vector3.Zero, [1] = Vector3.One });
        }

        model.UseAnimationPointer();

        var restored = RoundTrip(model);

        Assert.Equal(path, Assert.Single(Assert.Single(restored.LogicalAnimations).Channels).TargetPointerPath);
        FieldInfo.Verify(restored, path);
        AssertOmittedDefault(restored, path);
        Assert.Contains(PointerExtension, restored.ExtensionsRequired);
    }

    /// <summary>Backing validation rejects bad object paths before any sampler, channel or key-accessor allocation.</summary>
    /// <param name="path">A malformed, absent or unsupported component path.</param>
    [Theory]
    [InlineData("materials/0/emissiveFactor")]
    [InlineData("/materials/3/emissiveFactor")]
    [InlineData("/materials/0/unknownFactor")]
    [InlineData("/materials/0/pbrMetallicRoughness/baseColorFactor/3")]
    [InlineData("/materials/0/extensions/KHR_missing/value")]
    public void CubicPointerRejectsMalformedBackingPathsBeforeAllocation(string path)
    {
        var model = Fixture();
        var animation = model.CreateAnimation("bad backing");
        var accessors = model.LogicalAccessors.Count;
        var buffers = model.LogicalBufferViews.Count;

        Assert.ThrowsAny<ArgumentException>(() => animation.DangerousCreatePointerChannel<float>(path, ScalarKeys()));

        Assert.Empty(animation.Channels);
        Assert.Equal(accessors, model.LogicalAccessors.Count);
        Assert.Equal(buffers, model.LogicalBufferViews.Count);
        using var json = JsonDocument.Parse(model.GetJsonPreview());
        Assert.False(json.RootElement.GetProperty("animations")[0].TryGetProperty("samplers", out _));
    }

    /// <summary>Absent intermediate objects still fail; only an explicit caller opt-out bypasses backing verification.</summary>
    [Fact]
    public void CubicPointerKeepsExplicitBackingVerificationOptOut()
    {
        var model = ModelRoot.CreateModel();
        model.CreateMaterial("no pbr or extensions");
        var animation = model.CreateAnimation("explicit opt out");
        Assert.Throws<ArgumentException>(() => animation.DangerousCreatePointerChannel<Vector4>(BaseColorPath,
            new Dictionary<float, (Vector4, Vector4, Vector4)> { [0] = (Vector4.Zero, Vector4.One, Vector4.Zero) }));
        Assert.Throws<ArgumentException>(() =>
            animation.DangerousCreatePointerChannel<float>(StrengthPath, ScalarKeys()));
        Assert.Empty(animation.Channels);
        Assert.Empty(model.LogicalAccessors);

        animation.DangerousCreatePointerChannel(StrengthPath, ScalarKeys(), false);

        Assert.Equal(StrengthPath, Assert.Single(animation.Channels).TargetPointerPath);
        Assert.Equal(2, model.LogicalAccessors.Count);
    }

    /// <summary>Optional pointer use remains optional unless the caller explicitly declares the required policy.</summary>
    /// <param name="declare">Whether the caller makes any declaration.</param>
    /// <param name="required">The declared consumer support policy.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PointerRequirementIsExplicitCallerPolicy(bool declare, bool required)
    {
        var model = Fixture();
        model.CreateAnimation("policy").DangerousCreatePointerChannel<float>(StrengthPath, ScalarKeys());
        if (declare)
        {
            model.UseAnimationPointer(required);
        }

        var restored = RoundTrip(model);

        Assert.Contains(PointerExtension, restored.ExtensionsUsed);
        Assert.Equal(declare && required, restored.ExtensionsRequired.Contains(PointerExtension));
    }

    /// <summary>Explicit ensures retain default backing objects and independently require each targeted extension.</summary>
    [Fact]
    public void EnsuredDefaultExtensionTargetsRoundTripWithRequiredPolicies()
    {
        var model = BoundMaterialFixture();
        var material = model.LogicalMaterials[0];
        var color = material.FindChannel("BaseColor")!.Value;
        Assert.Null(material.FindChannel("SpecularColor"));
        Assert.Null(color.TextureTransform);
        material.EnsureSpecularExtension();
        material.EnsureEmissiveStrengthExtension();
        var transform = color.EnsureTextureTransform();
        Assert.Same(transform, color.EnsureTextureTransform());
        Assert.Equal(Vector2.Zero, transform.Offset);
        Assert.Equal(Vector2.One, transform.Scale);
        Assert.Equal(0, transform.Rotation);
        Assert.Null(transform.TextureCoordinateOverride);
        material.IndexOfRefraction = 1.4f;
        var animation = model.CreateAnimation("ensured defaults");
        animation.DangerousCreatePointerChannel(SpecularPath,
            new Dictionary<float, Vector3> { [0] = Vector3.One, [1] = new(.5f) });
        animation.DangerousCreatePointerChannel(StrengthPath, new Dictionary<float, float> { [0] = 1, [1] = 2 });
        animation.DangerousCreatePointerChannel(TransformPath + "offset",
            new Dictionary<float, Vector2> { [0] = Vector2.Zero, [1] = Vector2.One });
        animation.DangerousCreatePointerChannel(TransformPath + "scale",
            new Dictionary<float, Vector2> { [0] = Vector2.One, [1] = new(2) });
        animation.DangerousCreatePointerChannel(TransformPath + "rotation",
            new Dictionary<float, float> { [0] = 0, [1] = .5f });
        model.UseAnimationPointer();
        string[] targetedExtensions =
            ["KHR_materials_specular", "KHR_materials_emissive_strength", "KHR_texture_transform"];
        foreach (var extension in targetedExtensions)
        {
            model.UseExtension(extension, false);
        }

        var optional = RoundTrip(model);
        foreach (var extension in targetedExtensions)
        {
            Assert.Contains(extension, optional.ExtensionsUsed);
            Assert.DoesNotContain(extension, optional.ExtensionsRequired);
        }

        foreach (var extension in targetedExtensions)
        {
            model.UseExtension(extension);
            model.UseExtension(extension, false);
        }

        var restored = RoundTrip(model);

        foreach (var path in new[]
                 {
                     SpecularPath, StrengthPath, TransformPath + "offset", TransformPath + "scale",
                     TransformPath + "rotation"
                 })
        {
            FieldInfo.Verify(restored, path);
            AssertOmittedDefault(restored, path);
        }

        foreach (var extension in targetedExtensions)
        {
            Assert.Contains(extension, restored.ExtensionsUsed);
            Assert.Contains(extension, restored.ExtensionsRequired);
        }

        Assert.Contains(PointerExtension, restored.ExtensionsRequired);
        Assert.Contains("KHR_materials_ior", restored.ExtensionsUsed);
        Assert.DoesNotContain("KHR_materials_ior", restored.ExtensionsRequired);
        Assert.Equal(5, Assert.Single(restored.LogicalAnimations).Channels.Count);
    }

    /// <summary>Ensuring existing backing objects preserves every material value, binding, sampler and transform override.</summary>
    [Fact]
    public void EnsuresPreserveExistingMaterialAndTextureState()
    {
        var model = BoundMaterialFixture();
        var material = model.LogicalMaterials[0];
        var color = material.FindChannel("BaseColor")!.Value;
        color.Color = new Vector4(.2f, .4f, .6f, .8f);
        material.FindChannel("MetallicRoughness")!.Value.SetFactor("MetallicFactor", .3f);
        material.FindChannel("MetallicRoughness")!.Value.SetFactor("RoughnessFactor", .7f);
        var emissive = material.FindChannel("Emissive")!.Value;
        emissive.SetFactor("EmissiveStrength", 3);
        emissive.Color = new Vector4(.1f, .2f, .3f, 1);
        material.EnsureSpecularExtension();
        var specular = material.FindChannel("SpecularColor")!.Value;
        specular.Color = new Vector4(.6f, .5f, .4f, 1);
        specular.SetTexture(2, color.Texture);
        material.FindChannel("SpecularFactor")!.Value.SetFactor("SpecularFactor", .75f);
        material.IndexOfRefraction = 1.4f;
        material.Alpha = AlphaMode.MASK;
        material.AlphaCutoff = .35f;
        material.DoubleSided = true;
        color.SetTransform(new Vector2(.1f, -.2f), new Vector2(2, 3), .4f, 3);
        var transform = color.TextureTransform;
        var texture = color.Texture;
        var sampler = texture.Sampler;
        var image = texture.PrimaryImage;
        using var before = JsonDocument.Parse(model.GetJsonPreview());

        material.EnsureSpecularExtension();
        material.EnsureEmissiveStrengthExtension();
        Assert.Same(transform, color.EnsureTextureTransform());
        Assert.Same(transform, color.EnsureTextureTransform());
        Assert.Same(texture, color.Texture);
        Assert.Same(sampler, color.TextureSampler);
        Assert.Same(image, color.Texture.PrimaryImage);
        using var after = JsonDocument.Parse(model.GetJsonPreview());
        Assert.Equal(before.RootElement.GetProperty("materials").GetRawText(),
            after.RootElement.GetProperty("materials").GetRawText());

        var restored = RoundTrip(model);

        using var reloaded = JsonDocument.Parse(restored.GetJsonPreview());
        foreach (var property in new[] { "materials", "textures", "samplers" })
        {
            Assert.Equal(before.RootElement.GetProperty(property).GetRawText(),
                reloaded.RootElement.GetProperty(property).GetRawText());
        }

        var restoredColor = restored.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        Assert.Equal(image.Content.Content.ToArray(), restoredColor.Texture.PrimaryImage.Content.Content.ToArray());
        Assert.Equal(1, restoredColor.TextureCoordinate);
        Assert.Equal(3, restoredColor.TextureTransform.TextureCoordinateOverride);
        Assert.Empty(restored.ExtensionsRequired);
    }

    /// <summary>A transform ensure cannot allocate an accidental default texture binding.</summary>
    [Fact]
    public void EnsureTransformRejectsMissingTextureWithoutMutation()
    {
        var model = ModelRoot.CreateModel();
        var material = model.CreateMaterial();
        material.InitializePBRMetallicRoughness();
        var before = model.GetJsonPreview();

        Assert.Throws<InvalidOperationException>(() =>
            material.FindChannel("BaseColor")!.Value.EnsureTextureTransform());

        Assert.Equal(before, model.GetJsonPreview());
        Assert.Empty(model.LogicalTextures);
        Assert.Null(material.FindChannel("BaseColor")!.Value.TextureTransform);
    }

    /// <summary>Unsupported extension declarations fail before changing either support list.</summary>
    /// <param name="extensionName">An empty, misspelled or unregistered extension name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("KHR_MATERIALS_specular")]
    [InlineData("KHR_unknown_extension")]
    public void ExtensionSupportPolicyRejectsUnknownNames(string extensionName)
    {
        var model = ModelRoot.CreateModel();

        Assert.ThrowsAny<ArgumentException>(() => model.UseExtension(extensionName));

        Assert.Empty(model.ExtensionsUsed);
        Assert.Empty(model.ExtensionsRequired);
    }

    /// <summary>Builds an ordinary PBR texture binding without any extension backing objects.</summary>
    /// <returns>A material with an explicit image, nondefault sampler and texture coordinate set.</returns>
    private static ModelRoot BoundMaterialFixture()
    {
        var model = ModelRoot.CreateModel();
        var material = model.CreateMaterial("bound material");
        material.InitializePBRMetallicRoughness();
        var image = model.UseImage(Fixture().LogicalImages[0].Content);
        var sampler = model.UseTextureSampler(TextureWrapMode.CLAMP_TO_EDGE, TextureWrapMode.MIRRORED_REPEAT,
            TextureMipMapFilter.NEAREST_MIPMAP_LINEAR, TextureInterpolationFilter.LINEAR);
        material.FindChannel("BaseColor")!.Value.SetTexture(1, model.UseTexture(image, sampler));
        return model;
    }

    /// <summary>Serializes original numeric tuples and independently checks channel JSON and decoded accessor values.</summary>
    /// <typeparam name="T">An ordinary scalar or numeric vector type.</typeparam>
    /// <param name="path">The exact mutable property pointer.</param>
    /// <param name="dimensions">Expected accessor shape.</param>
    /// <param name="first">First numeric value.</param>
    /// <param name="middle">Interior numeric value.</param>
    /// <param name="last">Last numeric value.</param>
    /// <param name="outgoing">Explicit outgoing derivative.</param>
    /// <param name="incoming">Explicit incoming derivative.</param>
    private static void AssertCubicRoundTrip<T>(string path, DimensionType dimensions, T first, T middle, T last,
        T outgoing, T incoming) where T : struct
    {
        var model = Fixture();
        var keys = new Dictionary<float, (T TangentIn, T Value, T TangentOut)>
        {
            [2.5f] = (incoming, last, default), [0] = (default, first, outgoing), [.75f] = (incoming, middle, outgoing)
        };
        var original = keys.OrderBy(static pair => pair.Key).Select(static pair => (pair.Key, pair.Value)).ToArray();
        model.CreateAnimation("numeric cubic").DangerousCreatePointerChannel<T>(path, keys);
        model.UseAnimationPointer();

        var restored = RoundTrip(model);

        var channel = Assert.Single(Assert.Single(restored.LogicalAnimations).Channels);
        Assert.Equal(path, channel.TargetPointerPath);
        Assert.Equal(PropertyPath.pointer, channel.TargetNodePath);
        Assert.Null(channel.TargetNode);
        var sampler = Assert.IsAssignableFrom<IAnimationSampler<T>>(channel.GetSamplerOrNull<T>());
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        using var json = JsonDocument.Parse(restored.GetJsonPreview());
        var animationJson = json.RootElement.GetProperty("animations")[0];
        var outputIndex = animationJson.GetProperty("samplers")[0].GetProperty("output").GetInt32();
        var output = restored.LogicalAccessors[outputIndex];
        Assert.Equal(dimensions, output.Dimensions);
        Assert.Equal(EncodingType.FLOAT, output.Encoding);
        Assert.False(output.Normalized);
        Assert.Equal(9, output.Count);
        Assert.Equal(original, sampler.GetCubicKeys().ToArray());
        Assert.Equal(original,
            keys.OrderBy(static pair => pair.Key).Select(static pair => (pair.Key, pair.Value)).ToArray());
        Assert.Contains(PointerExtension, restored.ExtensionsUsed);
        Assert.Contains(PointerExtension, restored.ExtensionsRequired);
        var target = animationJson.GetProperty("channels")[0].GetProperty("target");
        Assert.Equal("pointer", target.GetProperty("path").GetString());
        Assert.False(target.TryGetProperty("node", out _));
        Assert.Equal(path,
            target.GetProperty("extensions").GetProperty(PointerExtension).GetProperty("pointer").GetString());
    }

    /// <summary>Uses strict write/read defaults rather than sanitizing or evaluating the dependency's cubic runtime sampler.</summary>
    /// <param name="model">A complete in-memory pointer fixture.</param>
    /// <returns>The serialized and reloaded model.</returns>
    private static ModelRoot RoundTrip(ModelRoot model)
    {
        return ModelRoot.ParseGLB(
            model.WriteGLB(new WriteSettings { Validation = ValidationMode.Strict }),
            new ReadSettings { Validation = ValidationMode.Strict });
    }

    /// <summary>Verifies that a default final property is absent while all its enclosing JSON objects remain present.</summary>
    /// <param name="model">The original or reloaded model.</param>
    /// <param name="path">The complete pointer.</param>
    private static void AssertOmittedDefault(ModelRoot model, string path)
    {
        using var json = JsonDocument.Parse(model.GetJsonPreview());
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = json.RootElement;
        for (var index = 0; index + 1 < parts.Length; index++)
        {
            current = current.ValueKind == JsonValueKind.Array
                ? current[int.Parse(parts[index], CultureInfo.InvariantCulture)]
                : current.GetProperty(parts[index]);
        }

        Assert.False(current.TryGetProperty(parts[^1], out _));
    }

    /// <summary>Provides ordinary derivative tuples with unused boundary derivatives already zero.</summary>
    /// <returns>Two independent source keys.</returns>
    private static Dictionary<float, (float TangentIn, float Value, float TangentOut)> ScalarKeys()
    {
        return new Dictionary<float, (float TangentIn, float Value, float TangentOut)>
            { [0] = (0, 1, .25f), [2] = (-.5f, 2, 0) };
    }

    /// <summary>Loads real enclosing texture/material extension objects whose scalar/vector defaults are omitted.</summary>
    /// <returns>A valid strict material fixture with one inline PNG and no animation or accessor data.</returns>
    private static ModelRoot Fixture()
    {
        const string json = """
                            {
                              "asset": { "version": "2.0" },
                              "extensionsUsed": ["KHR_texture_transform", "KHR_materials_specular", "KHR_materials_emissive_strength"],
                              "materials": [{
                                "pbrMetallicRoughness": { "baseColorTexture": { "index": 0, "extensions": { "KHR_texture_transform": {} } } },
                                "extensions": { "KHR_materials_specular": {}, "KHR_materials_emissive_strength": {} }
                              }],
                              "textures": [{ "source": 0 }],
                              "images": [{ "uri": "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==" }]
                            }
                            """;
        var files = new Dictionary<string, ArraySegment<byte>> { ["fixture.gltf"] = Encoding.UTF8.GetBytes(json) };
        return ReadContext.CreateFromDictionary(files).ReadSchema2("fixture.gltf");
    }
}
