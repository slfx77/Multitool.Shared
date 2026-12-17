// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks exact native source admission and posed map coordinates without native GPU dependencies.</summary>
public sealed class NativeSceneAnimatedTextureTests
{
    /// <summary>Native coordinate selection consumes the current published pose after each complete pair swap.</summary>
    /// <param name="role">The shader map consuming its independent animated source occurrence.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor)]
    [InlineData(SceneTextureLayerRole.Transmission)]
    public void AlternatingSamplePairsUseCurrentUvInsteadOfTheInitialPose(SceneTextureLayerRole role)
    {
        var token = TestContext.Current.CancellationToken;
        var material = Material([Layer(role, Binding())], transmissionFactor: .75f);
        var document = Document(material, new SceneAnimation("seeks", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0),
                new SceneCurve(1, [0, 2], [-4, -8]))
        ]));
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, token);
        var primitive = document.Meshes[0].Primitives[0];
        evaluator.EvaluateRest(samples, token);
        var initialPose = samples.Pose;
        Assert.Equal(new Vector2(5, -5), Coordinate(new SceneTextureCoordinateSelection(primitive, material,
            samples.Pose, 0).Read(0, Vector2.Zero), role));

        evaluator.EvaluateClip(samples, 0, 0, token);
        Assert.NotSame(initialPose, samples.Pose);
        Assert.Equal(new Vector2(0, -5), Coordinate(new SceneTextureCoordinateSelection(primitive, material,
            samples.Pose, 0).Read(0, Vector2.Zero), role));

        evaluator.EvaluateClip(samples, 0, 2, token);
        Assert.Same(initialPose, samples.Pose);
        Assert.Equal(new Vector2(-4, -5), Coordinate(new SceneTextureCoordinateSelection(primitive, material,
            samples.Pose, 0).Read(0, Vector2.Zero), role));

        evaluator.EvaluateRest(samples, token);
        Assert.NotSame(initialPose, samples.Pose);
        Assert.Equal(new Vector2(5, -5), Coordinate(new SceneTextureCoordinateSelection(primitive, material,
            samples.Pose, 0).Read(0, Vector2.Zero), role));
        Assert.Equal(.75f, material.TransmissionFactor);
        Assert.Equal(4, samples.Revision);
        Assert.Same(document, samples.Pose.Document);
        Assert.Same(material, samples.Pose.Document.Materials[0]);
    }

    /// <summary>Equal bindings in different roles retain their original source ordinals through both authored clocks.</summary>
    [Fact]
    public void EveryMapUsesItsOwnSourceOccurrenceAndRestIsRestored()
    {
        SceneTextureLayerRole[] roles =
        [
            SceneTextureLayerRole.SpecularColor, SceneTextureLayerRole.Glow,
            SceneTextureLayerRole.BaseColor, SceneTextureLayerRole.Normal, SceneTextureLayerRole.MetallicRoughness,
            SceneTextureLayerRole.Specular, SceneTextureLayerRole.Occlusion, SceneTextureLayerRole.Transmission
        ];
        var binding = Binding();
        var material = Material(roles.Select(role => Layer(role, binding)), transmissionFactor: .625f);
        SceneAnimatedMaterialSource.Validate(material, 0);
        var tracks = roles.Select((_, index) => new ScenePropertyTrack(
            new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, index),
            new SceneCurve(1, [0, 4], [-index - 1, -index - 5]),
            new SceneAnimationClock(.5f, 0, 0, 2, SceneAnimationCycle.Clamp)));
        var clip = new SceneAnimation("uv clocks", [],
            clock: new SceneAnimationClock(2, 0, 0, 4, SceneAnimationCycle.Clamp), propertyTracks: tracks);
        var document = Document(material, clip);
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var primitive = document.Meshes[0].Primitives[0];
        var original = binding.Transform!.Value;

        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var rest = new SceneTextureCoordinateSelection(primitive, material, pose, 0).Read(0,
            primitive.Vertices[0].TexCoord);
        foreach (var role in roles)
        {
            Assert.Equal(new Vector2(5, -5), Coordinate(rest, role));
        }

        evaluator.EvaluateClip(pose, 0, 2, TestContext.Current.CancellationToken);
        var selection = new SceneTextureCoordinateSelection(primitive, material, pose, 0);
        var sampled = selection.Read(0, primitive.Vertices[0].TexCoord);
        for (var index = 0; index < roles.Length; index++)
        {
            Assert.Equal(index, SceneAnimatedMaterialSource.ResolveLayer(material, binding, roles[index]));
            Assert.Equal(new Vector2(1 - index, -5), Coordinate(sampled, roles[index]));
            Assert.Equal(1, pose.GetTextureLayerTransform(0, index).TextureCoordinateOverride);
            Assert.Equal(original, material.Layers[index].Binding.Transform);
        }

        Assert.Equal(new Vector2(.25f, .75f), primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(2, 3), primitive.AdditionalTextureCoordinates[0].Values[0]);

        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(rest,
            new SceneTextureCoordinateSelection(primitive, material, pose, 0).Read(0, primitive.Vertices[0].TexCoord));
        Assert.Equal(sampled, selection.Read(0, primitive.Vertices[0].TexCoord));
    }

    /// <summary>Scale, rotation and V offset use posed coefficients after selecting the unchanged authored override.</summary>
    /// <param name="role">The independently animated map whose source coordinate override must survive sampling.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor)]
    [InlineData(SceneTextureLayerRole.Transmission)]
    public void PosedScaleRotationAndOffsetKeepTheOriginalCoordinateDomain(SceneTextureLayerRole role)
    {
        var material = Material([Layer(role, Binding())], transmissionFactor: .5f);
        var clip = new SceneAnimation("uv transform", [], propertyTracks:
        [
            Held(ScenePropertyKind.LayerScaleU, -1), Held(ScenePropertyKind.LayerScaleV, 2),
            Held(ScenePropertyKind.LayerRotation, MathF.PI / 2), Held(ScenePropertyKind.LayerOffsetV, -3)
        ]);
        var document = Document(material, clip);
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        var primitive = document.Meshes[0].Primitives[0];
        var actual = Coordinate(new SceneTextureCoordinateSelection(primitive, material, pose, 0).Read(0, Vector2.Zero),
            role);
        Assert.InRange(Vector2.Distance(new Vector2(-5, -5), actual), 0, 0.000001f);
        Assert.Equal(1, pose.GetTextureLayerTransform(0, 0).TextureCoordinateOverride);
        Assert.Equal(Binding(), material.Layers[0].Binding);
    }

    /// <summary>Duplicate roles cannot alias their equal binding into a single animated native map.</summary>
    /// <param name="role">The duplicate role, independent of image and sampler equality.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor)]
    [InlineData(SceneTextureLayerRole.Transmission)]
    public void DuplicateRolesRefuseEvenWhenBindingsAreEqual(SceneTextureLayerRole role)
    {
        var binding = Binding();
        var layer = Layer(role, binding);
        var material = Material([layer, layer]);
        Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.ResolveLayer(material, binding, role));
        Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.Validate(material, 4));
        Assert.Equal(binding, material.Layers[0].Binding);
        Assert.Equal(binding, material.Layers[1].Binding);
    }

    /// <summary>A unique role still requires the exact rest binding; absent roles are not inferred from image equality.</summary>
    [Fact]
    public void DifferentBindingsAndAbsentRolesCannotReuseAnOccurrence()
    {
        var binding = Binding();
        var material = Material([Layer(SceneTextureLayerRole.BaseColor, binding)]);
        Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.ResolveLayer(material,
            binding with { Transform = SceneTextureTransform.Identity }, SceneTextureLayerRole.BaseColor));
        Assert.Throws<NotSupportedException>(() =>
            SceneAnimatedMaterialSource.ResolveLayer(material, binding, SceneTextureLayerRole.Glow));
        Assert.Equal(-1, SceneAnimatedMaterialSource.ResolveLayer(material, null, SceneTextureLayerRole.Glow));
        Assert.Equal(-1, SceneAnimatedMaterialSource.ResolveLayer(new SceneMaterial("portable", Vector4.One, binding),
            binding, SceneTextureLayerRole.BaseColor));
    }

    /// <summary>Commuted modulation and alpha selectors are admitted only over each native role's consumed channels.</summary>
    /// <param name="role">The exact native map purpose.</param>
    /// <param name="mask">The native shader's independently specified RGBA consumption mask.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor, 15)]
    [InlineData(SceneTextureLayerRole.Normal, 7)]
    [InlineData(SceneTextureLayerRole.Occlusion, 1)]
    [InlineData(SceneTextureLayerRole.MetallicRoughness, 6)]
    [InlineData(SceneTextureLayerRole.Specular, 8)]
    [InlineData(SceneTextureLayerRole.Glow, 7)]
    [InlineData(SceneTextureLayerRole.SpecularColor, 7)]
    [InlineData(SceneTextureLayerRole.Transmission, 1)]
    public void NativeRolesKeepConsumedChannelMasks(SceneTextureLayerRole role, int mask)
    {
        var zero = new SceneBlendTerm(Vector4.Zero, Vector4.Zero, SceneBlendInput.DestinationAlpha);
        var unconsumed = new Vector4((mask & 1) == 0 ? 1 : 0, (mask & 2) == 0 ? 1 : 0,
            (mask & 4) == 0 ? 1 : 0, (mask & 8) == 0 ? 1 : 0);
        var color = new SceneBlendEquation(zero,
            new SceneBlendTerm(unconsumed, Vector4.One, SceneBlendInput.SourceColor), clamp: false);
        var alpha = new SceneBlendEquation(zero,
            new SceneBlendTerm(unconsumed, Vector4.One, SceneBlendInput.SourceAlpha),
            clamp: (mask & 8) == 0);
        var layer = new SceneTextureLayer(role, Binding(), SceneTextureSwizzle.Identity, color, alpha, Vector4.One,
            Vector4.One);
        var material = Material([layer]);
        Assert.Empty(SceneMaterialSummary
            .Derive(material.Name, material.Source!, material.RenderState, material.ExtrasJson).Issues);

        SceneAnimatedMaterialSource.Validate(material, 0);

        Assert.Equal(0, SceneAnimatedMaterialSource.ResolveLayer(material, layer.Binding, role));
    }

    /// <summary>Equivalent mathematical zero factors outside the summary grammar cannot bypass source admission.</summary>
    [Fact]
    public void NoncanonicalZeroFactorsStillRequireSourceLowering()
    {
        var equation = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            new SceneBlendTerm(Vector4.Zero, Vector4.One), clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, Binding(), SceneTextureSwizzle.Identity,
            equation, equation, Vector4.One, Vector4.One);
        var material = Material([layer]);
        Assert.NotEmpty(SceneMaterialSummary
            .Derive(material.Name, material.Source!, material.RenderState, material.ExtrasJson).Issues);

        Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.Validate(material, 0));
    }

    /// <summary>Property-enabled numeric sampling never establishes support for undeclared or projected source appearance.</summary>
    /// <param name="failure">A concrete source interpretation that requires additional native lowering.</param>
    [Theory]
    [InlineData("undeclared alpha")]
    [InlineData("portable raster")]
    [InlineData("source cull")]
    [InlineData("tinted layer")]
    [InlineData("compensated layer")]
    [InlineData("unconsumed tint")]
    [InlineData("replacement layer")]
    [InlineData("clamped layer")]
    [InlineData("unsupported role")]
    [InlineData("folded emission")]
    public void UnsupportedSourceInterpretationIsExplicitlyRefused(string failure)
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, Binding());
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var state = AlphaState();
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, [layer]);
        var material = failure switch
        {
            "undeclared alpha" => SceneMaterial.FromSource("source", source),
            "portable raster" => new SceneMaterial("portable", Vector4.One) { RenderState = state },
            "source cull" => SceneMaterial.FromSource("source", source,
                new SceneRenderState(state.Blend, state.AlphaTest, cull: SceneCullMode.Front,
                    frontFace: SceneFaceWinding.CounterClockwise)),
            "tinted layer" => Material([
                new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle,
                    layer.ColorOp, layer.AlphaOp, Vector4.One, new Vector4(.5f))
            ]),
            "compensated layer" => Material([
                new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle,
                    layer.ColorOp, layer.AlphaOp, new Vector4(.5f), new Vector4(2))
            ]),
            "unconsumed tint" => Material([
                new SceneTextureLayer(SceneTextureLayerRole.Occlusion, layer.Binding, layer.Swizzle,
                    layer.ColorOp, layer.AlphaOp, new Vector4(1, 2, 1, 1), Vector4.One)
            ]),
            "replacement layer" => Material([
                new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle,
                    replace, replace, Vector4.One, Vector4.One)
            ], Vector4.One),
            "clamped layer" => Material([
                new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle,
                    new SceneBlendEquation(layer.ColorOp.SourceFactor, layer.ColorOp.DestinationFactor), layer.AlphaOp,
                    Vector4.One, Vector4.One)
            ]),
            "unsupported role" => Material([Layer(SceneTextureLayerRole.Detail, Binding())]),
            _ => SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness, emissiveColor: new Vector3(2)), state)
        };
        var error = Assert.Throws<NotSupportedException>(() => SceneAnimatedMaterialSource.Validate(material, 7));
        Assert.Contains("material 7", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A direct caller cannot inject a sampled coordinate override into an unrelated native binding.</summary>
    [Fact]
    public void SampledTransformCannotChangeSourceOverride()
    {
        var material = Material([Layer(SceneTextureLayerRole.BaseColor, Binding())]);
        var primitive = Document(material, new SceneAnimation("held", [], propertyTracks:
            [Held(ScenePropertyKind.LayerOffsetU, 0)])).Meshes[0].Primitives[0];
        Assert.Throws<InvalidDataException>(() =>
            new SceneTextureCoordinateChannel(primitive, Binding(), SceneTextureTransform.Identity));
    }

    /// <summary>Builds a held scalar driver for original material zero and source layer zero.</summary>
    /// <param name="kind">The exact layer property being driven.</param>
    /// <param name="value">The held source coefficient.</param>
    /// <returns>One immutable property track.</returns>
    private static ScenePropertyTrack Held(ScenePropertyKind kind, float value)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(kind, 0, 0), new SceneCurve(1, [0], [value]));
    }

    /// <summary>Uses an authored override distinct from UV0 with signed scale and offset.</summary>
    /// <returns>The common image binding, intentionally reused by independent source roles.</returns>
    private static SceneTextureBinding Binding()
    {
        return new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(1, -2), new Vector2(2, -1))
                { TextureCoordinateOverride = 1 }
        };
    }

    /// <summary>Supplies exact sample-times-prior modulation without hidden tint, selection or clamping.</summary>
    /// <param name="role">The source purpose establishing native map identity.</param>
    /// <param name="binding">The unchanged map occurrence.</param>
    /// <returns>One independently retained source layer.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding)
    {
        var equation = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation, Vector4.One,
            Vector4.One);
    }

    /// <summary>Declares disabled blending and alpha testing rather than inferring their absence.</summary>
    /// <returns>Only the typed alpha state admitted by the limited native source profile.</returns>
    private static SceneRenderState AlphaState()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneRenderState(new SceneBlendState(equation, equation, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
    }

    /// <summary>Creates source defaults identical to native factors under the admitted independent map profile.</summary>
    /// <param name="layers">The original ordered texture occurrences.</param>
    /// <param name="baseColor">An optional exact source RGBA factor.</param>
    /// <param name="transmissionFactor">Optional static transmission retained independently of sampled texture coordinates.</param>
    /// <returns>The shared source-retaining material summary.</returns>
    private static SceneMaterial Material(IEnumerable<SceneTextureLayer> layers, Vector4? baseColor = null,
        float? transmissionFactor = null)
    {
        return SceneMaterial.FromSource("source", new SceneMaterialSource(baseColor ?? new Vector4(.5f), false,
                SceneLightingModel.MetallicRoughness, layers, specularColor: new Vector3(.5f),
                emissiveColor: new Vector3(.5f), emissiveMultiplier: 2, transmissionFactor: transmissionFactor),
            AlphaState());
    }

    /// <summary>Retains original material, primitive and source-layer indices through real Core pose sampling.</summary>
    /// <param name="material">The exact source-retaining surface.</param>
    /// <param name="clip">The property clip enabling typed source-pose output.</param>
    /// <returns>A complete numeric scene whose image signature is sufficient for structural validation.</returns>
    private static ModelDocument Document(SceneMaterial material, SceneAnimation clip)
    {
        var primitive = new ScenePrimitive("triangle",
            Enumerable.Repeat(new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(.25f, .75f)), 3),
            [0, 1, 2], 0,
            additionalTextureCoordinates: [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(2, 3), 3))]);
        return new ModelDocument("fixture", "animated maps", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], [new SceneImage("image", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], [clip]);
    }

    /// <summary>Reads the documented native shader slot independently of source occurrence order.</summary>
    /// <param name="value">The eight values prepared for the shader.</param>
    /// <param name="role">The independently declared source purpose.</param>
    /// <returns>The corresponding native UV input.</returns>
    private static Vector2 Coordinate(SceneGpuTextureCoordinates value, SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => value.BaseColor,
            SceneTextureLayerRole.Normal => value.Normal,
            SceneTextureLayerRole.Occlusion => value.Occlusion,
            SceneTextureLayerRole.MetallicRoughness => value.MetallicRoughness,
            SceneTextureLayerRole.Specular => value.Specular,
            SceneTextureLayerRole.Glow => value.Emissive,
            SceneTextureLayerRole.SpecularColor => value.SpecularColor,
            SceneTextureLayerRole.Transmission => value.Transmission,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }
}
