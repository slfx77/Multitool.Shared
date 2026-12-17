// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks texture layers with generated coordinates, a per-vertex factor or a sample clamp against the Brotherhood
///     of Steel reflection pass of the V-ENV binding brief (BethesdaMultitool TestOutput/bos-venv-verify-20261013).
///     With its sample clamp the reflection layer reproduces the brief's saturated Ce and its add in real arithmetic;
///     it does not reproduce the integer floors or the dithered 5:5:5 intermediate (docs/layered-materials.md).
/// </summary>
public sealed class SceneTextureLayerGeneratorTests
{
    private static readonly Vector3 Eye = new(100, 50, 30);
    private static readonly Vector3 Target = new(120, 80, 25);
    private static readonly Vector3 Position = new(150, 100, 10);
    private static readonly Vector3 Normal = new(90, -60, 70);
    private static readonly SceneVertexAttributeSelection Cf = new(FactorStream, 0, 3, 1f / 128);

    /// <summary>
    ///     A base color layer that projects into the ordinary texture stops projecting once it declares a generator, a
    ///     vertex factor or a sample clamp, and says why, so no consumer samples it through UV0 or drops the factor or
    ///     the clamp. The clamp is refused even here, where a normalized sample times Constant 1 cannot leave [0, 1].
    ///     Control: the eleven-argument constructor without any of the three projects like the plain layer.
    /// </summary>
    [Fact]
    public void SummaryRefusesGeneratedFactoredAndClampedLayers()
    {
        var binding = new SceneTextureBinding(0, 0);
        var plain = BaseLayer(binding);

        // <summary>Derives an opaque material summary from a single supplied texture layer and unit base-color factor.</summary>
        // <param name="layer">The ordinary or generated/factored/clamped layer to compare.</param>
        // <returns>The ordinary material projection and any feature-loss explanation.</returns>
        SceneMaterialSummary Derive(SceneTextureLayer layer)
        {
            return SceneMaterialSummary.Derive("layer",
                new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, [layer]),
                OpaqueState());
        }

