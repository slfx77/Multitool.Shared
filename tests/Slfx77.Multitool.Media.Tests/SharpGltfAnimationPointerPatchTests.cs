// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks numeric pointer channels through the maintained dependency's actual strict serializer and reader.</summary>
public sealed class SharpGltfAnimationPointerPatchTests
{
    private const string PointerExtension = "KHR_animation_pointer";
    private const string BaseColorPath = "/materials/0/pbrMetallicRoughness/baseColorFactor";
    private const string TransformPath = "/materials/0/pbrMetallicRoughness/baseColorTexture/extensions/KHR_texture_transform/";
    private const string StrengthPath = "/materials/0/extensions/KHR_materials_emissive_strength/emissiveStrength";
    private const string SpecularPath = "/materials/0/extensions/KHR_materials_specular/specularColorFactor";

    /// <summary>Scalar cubic derivatives and non-unit key intervals survive storage without runtime sampler assumptions.</summary>
    [Fact]
    public void ScalarCubicPointerRoundTrips()
        => AssertCubicRoundTrip(StrengthPath, DimensionType.SCALAR, 2f, 3f, 4f, .25f, -.5f);

    /// <summary>Texture-transform pairs retain numeric component order and signed derivatives.</summary>
    [Fact]
    public void Vector2CubicPointerRoundTrips()
        => AssertCubicRoundTrip(TransformPath + "offset", DimensionType.VEC2,
            new Vector2(-2, 3), new Vector2(4, -5), new Vector2(6, 7), new Vector2(.25f, -.5f), new Vector2(-.75f, 1));

    /// <summary>Emissive RGB stays a numeric vector rather than receiving direction normalization.</summary>
    [Fact]
    public void Vector3CubicPointerRoundTrips()
        => AssertCubicRoundTrip("/materials/0/emissiveFactor", DimensionType.VEC3,
            new Vector3(.1f, .2f, .3f), new Vector3(.2f, .4f, .6f), new Vector3(.3f, .5f, .7f),
            new Vector3(.01f, -.02f, .03f), new Vector3(-.03f, .02f, -.01f));

    /// <summary>RGBA values with non-unit lengths and signed tangents never enter quaternion conversion.</summary>
    [Fact]
    public void Vector4CubicPointerRoundTripsWithoutNormalization()
        => AssertCubicRoundTrip(BaseColorPath, DimensionType.VEC4,
            new Vector4(.25f, .5f, .75f, 1), new Vector4(.5f, .75f, 1, .25f), new Vector4(.75f, 1, .25f, .5f),
            new Vector4(.01f, -.02f, .03f, -.04f), new Vector4(-.04f, .03f, -.02f, .01f));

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
        SharpGLTF.Reflection.FieldInfo.Verify(model, path);
        AssertOmittedDefault(model, path);
        var animation = model.CreateAnimation("default field");
        if (path == BaseColorPath)
            animation.DangerousCreatePointerChannel(path, new Dictionary<float, Vector4> { [0] = Vector4.One, [1] = new(.5f) });
        else if (path is StrengthPath || path.EndsWith("/rotation", StringComparison.Ordinal))
            animation.DangerousCreatePointerChannel(path, new Dictionary<float, float> { [0] = 1, [1] = 2 });
        else if (path.StartsWith(TransformPath, StringComparison.Ordinal))
            animation.DangerousCreatePointerChannel(path, new Dictionary<float, Vector2> { [0] = Vector2.Zero, [1] = Vector2.One });
        else
            animation.DangerousCreatePointerChannel(path, new Dictionary<float, Vector3> { [0] = Vector3.Zero, [1] = Vector3.One });
        model.UseAnimationPointer();

        var restored = RoundTrip(model);

        Assert.Equal(path, Assert.Single(Assert.Single(restored.LogicalAnimations).Channels).TargetPointerPath);
        SharpGLTF.Reflection.FieldInfo.Verify(restored, path);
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
        Assert.Throws<ArgumentException>(() => animation.DangerousCreatePointerChannel<float>(StrengthPath, ScalarKeys()));
        Assert.Empty(animation.Channels);
        Assert.Empty(model.LogicalAccessors);

        animation.DangerousCreatePointerChannel<float>(StrengthPath, ScalarKeys(), verifyBackingFieldExists: false);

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
        if (declare) model.UseAnimationPointer(required);

        var restored = RoundTrip(model);

        Assert.Contains(PointerExtension, restored.ExtensionsUsed);
        Assert.Equal(declare && required, restored.ExtensionsRequired.Contains(PointerExtension));
    }

    /// <summary>Serializes original numeric tuples and independently checks channel JSON and decoded accessor values.</summary>
    /// <typeparam name="T">An ordinary scalar or numeric vector type.</typeparam>
    /// <param name="path">The exact mutable property pointer.</param><param name="dimensions">Expected accessor shape.</param>
    /// <param name="first">First numeric value.</param><param name="middle">Interior numeric value.</param>
    /// <param name="last">Last numeric value.</param><param name="outgoing">Explicit outgoing derivative.</param>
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
        Assert.Equal(original, keys.OrderBy(static pair => pair.Key).Select(static pair => (pair.Key, pair.Value)).ToArray());
        Assert.Contains(PointerExtension, restored.ExtensionsUsed);
        Assert.Contains(PointerExtension, restored.ExtensionsRequired);
        var target = animationJson.GetProperty("channels")[0].GetProperty("target");
        Assert.Equal("pointer", target.GetProperty("path").GetString());
        Assert.False(target.TryGetProperty("node", out _));
        Assert.Equal(path, target.GetProperty("extensions").GetProperty(PointerExtension).GetProperty("pointer").GetString());
    }

    /// <summary>Uses strict write/read defaults rather than sanitizing or evaluating the dependency's cubic runtime sampler.</summary>
    /// <param name="model">A complete in-memory pointer fixture.</param><returns>The serialized and reloaded model.</returns>
    private static ModelRoot RoundTrip(ModelRoot model) => ModelRoot.ParseGLB(
        model.WriteGLB(new WriteSettings { Validation = ValidationMode.Strict }), new ReadSettings { Validation = ValidationMode.Strict });

    /// <summary>Verifies that a default final property is absent while all its enclosing JSON objects remain present.</summary>
    /// <param name="model">The original or reloaded model.</param><param name="path">The complete pointer.</param>
    private static void AssertOmittedDefault(ModelRoot model, string path)
    {
        using var json = JsonDocument.Parse(model.GetJsonPreview());
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = json.RootElement;
        for (var index = 0; index + 1 < parts.Length; index++)
            current = current.ValueKind == JsonValueKind.Array
                ? current[int.Parse(parts[index], System.Globalization.CultureInfo.InvariantCulture)] : current.GetProperty(parts[index]);
        Assert.False(current.TryGetProperty(parts[^1], out _));
    }

    /// <summary>Provides ordinary derivative tuples with unused boundary derivatives already zero.</summary>
    /// <returns>Two independent source keys.</returns>
    private static Dictionary<float, (float TangentIn, float Value, float TangentOut)> ScalarKeys() =>
        new() { [0] = (0, 1, .25f), [2] = (-.5f, 2, 0) };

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