        var ordinary = Derive(plain);
        Assert.Equal(binding, ordinary.Material.Texture);
        Assert.Empty(ordinary.Issues);
        var generated = Derive(new SceneTextureLayer(plain.Role, plain.Binding, plain.Swizzle, plain.ColorOp,
            plain.AlphaOp, plain.ResultScale, plain.Constant, plain.ClampResult, BosPs2Generator(), null));
        Assert.Null(generated.Material.Texture);
        var issue = Assert.Single(generated.Issues);
        Assert.Equal("layers/0", issue.Feature);
        Assert.Contains("generated per view", issue.Description, StringComparison.Ordinal);
        var factored = Derive(new SceneTextureLayer(plain.Role, plain.Binding, plain.Swizzle, plain.ColorOp,
            plain.AlphaOp, plain.ResultScale, plain.Constant, plain.ClampResult, null, Cf));
        Assert.Null(factored.Material.Texture);
        Assert.Contains("per-vertex factor", Assert.Single(factored.Issues).Description, StringComparison.Ordinal);
        var clamped = Derive(new SceneTextureLayer(plain.Role, plain.Binding, plain.Swizzle, plain.ColorOp,
            plain.AlphaOp, plain.ResultScale, plain.Constant, plain.ClampResult, null, null, true));
        Assert.Null(clamped.Material.Texture);
        var clamp = Assert.Single(clamped.Issues);
        Assert.Equal("layers/0", clamp.Feature);
        Assert.Contains("clamps its sample", clamp.Description, StringComparison.Ordinal);
        var unclamped = Derive(new SceneTextureLayer(plain.Role, plain.Binding, plain.Swizzle, plain.ColorOp,
            plain.AlphaOp, plain.ResultScale, plain.Constant, plain.ClampResult, null, null, false));
        Assert.Equal(binding, unclamped.Material.Texture);
        Assert.Empty(unclamped.Issues);
    }

    /// <summary>
    ///     The reflection layer saturates its factored sample and adds it weighted by the accumulated alpha
    ///     (At Af/128), keeping that alpha, as the V-ENV binding brief does: Ce = min(255, floor(Te Cf / 128)), then
    ///     C = min(255, Cb + floor(Ce As / 128)). Te 1 and Cf 192 give the game's 0.70 over (0.2, 0.2, 0.2, 0.5) and
    ///     0.5 over (0.25, 0.25, 0.25, 0.25) (in its 8-bit arithmetic 51 + 127 = 178 and 64 + 63 = 127 of 255), where
    ///     the near miss, the same layer without its sample clamp, gives 0.95 and 0.625. The clamp limits the product,
    ///     not its multipliers: Te 0.5 and Cf 192 over (0.25, 0.25, 0.25, 0.25) give 0.4375, the product 0.75 being in
    ///     range (the game, Te 128: 64 + 48 = 112 of 255), where clamping the factor lane, alone or times Constant,
    ///     before the texel multiplies it would give 0.375. Te (0.5, 0.25, 1), Cf (64, 128, 192) and the accumulation
    ///     (0.25, 0.5, 0.75, 0.5) give (0.375, 0.625, 1, 0.5) with and without the clamp, since blue saturates at the
    ///     final clamp (the game 0.75 + 1 x 0.5 = 1.25, the near miss 0.75 + 1.5 x 0.5 = 1.5). Controls: without the
    ///     factor's value the layer refuses, and a layer without a factor refuses one.
    /// </summary>
    [Fact]
    public void ReflectionAddsTheSaturatedSampleWeightedByBaseAlpha()
    {
        var layer = EnvironmentLayer(BosPs2Generator(), Cf);
        var unclamped = new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle, layer.ColorOp, layer.AlphaOp,
            layer.ResultScale, layer.Constant, layer.ClampResult, layer.CoordinateGenerator, layer.VertexFactor);
        var texel = new Vector4(0.5f, 0.25f, 1, 0.3f);
        var accumulated = new Vector4(0.25f, 0.5f, 0.75f, 0.5f);
        var factor = new Vector4(64, 128, 192, 7);
        var saturating = new Vector4(192, 192, 192, 0);
        var dark = new Vector4(0.2f, 0.2f, 0.2f, 0.5f);
        var quarter = new Vector4(0.25f);
        var halfTexel = new Vector4(0.5f, 0.5f, 0.5f, 1);

        Assert.True(layer.ClampSample);
        Assert.False(unclamped.ClampSample);
        Assert.Equal(new Vector4(0.375f, 0.625f, 1, 0.5f), layer.Evaluate(texel, accumulated, factor));
        Assert.Equal(new Vector4(0.375f, 0.625f, 1, 0.5f), unclamped.Evaluate(texel, accumulated, factor));
        Assert.Equal(new Vector4(0.7f, 0.7f, 0.7f, 0.5f), layer.Evaluate(Vector4.One, dark, saturating));
        Assert.Equal(new Vector4(0.95f, 0.95f, 0.95f, 0.5f), unclamped.Evaluate(Vector4.One, dark, saturating));
        Assert.Equal(new Vector4(0.5f, 0.5f, 0.5f, 0.25f), layer.Evaluate(Vector4.One, quarter, saturating));
        Assert.Equal(new Vector4(0.625f, 0.625f, 0.625f, 0.25f), unclamped.Evaluate(Vector4.One, quarter, saturating));
        Assert.Equal(new Vector4(0.4375f, 0.4375f, 0.4375f, 0.25f), layer.Evaluate(halfTexel, quarter, saturating));
        Assert.Throws<InvalidOperationException>(() => layer.Evaluate(texel, accumulated));
        var unfactored = EnvironmentLayer(BosPs2Generator(), null);
        Assert.Throws<InvalidOperationException>(() => unfactored.Evaluate(texel, accumulated, Vector4.One));
        Assert.Equal(new Vector4(0.5f, 0.625f, 1, 0.5f), unfactored.Evaluate(texel, accumulated));
    }

    /// <summary>
    ///     A factor's unselected lanes read one: through the three-lane Cf selection a sampled alpha of one stays one
    ///     whatever the fourth lane holds (7 here), where the raw lane would give 7 and the raw lane times the
    ///     selection's 1/128 would give 0.0546875. The layer declares no sample clamp, which would cap a raw 7 at one.
    /// </summary>
    [Fact]
    public void UnselectedFactorLanesReadOne()
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var reflection = EnvironmentLayer(BosPs2Generator(), Cf);
        var sourceAlpha = new SceneTextureLayer(SceneTextureLayerRole.Environment, new SceneTextureBinding(2, 0),
            reflection.Swizzle, reflection.ColorOp, replace, Vector4.One, Vector4.One, false, null, Cf);

        Assert.Equal(1f, sourceAlpha.Evaluate(new Vector4(0.5f, 0.25f, 1, 0.3f),
            new Vector4(0.25f, 0.5f, 0.75f, 0.5f), new Vector4(64, 128, 192, 7)).W);
    }

    /// <summary>
    ///     A sample clamp limits every component of the sample after Constant, alpha included, to [0, 1] before the
    ///     equations and ResultScale, and needs no factor: Constant (1.5, 1.5, -1, 1.25) over the texel
    ///     (0.5, 1, 1, 1), replaced and doubled, gives (1.5, 2, 0, 2), where the unclamped layer gives
    ///     (1.5, 3, -2, 2.5), a clamp after ResultScale (ClampResult's place) would give (1, 1, 0, 1), and a clamp of
    ///     Constant before the texel multiplies it would give (1, 2, 0, 2): red's product 0.75 is in range though its
    ///     Constant 1.5 is not. The clamp is part of the layer's value: the unclamped declaration differs, an equal
    ///     one is equal and hashes alike, WithBinding keeps it, and the constructors without the parameter declare no
    ///     clamp.
    /// </summary>
    [Fact]
    public void SampleClampLimitsEachComponentBeforeTheEquations()
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var binding = new SceneTextureBinding(0, 0);
        var constant = new Vector4(1.5f, 1.5f, -1, 1.25f);

        // <summary>Builds the captured base-color replacement layer with doubled result scale while varying only sample clamping.</summary>
        // <param name="clampSample">Whether to clamp the sampled value after its constant multiplier.</param>
        // <returns>The layer declaration used for both evaluation and equality checks.</returns>
        SceneTextureLayer Declare(bool clampSample)
        {
            return new SceneTextureLayer(SceneTextureLayerRole.BaseColor, binding, SceneTextureSwizzle.Identity,
                replace, replace, new Vector4(2), constant, false, null, null, clampSample);
        }

        var clamped = Declare(true);
        var unclamped = Declare(false);
        var texel = new Vector4(0.5f, 1, 1, 1);
        Assert.Equal(new Vector4(1.5f, 2, 0, 2), clamped.Evaluate(texel, Vector4.Zero));
        Assert.Equal(new Vector4(1.5f, 3, -2, 2.5f), unclamped.Evaluate(texel, Vector4.Zero));

        Assert.NotEqual(clamped, unclamped);
        Assert.Equal(clamped, Declare(true));
        Assert.Equal(clamped.GetHashCode(), Declare(true).GetHashCode());
        Assert.True(clamped.WithBinding(new SceneTextureBinding(1, 0)).ClampSample);
        Assert.Equal(unclamped, new SceneTextureLayer(SceneTextureLayerRole.BaseColor, binding,
            SceneTextureSwizzle.Identity, replace, replace, new Vector4(2), constant));
        Assert.Equal(unclamped, new SceneTextureLayer(SceneTextureLayerRole.BaseColor, binding,
            SceneTextureSwizzle.Identity, replace, replace, new Vector4(2), constant, false, null, null));
    }

    /// <summary>
    ///     Two generated, factored layers declared independently with equal values are equal and hash alike: their
    ///     rule, generator and selection compare by value, as every other member of a texture layer does. Control: a
    ///     rule that differs only in its provenance or only in its evidence makes the layers differ.
    /// </summary>
    [Fact]
    public void IndependentlyDeclaredGeneratedLayersAreEqual()
    {
        // <summary>Builds the same view-generated environment layer and vertex factor while varying its material-rule provenance and evidence.</summary>
        // <param name="provenance">The rule provenance to retain.</param>
        // <param name="evidence">The rule evidence text to retain.</param>
        // <returns>The independently constructed layer for value-equality comparisons.</returns>
        SceneTextureLayer Declare(SceneValueProvenance provenance, string evidence)
        {
            var generator = new SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind.ViewSphereScreen,
                NormalStream, new Vector2(192, 192), 0.375f, new Vector2(0.07f, 0.07f), new Vector2(1024, 477.8667f),
                new Vector2(128, 128), SceneTextureCoordinateInterpolation.ScreenLinear,
                new SceneMaterialRule("bmt.bos.world.env/ps2", provenance, evidence));
            return EnvironmentLayer(generator, new SceneVertexAttributeSelection(FactorStream, 0, 3, 1f / 128));
        }

        var first = Declare(SceneValueProvenance.ReverseEngineered, "synthetic fixture");
        var second = Declare(SceneValueProvenance.ReverseEngineered, "synthetic fixture");
        Assert.NotSame(first.CoordinateGenerator!.Rule, second.CoordinateGenerator!.Rule);
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, Declare(SceneValueProvenance.Assumed, "synthetic fixture"));
        Assert.NotEqual(first, Declare(SceneValueProvenance.ReverseEngineered, "another fixture"));
    }

    /// <summary>
    ///     A generated layer binds coordinate set 0 without a transform, at construction and through WithBinding; a
    ///     factor-only layer keeps any coordinate set.
    /// </summary>
    [Fact]
    public void GeneratedLayerBindsSetZeroWithoutTransform()
    {
        var generated = EnvironmentLayer(BosPs2Generator(), null);
        Assert.NotNull(generated.CoordinateGenerator);
        Assert.Throws<ArgumentException>(() =>
            EnvironmentLayer(BosPs2Generator(), null, new SceneTextureBinding(2, 0) { TextureCoordinateSet = 1 }));
        Assert.Throws<ArgumentException>(() => EnvironmentLayer(BosPs2Generator(), null,
            new SceneTextureBinding(2, 0) { Transform = SceneTextureTransform.Identity }));
        Assert.Throws<ArgumentException>(() =>
            generated.WithBinding(new SceneTextureBinding(2, 0) { TextureCoordinateSet = 1 }));
        Assert.Equal(1, EnvironmentLayer(null, Cf, new SceneTextureBinding(2, 0) { TextureCoordinateSet = 1 })
            .Binding.TextureCoordinateSet);
    }

    /// <summary>
    ///     Validation requires the generator's three-component vector attribute and the factor's stream on every
    ///     primitive using the material; both present pass, each missing or too narrow fails with its name.
    /// </summary>
    [Fact]
    public void GeneratorAndFactorStreamsMustExist()
    {
        var token = TestContext.Current.CancellationToken;
        var material = Material(new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0)), EnvironmentLayer(BosPs2Generator(), Cf)]));
        SceneValidation.ValidateStructure(Document(material,
            attributes: [FloatStreamOf(NormalStream, 3), FloatStreamOf(FactorStream, 3)]), token);
        const string vector =
            "Primitive 'triangle' lacks attribute 'bos.env.normal' (components 0..2) required by material 0.";
        Assert.Equal(vector, Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(material, attributes: [FloatStreamOf(FactorStream, 3)]), token)).Message);
        Assert.Equal(vector, Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(material, attributes: [FloatStreamOf(NormalStream, 2), FloatStreamOf(FactorStream, 3)]),
            token)).Message);
        Assert.Equal("Primitive 'triangle' lacks attribute 'bos.vertex.cf' (components 0..2) required by material 0.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
                Document(material, attributes: [FloatStreamOf(NormalStream, 3)]), token)).Message);
    }

    /// <summary>
    ///     With the PS2 constants the generator reproduces the brief's U = (192 + 0.375 N.r + 0.07 x 1024 x/z) / 128 and
    ///     V = (192 + 0.375 N.u + 0.07 x 477.8667 y/z) / 128 for a camera built as the game builds it.
    /// </summary>
    [Fact]
    public void BrotherhoodOfSteelFormulaWithItsConstants()
    {
        var (right, down, forward) = GameBasis(Eye, Target);
        var uv = BosPs2Generator().Evaluate(Position, Normal, Eye, right, down, forward);
        var (x, y, z) = View(Position - Eye, right, down, forward);
        Assert.Equal((192 + 0.375 * Dot(Normal, right) + 0.07 * 1024 * x / z) / 128, uv.X, 1e-6);
        Assert.Equal((192 + 0.375 * Dot(Normal, down) + 0.07 * 477.8667 * y / z) / 128, uv.Y, 1e-6);
    }

    /// <summary>
    ///     Moving eye and target together by (40, 0, 0) moves U by 0.07 x 1024 x the change of x/z and V by
    ///     0.07 x 477.8667 x the change of y/z (V-ENV's translation control, here 42 texels in U); a pure normal sphere
    ///     map, with no screen term, does not move.
    /// </summary>
    [Fact]
    public void TranslationMovesOnlyTheScreenTerm()
    {
        var (right, down, forward) = GameBasis(Eye, Target);
        var shift = new Vector3(40, 0, 0);
        var generator = BosPs2Generator();
        var before = generator.Evaluate(Position, Normal, Eye, right, down, forward);
        var after = generator.Evaluate(Position, Normal, Eye + shift, right, down, forward);
        var (x0, y0, z0) = View(Position - Eye, right, down, forward);
        var (x1, y1, z1) = View(Position - Eye - shift, right, down, forward);

        Assert.Equal(0.07 * 1024 * (x1 / z1 - x0 / z0) / 128, after.X - before.X, 1e-5);
        Assert.Equal(0.07 * 477.8667 * (y1 / z1 - y0 / z0) / 128, after.Y - before.Y, 1e-5);
        Assert.True(Math.Abs(after.X - before.X) * 128 > 1.0 / 16);
        var sphere = new SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind.ViewSphereScreen,
            NormalStream, new Vector2(192), 0.375f, Vector2.Zero, new Vector2(1024, 477.8667f), new Vector2(128),
            SceneTextureCoordinateInterpolation.ScreenLinear, Rule());
        Assert.Equal(sphere.Evaluate(Position, Normal, Eye, right, down, forward),
            sphere.Evaluate(Position, Normal, Eye + shift, right, down, forward));
    }

    /// <summary>
    ///     The view-space screen term equals the NDC form only with the game's own frustum (tan half-angles 0.625 and
    ///     0.46875: X = 640 x_ndc, Y = 224 y_ndc); a 16:9, 60-degree viewer's NDC misses by more than 1/16 texel.
    /// </summary>
    [Fact]
    public void NdcSubstituteMissesWhereViewSpaceMatches()
    {
        var (right, down, forward) = GameBasis(Eye, Target);
        var uv = BosPs2Generator().Evaluate(Position, Normal, Eye, right, down, forward);
        var (x, y, z) = View(Position - Eye, right, down, forward);
        var nU = Dot(Normal, right);
        var nV = Dot(Normal, down);

        // <summary>Evaluates the independent scalar screen-coordinate formula using the fixture offsets, normal weight and texture extent.</summary>
        // <param name="normalTerm">The normal projected onto the selected view axis.</param>
        // <param name="scale">The game viewport scale for that axis.</param>
        // <param name="ratio">The view-space position component divided by depth.</param>
        // <param name="tangent">The projection tangent used by the comparison.</param>
        // <returns>The normalized texture coordinate.</returns>
        double Coordinate(double normalTerm, double scale, double ratio, double tangent)
        {
            return (192 + 0.375 * normalTerm + 0.07 * scale * (ratio / tangent)) / 128;
        }

        Assert.Equal(Coordinate(nU, 640, x / z, 0.625), uv.X, 1e-6);
        Assert.Equal(Coordinate(nV, 224, y / z, 0.46875), uv.Y, 1e-6);
        var vertical = Math.Tan(Math.PI / 6);
        Assert.True(Math.Abs(Coordinate(nU, 640, x / z, vertical * 16 / 9) - uv.X) * 128 > 1.0 / 16);
        Assert.True(Math.Abs(Coordinate(nV, 224, y / z, vertical) - uv.Y) * 128 > 1.0 / 16);
    }

    /// <summary>
    ///     The vector attribute is carried as a normal and keeps its stored length, so a uniform scale of 2 leaves it
    ///     as stored, and scaling the whole frame (position and eye) by 2 leaves (U, V) bit for bit, as the game's view
    ///     is unchanged. Control: carrying N as a direction (L N) doubles it, which moves U by 0.375 N.r = 40.56
    ///     texels and V by 0.375 N.u = -26.0 texels.
    /// </summary>
    [Fact]
    public void UniformScaleLeavesTheVectorTermUnchanged()
    {
        var (right, down, forward) = GameBasis(Eye, Target);
        var generator = BosPs2Generator();
        var scale = Matrix4x4.CreateScale(2);
        Assert.Equal(Normal, SceneTextureCoordinateGenerator.TransportVector(Normal, Matrix4x4.Identity));
        var transported = SceneTextureCoordinateGenerator.TransportVector(Normal, scale);
        Assert.Equal(Normal, transported);
        var before = generator.Evaluate(Position, Normal, Eye, right, down, forward);
        Assert.Equal(before, generator.Evaluate(Position * 2, transported, Eye * 2, right, down, forward));

        var direction = generator.Evaluate(Position * 2, Vector3.TransformNormal(Normal, scale), Eye * 2, right,
            down, forward);
        Assert.Equal(0.375 * Dot(Normal, right), (direction.X - before.X) * 128.0, 1e-3);
        Assert.Equal(0.375 * Dot(Normal, down), (direction.Y - before.Y) * 128.0, 1e-3);
    }

    /// <summary>
    ///     For an orthogonal linear part the transport is L N, a reflection included: the axis swap of BoS's mirrored
    ///     axis codes gives (-60, 90, 70), the game's fold (bare cofactors would give the opposite vector,
    ///     (60, -90, -70)), and a rotation with a translation gives the rotated vector. A stretched node carries it as
    ///     a normal: scaling X by 2 turns it toward (45, -60, 70), where a direction would turn toward (180, -60, 70).
    ///     A zero vector and a singular linear part give zero, and a nonfinite linear part is refused.
    /// </summary>
    [Fact]
    public void NodesCarryTheVectorAsANormal()
    {
        var swap = new Matrix4x4(0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        Assert.Equal(new Vector3(-60, 90, 70), SceneTextureCoordinateGenerator.TransportVector(Normal, swap));
        var turn = new Matrix4x4(0, 0, 1, 0, 1, 0, 0, 0, 0, 1, 0, 0, 5, -7, 11, 1);
        Assert.Equal(Vector3.TransformNormal(Normal, turn),
            SceneTextureCoordinateGenerator.TransportVector(Normal, turn));

        var stretched = SceneTextureCoordinateGenerator.TransportVector(Normal, Matrix4x4.CreateScale(2, 1, 1));
        var rescale = Math.Sqrt(16600.0 / 10525);
        Assert.Equal(45 * rescale, stretched.X, 1e-4);
        Assert.Equal(-60 * rescale, stretched.Y, 1e-4);
        Assert.Equal(70 * rescale, stretched.Z, 1e-4);

        Assert.Equal(Vector3.Zero, SceneTextureCoordinateGenerator.TransportVector(Vector3.Zero, turn));
        Assert.Equal(Vector3.Zero,
            SceneTextureCoordinateGenerator.TransportVector(Normal, Matrix4x4.CreateScale(1, 1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneTextureCoordinateGenerator.TransportVector(Normal, Matrix4x4.CreateScale(float.NaN)));
    }

    /// <summary>The reference evaluation needs an orthonormal camera and a vertex outside the camera plane.</summary>
    [Fact]
    public void ReferenceEvaluationChecksItsCamera()
    {
        var generator = BosPs2Generator();
        var (right, down, forward) = GameBasis(Eye, Target);
        Assert.Throws<ArgumentException>(() => generator.Evaluate(Position, Normal, Eye, right * 2, down, forward));
        Assert.Throws<ArgumentException>(() =>
            generator.Evaluate(Position, Normal, Eye, right, Vector3.Normalize(down + forward), forward));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            generator.Evaluate(new Vector3(float.NaN), Normal, Eye, right, down, forward));
        var north = new Vector3(0, 1, 0);
        var downward = new Vector3(0, 0, -1);
        Assert.Throws<InvalidDataException>(() =>
            generator.Evaluate(new Vector3(5, 0, 3), Normal, Vector3.Zero, Vector3.UnitX, downward, north));
        Assert.True(float.IsFinite(
            generator.Evaluate(new Vector3(5, 1, 3), Normal, Vector3.Zero, Vector3.UnitX, downward, north).X));
    }

    /// <summary>A static average sample and its rule are declared together; either alone fails validation.</summary>
    [Fact]
    public void StaticAverageNeedsItsRule()
    {
        var token = TestContext.Current.CancellationToken;

        // <summary>Builds a material with an ordinary base layer and the supplied environment-coordinate generator.</summary>
        // <param name="generator">The generator whose static-average sample and rule pairing will be validated.</param>
        // <returns>The material containing both layers.</returns>
        SceneMaterial With(SceneTextureCoordinateGenerator generator)
        {
            return Material(new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
                [BaseLayer(new SceneTextureBinding(0, 0)), EnvironmentLayer(generator, null)]));
        }

        var average = new Vector3(0.2682f, 0.2275f, 0.1929f);
        var rule = Rule("bmt.bos.world.env/ps2-disc-mean");
        var streams = new[] { FloatStreamOf(NormalStream, 3) };
        SceneValidation.ValidateStructure(Document(With(BosPs2Generator() with
        {
            StaticAverageSample = average, StaticAverageRule = rule
        }), attributes: streams), token);
        Assert.Equal("Material 0 layer 1 must declare its static average sample and its rule together.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(With(
                BosPs2Generator() with { StaticAverageSample = average }), attributes: streams), token)).Message);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(With(
            BosPs2Generator() with { StaticAverageRule = rule }), attributes: streams), token));
    }

    /// <summary>
    ///     An animation may drive the texture transform of an ordinary layer but not of a layer whose coordinates are
    ///     generated per view, which has no transform to drive.
    /// </summary>
    [Fact]
    public void TransformAnimationOfAGeneratedLayerIsRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var material = Material(new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0)), EnvironmentLayer(BosPs2Generator(), null)]));

        // <summary>Creates a two-key animation moving the selected layer of material zero by half a unit in U.</summary>
        // <param name="layer">The ordinary or generated layer index to target.</param>
        // <returns>The texture-offset animation used to test generated-coordinate restrictions.</returns>
        SceneAnimation Scroll(int layer)
        {
            return new SceneAnimation("scroll", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, layer),
                    new SceneCurve(1, [0, 1], [0, 0.5f]))
            ]);
        }

        var streams = new[] { FloatStreamOf(NormalStream, 3) };
        SceneValidation.ValidateStructure(Document(material, attributes: streams, animations: [Scroll(0)]), token);
        Assert.Equal(
            "Animation 'scroll' drives the texture transform of material 0 layer 1, whose coordinates are generated per view.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
                Document(material, attributes: streams, animations: [Scroll(1)]), token)).Message);
    }

    /// <summary>The game's camera basis: forward toward the target, right = normalize(down-up cross forward), down.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="target">The target.</param>
    /// <returns>The right, down and forward axes.</returns>
    private static (Vector3 Right, Vector3 Down, Vector3 Forward) GameBasis(Vector3 eye, Vector3 target)
    {
        var forward = Vector3.Normalize(target - eye);
        var right = Vector3.Normalize(Vector3.Cross(new Vector3(0, 0, -1), forward));
        return (right, Vector3.Cross(forward, right), forward);
    }

    /// <summary>View-space coordinates in double precision.</summary>
    /// <param name="offset">P - E.</param>
    /// <param name="right">The right axis.</param>
    /// <param name="down">The down axis.</param>
    /// <param name="forward">The forward axis.</param>
    /// <returns>x, y and z.</returns>
    private static (double X, double Y, double Z) View(Vector3 offset, Vector3 right, Vector3 down, Vector3 forward)
    {
        return (Dot(offset, right), Dot(offset, down), Dot(offset, forward));
    }

    /// <summary>A double-precision dot product.</summary>
    /// <param name="first">The first vector.</param>
    /// <param name="second">The second vector.</param>
    /// <returns>The dot product.</returns>
    private static double Dot(Vector3 first, Vector3 second)
    {
        return (double)first.X * second.X + (double)first.Y * second.Y + (double)first.Z * second.Z;
    }
}
