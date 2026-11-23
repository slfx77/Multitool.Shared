// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks linear-slot components: the exact element rule, refusals, node retention and the component base.</summary>
/// <remarks>
///     Every expected matrix is a hand product of exactly representable values, compared as raw bits so that a
///     negative zero cannot pass as a positive one (record and Matrix4x4 equality treat the two as equal).
/// </remarks>
public sealed class SceneLinearTrsTests
{
    private const string Refusal = "Linear-slot components require a finite translation and scale and a finite " +
                                   "rotation slot whose translation row is zero and whose fourth column is (0, 0, 0, 1).";

    /// <summary>A negative zero, built from its bits so that no constant folding can change its sign.</summary>
    private static readonly float MinusZero = BitConverter.Int32BitsToSingle(int.MinValue);

    /// <summary>Each upper element is one product of its row scale and slot element, and the translation row is copied.</summary>
    /// <remarks>
    ///     Control: the value-equal product CreateScale * slot * CreateTranslation adds positive-zero terms, so it
    ///     rewrites all four negative zeros as positive zeros and fails the bit assertion (rejects "compose with Matrix4x4
    ///     products").
    /// </remarks>
    [Fact]
    public void ToMatrixAppliesTheElementRuleAndKeepsEverySignedZero()
    {
        var translation = new Vector3(MinusZero, 7, -1.5f);
        var slot = Slot([1.5f, MinusZero, .25f, 0, .75f, -2, MinusZero, 6, 1]);
        var scale = new Vector3(2, -4, .5f);
        var value = new SceneLinearTrs(translation, slot, scale);

        // Hand products: 2 * (1.5, -0, .25); -4 * (0, .75, -2); .5 * (-0, 6, 1); then the copied translation row.
        var expected = Bits([3, MinusZero, .5f, 0, MinusZero, -3, 8, 0, MinusZero, 3, .5f, 0, MinusZero, 7, -1.5f, 1]);
        Assert.Equal(expected, MatrixBits(value.ToMatrix()));

        var product = MatrixBits(Matrix4x4.CreateScale(scale) * slot * Matrix4x4.CreateTranslation(translation));
        int[] negativeZeros = [1, 4, 8, 12];
        Assert.Equal(negativeZeros, Enumerable.Range(0, 16).Where(index => product[index] != expected[index]));
        Assert.All(negativeZeros, index => Assert.Equal(0, product[index]));
    }

    /// <summary>Sampled translation and scale compose with the unchanged stored slot, including its negative zeros.</summary>
    /// <remarks>
    ///     Control: the scale sign reaches each slot element, so -1 * -0 is +0 while 4 * -0 stays -0; a composition
    ///     that dropped or re-derived the slot would lose one of the two.
    /// </remarks>
    [Fact]
    public void ComposeWithKeepsTheStoredSlotAndAppliesSampledComponents()
    {
        var slot = Slot([1.5f, MinusZero, .25f, 0, .75f, -2, MinusZero, 6, 1]);
        var value = new SceneLinearTrs(new Vector3(MinusZero, 7, -1.5f), slot, new Vector3(2, -4, .5f));

        // Hand products: -1 * (1.5, -0, .25); 2 * (0, .75, -2); 4 * (-0, 6, 1); then the sampled translation (1, 2, 3).
        Assert.Equal(Bits([-1.5f, 0, -.25f, 0, 0, 1.5f, -4, 0, MinusZero, 24, 4, 0, 1, 2, 3, 1]),
            MatrixBits(value.ComposeWith(new Vector3(1, 2, 3), new Vector3(-1, 2, 4))));
        Assert.Equal(MatrixBits(value.ToMatrix()), MatrixBits(value.ComposeWith(value.Translation, value.Scale)));
        Assert.Equal(MatrixBits(slot), MatrixBits(value.RotationSlot));
    }

    /// <summary>The internal rule reads only the upper slot, rounds each product once and lets an overflow become infinite.</summary>
    /// <remarks>
    ///     Expected values: the exact double product of two Float32 values rounded once to Float32; 2 * MaxValue is
    ///     +Infinity; 2^-100 * 2^-40 is the subnormal 2^9 * 2^-149. The slot border carries values no composite may contain,
    ///     so reading it would change the fourth column or the translation row.
    /// </remarks>
    [Fact]
    public void ComposeReadsOnlyTheUpperSlotAndRoundsEachProductOnce()
    {
        var twoToMinus100 = BitConverter.Int32BitsToSingle(27 << 23);
        var twoToMinus40 = BitConverter.Int32BitsToSingle(87 << 23);
        var slot = new Matrix4x4(.3f, 1, 1, 5, 1, float.MaxValue, 1, -6, 1, 1, twoToMinus40, 7, 8, 9, 10, 3);

        var composite = SceneLinearTrs.Compose(new Vector3(-2, -3, -4), slot, new Vector3(1.1f, 2, twoToMinus100));

        Assert.Equal(BitConverter.SingleToInt32Bits((float)((double)1.1f * .3f)),
            BitConverter.SingleToInt32Bits(composite.M11));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(composite.M22));
        Assert.Equal(1 << 9, BitConverter.SingleToInt32Bits(composite.M33));
        Assert.Equal(Bits([0, 0, 0, 1]), Bits([composite.M14, composite.M24, composite.M34, composite.M44]));
        Assert.Equal(Bits([-2, -3, -4]), Bits([composite.M41, composite.M42, composite.M43]));
    }

    /// <summary>Nonfinite components and an impure slot border are refused, naming the first failing parameter in order.</summary>
    /// <param name="fault">The malformed component, or a pair that pins the translation, slot, scale check order.</param>
    /// <param name="parameter">The parameter the refusal must name.</param>
    /// <remarks>Each of the seven border elements has its own row, so dropping any one comparison fails a row.</remarks>
    [Theory]
    [InlineData("translation-nan", "translation")]
    [InlineData("slot-infinite", "rotationSlot")]
    [InlineData("slot-m14", "rotationSlot")]
    [InlineData("slot-m24", "rotationSlot")]
    [InlineData("slot-m34", "rotationSlot")]
    [InlineData("slot-m41", "rotationSlot")]
    [InlineData("slot-m42", "rotationSlot")]
    [InlineData("slot-m43", "rotationSlot")]
    [InlineData("slot-m44", "rotationSlot")]
    [InlineData("scale-nan", "scale")]
    [InlineData("translation-before-slot", "translation")]
    [InlineData("slot-before-scale", "rotationSlot")]
    public void InvalidComponentsAreRefusedInParameterOrder(string fault, string parameter)
    {
        var translation = fault is "translation-nan" or "translation-before-slot"
            ? new Vector3(float.NaN, 0, 0)
            : Vector3.One;
        var slot = Matrix4x4.Identity;
        switch (fault)
        {
            case "slot-infinite": slot.M22 = float.PositiveInfinity; break;
            case "slot-m14": slot.M14 = 1; break;
            case "slot-m24": slot.M24 = -2; break;
            case "slot-m34": slot.M34 = .25f; break;
            case "slot-m41": slot.M41 = 1; break;
            case "slot-m42": slot.M42 = 3; break;
            case "slot-m43": slot.M43 = -.5f; break;
            case "slot-m44" or "translation-before-slot" or "slot-before-scale": slot.M44 = 0; break;
        }

        var scale = fault is "scale-nan" or "slot-before-scale" ? new Vector3(1, float.NaN, 1) : Vector3.One;
        var error = Assert.Throws<ArgumentException>(parameter, () => new SceneLinearTrs(translation, slot, scale));
        Assert.StartsWith(Refusal, error.Message, StringComparison.Ordinal);
    }

    /// <summary>A default value is refused by its consuming node before the label check, and never by composition.</summary>
    /// <remarks>
    ///     Control: an exact ArgumentException (not ArgumentNullException) for a null label with default components
    ///     rejects a constructor that checks the label first; the default composite is a finite affine matrix, so only the
    ///     component check can refuse it.
    /// </remarks>
    [Fact]
    public void DefaultComponentsAreRefusedByTheNodeBeforeTheLabel()
    {
        var unlabeled = Assert.Throws<ArgumentException>("transform",
            () => new SceneNode(null!, default(SceneLinearTrs)));
        Assert.StartsWith(Refusal, unlabeled.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>("transform", () => new SceneNode("node", default(SceneLinearTrs)));
        Assert.Throws<ArgumentNullException>("name", () => new SceneNode(null!, Sheared()));
        var direct = Assert.Throws<ArgumentException>("value", () => SceneLinearTrs.Validate(default, "value"));
        Assert.StartsWith(Refusal, direct.Message, StringComparison.Ordinal);
        Assert.Equal(Bits([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]),
            MatrixBits(default(SceneLinearTrs).ToMatrix()));
    }

    /// <summary>Singular, reflected, sheared and zero or negative scaled slots are retained with their exact composite.</summary>
    /// <param name="kind">The general linear slot under test.</param>
    /// <remarks>
    ///     Control: the rank-one singular slot (det 0) rejects "the slot must be a rotation"; it is accepted by the
    ///     components, the node and both structural and legacy scene validation.
    /// </remarks>
    [Theory]
    [InlineData("singular")]
    [InlineData("reflected")]
    [InlineData("sheared")]
    [InlineData("zero-and-negative-scale")]
    public void GeneralLinearSlotsAreRetainedWithTheirExactComposite(string kind)
    {
        var (slot, scale, expected) = kind switch
        {
            "singular" => (Slot([1, 2, 3, 2, 4, 6, 0, 0, 0]), Vector3.One,
                new float[] { 1, 2, 3, 0, 2, 4, 6, 0, 0, 0, 0, 0, 0, 0, 0, 1 }),
            "reflected" => (Slot([-1, 0, 0, 0, 1, 0, 0, 0, 1]), Vector3.One,
                new float[] { -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }),
            "sheared" => (Slot([1, .5f, 0, 0, 1, 0, 0, 0, 1]), Vector3.One,
                new[] { 1, .5f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }),
            // A quarter turn about Z with scale (0, -2, 3): 0 * (0, 1, 0), -2 * (-1, 0, 0) and 3 * (0, 0, 1).
            _ => (Slot([0, 1, 0, -1, 0, 0, 0, 0, 1]), new Vector3(0, -2, 3),
                new[] { 0, 0, 0, 0, 2, MinusZero, MinusZero, 0, 0, 0, 3, 0, 0, 0, 0, 1 })
        };
        var node = new SceneNode("general", new SceneLinearTrs(Vector3.Zero, slot, scale), meshIndex: 0);
        Assert.Equal(Bits(expected), MatrixBits(node.LocalTransform));
        Assert.True(node.LocalLinearTrs.HasValue);
        Assert.Equal(MatrixBits(slot), MatrixBits(node.LocalLinearTrs.GetValueOrDefault().RotationSlot));
        var document = new ModelDocument("fixture", "general", [new SceneDefinition("scene", [0])], [node],
            [ScenePoseTestScenes.Triangle()]);
        Assert.Null(Record.Exception(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken)));
        Assert.Null(Record.Exception(() => SceneValidation.Validate(document, TestContext.Current.CancellationToken)));
    }

    /// <summary>The components do not check their composite; the existing node-transform check rejects an overflow.</summary>
    /// <remarks>
    ///     Control: the stored slot element stays MaxValue while the composite element is +Infinity, so the refusal
    ///     comes from the composite, with the existing message.
    /// </remarks>
    [Fact]
    public void OverflowingCompositeIsRejectedByTheExistingNodeTransformCheck()
    {
        var node = new SceneNode("overflow",
            new SceneLinearTrs(Vector3.Zero, Slot([float.MaxValue, 0, 0, 0, 1, 0, 0, 0, 1]), new Vector3(2, 1, 1)),
            meshIndex: 0);
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(node.LocalTransform.M11));
        Assert.Equal(BitConverter.SingleToInt32Bits(float.MaxValue),
            BitConverter.SingleToInt32Bits(node.LocalLinearTrs.GetValueOrDefault().RotationSlot.M11));
        var document = new ModelDocument("fixture", "overflow", [new SceneDefinition("scene", [0])], [node],
            [ScenePoseTestScenes.Triangle()]);
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        Assert.Equal("Node transforms must be finite affine matrices.", error.Message);
    }

    /// <summary>The node keeps the exact components beside their composite, and every other node form keeps them null.</summary>
    /// <remarks>
    ///     Control: the matrix node built from the same composite has no components, so retention follows the
    ///     declaration, not the matrix value.
    /// </remarks>
    [Fact]
    public void NodeRetainsTheComponentsBesideTheirExactComposite()
    {
        var value = new SceneLinearTrs(new Vector3(MinusZero, 7, -1.5f),
            Slot([1.5f, MinusZero, .25f, 0, .75f, -2, MinusZero, 6, 1]), new Vector3(2, -4, .5f));
        var node = new SceneNode("linear", value, [1], 0, "{\"source\":1}", cameraIndex: 0)
        {
            Visible = false,
            Role = SceneNodeRole.Transform
        };

        Assert.Null(node.LocalTrs);
        Assert.Null(node.Granny2Transform);
        Assert.True(node.LocalLinearTrs.HasValue);
        var retained = node.LocalLinearTrs.GetValueOrDefault();
        Assert.Equal(VectorBits(value.Translation), VectorBits(retained.Translation));
        Assert.Equal(MatrixBits(value.RotationSlot), MatrixBits(retained.RotationSlot));
        Assert.Equal(VectorBits(value.Scale), VectorBits(retained.Scale));
        Assert.Equal(Bits([3, MinusZero, .5f, 0, MinusZero, -3, 8, 0, MinusZero, 3, .5f, 0, MinusZero, 7, -1.5f, 1]),
            MatrixBits(node.LocalTransform));
        Assert.False(node.Visible);
        Assert.Equal(SceneNodeRole.Transform, node.Role);
        Assert.Equal(SceneWorldComposition.Standard, node.WorldComposition);
        int[] expectedChildren = [1];
        Assert.Equal(expectedChildren, node.Children);
        Assert.Equal(0, node.MeshIndex);
        Assert.Equal(0, node.CameraIndex);
        Assert.Equal("{\"source\":1}", node.ExtrasJson);
        Assert.Null(new SceneNode("matrix", value.ToMatrix()).LocalLinearTrs);
        Assert.Null(new SceneNode("trs", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)).LocalLinearTrs);
        Assert.Null(new SceneNode("granny", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)).LocalLinearTrs);
    }

    /// <summary>Only explicit component forms have a base, and a linear-slot seed keeps the stored translation and scale bits.</summary>
    /// <remarks>
    ///     Control: matrix-only and Granny 2 nodes keep today's default seed, zero scale and a zero quaternion, so a
    ///     linear-slot node seeded that way would collapse; its seed instead carries the stored negative zeros.
    /// </remarks>
    [Fact]
    public void ComponentBaseSeedsLinearSlotNodesFromTheirStoredComponents()
    {
        var linear = new SceneLinearTrs(new Vector3(MinusZero, 7, -1.5f),
            Slot([1.5f, MinusZero, .25f, 0, .75f, -2, MinusZero, 6, 1]), new Vector3(2, -4, MinusZero));
        var trs = new SceneTrs(new Vector3(1, 2, 3), new Quaternion(0, .6f, 0, .8f), new Vector3(MinusZero, 2, 3));
        var linearNode = new SceneNode("linear", linear);
        var trsNode = new SceneNode("trs", trs);
        var matrixNode = new SceneNode("matrix", linear.ToMatrix());
        var grannyNode = new SceneNode("granny", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24));

        Assert.True(SceneComponentBase.Has(linearNode));
        Assert.True(SceneComponentBase.Has(trsNode));
        Assert.False(SceneComponentBase.Has(matrixNode));
        Assert.False(SceneComponentBase.Has(grannyNode));
        Assert.Equal(TrsBits(new Vector3(MinusZero, 7, -1.5f), Quaternion.Identity, new Vector3(2, -4, MinusZero)),
            TrsBits(SceneComponentBase.Seed(linearNode)));
        Assert.Equal(TrsBits(new Vector3(1, 2, 3), new Quaternion(0, .6f, 0, .8f), new Vector3(MinusZero, 2, 3)),
            TrsBits(SceneComponentBase.Seed(trsNode)));
        Assert.Equal(new int[10], TrsBits(SceneComponentBase.Seed(matrixNode)));
        Assert.Equal(new int[10], TrsBits(SceneComponentBase.Seed(grannyNode)));
    }

    /// <summary>A retained slot composes with the element rule; a replaced slot and every TRS node use SceneTrs.ToMatrix.</summary>
    /// <remarks>
    ///     Expected values are hand products: the retained slot as in the ComposeWith case, and for an identity
    ///     sample the scale diagonal, positive zeros and the copied translation row. Control: the two expected matrices
    ///     differ, so a composition that ignored the replacement flag, or applied it to a TRS node, fails an assertion; the
    ///     quarter turn then checks agreement with the TRS-node arithmetic for an inexact rotation.
    /// </remarks>
    [Fact]
    public void ComponentBaseComposesTheStoredSlotUntilARotationReplacesIt()
    {
        var linearNode = new SceneNode("linear", new SceneLinearTrs(new Vector3(MinusZero, 7, -1.5f),
            Slot([1.5f, MinusZero, .25f, 0, .75f, -2, MinusZero, 6, 1]), new Vector3(2, -4, .5f)));
        var trsNode = new SceneNode("trs", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var sampled = new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(-1, 2, 4));
        var retained = Bits([-1.5f, 0, -.25f, 0, 0, 1.5f, -4, 0, MinusZero, 24, 4, 0, 1, 2, 3, 1]);
        var replaced = Bits([-1, 0, 0, 0, 0, 2, 0, 0, 0, 0, 4, 0, 1, 2, 3, 1]);

        Assert.NotEqual(retained, replaced);
        Assert.Equal(retained, MatrixBits(SceneComponentBase.Compose(linearNode, sampled, false)));
        Assert.Equal(replaced, MatrixBits(SceneComponentBase.Compose(linearNode, sampled, true)));
        Assert.Equal(replaced, MatrixBits(SceneComponentBase.Compose(trsNode, sampled, false)));
        Assert.Equal(replaced, MatrixBits(SceneComponentBase.Compose(trsNode, sampled, true)));

        var half = MathF.Sqrt(.5f);
        var turned = sampled with { Rotation = new Quaternion(0, 0, half, half) };
        Assert.Equal(retained, MatrixBits(SceneComponentBase.Compose(linearNode, turned, false)));
        Assert.Equal(MatrixBits(turned.ToMatrix()), MatrixBits(SceneComponentBase.Compose(linearNode, turned, true)));
    }

    /// <summary>Builds valid sheared components for checks that need any valid value.</summary>
    /// <returns>Finite components whose slot is not a rotation.</returns>
    private static SceneLinearTrs Sheared()
    {
        return new SceneLinearTrs(new Vector3(1, 2, 3), Slot([1, .25f, 0, 0, 1, 0, 0, 0, 1]), Vector3.One);
    }

    /// <summary>Builds a pure linear slot from its nine row-major upper elements.</summary>
    /// <param name="upper">Rows one to three of the upper 3x3, in row-major order.</param>
    /// <returns>The slot with a zero translation row and the fourth column (0, 0, 0, 1).</returns>
    private static Matrix4x4 Slot(float[] upper)
    {
        Assert.Equal(9, upper.Length);
        return new Matrix4x4(upper[0], upper[1], upper[2], 0, upper[3], upper[4], upper[5], 0,
            upper[6], upper[7], upper[8], 0, 0, 0, 0, 1);
    }

    /// <summary>Reads Float32 values as raw bit patterns, so a negative zero differs from a positive zero.</summary>
    /// <param name="values">The values in their asserted order.</param>
    /// <returns>One bit pattern per value.</returns>
    private static int[] Bits(float[] values)
    {
        return Array.ConvertAll(values, BitConverter.SingleToInt32Bits);
    }

    /// <summary>Reads all sixteen row-major matrix lanes as raw bit patterns.</summary>
    /// <param name="matrix">The matrix under test.</param>
    /// <returns>The sixteen bit patterns in row-major order.</returns>
    private static int[] MatrixBits(Matrix4x4 matrix)
    {
        return Bits([
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ]);
    }

    /// <summary>Reads the three vector lanes as raw bit patterns.</summary>
    /// <param name="value">The vector under test.</param>
    /// <returns>The X, Y and Z bit patterns.</returns>
    private static int[] VectorBits(Vector3 value)
    {
        return Bits([value.X, value.Y, value.Z]);
    }

    /// <summary>Reads translation, rotation and scale lanes as raw bit patterns.</summary>
    /// <param name="components">The components under test.</param>
    /// <returns>Ten bit patterns: translation XYZ, rotation XYZW, then scale XYZ.</returns>
    private static int[] TrsBits(SceneTrs components)
    {
        return TrsBits(components.Translation, components.Rotation, components.Scale);
    }

    /// <summary>Reads explicit translation, rotation and scale lanes as raw bit patterns.</summary>
    /// <param name="translation">The translation lanes.</param>
    /// <param name="rotation">The quaternion lanes.</param>
    /// <param name="scale">The scale lanes.</param>
    /// <returns>Ten bit patterns: translation XYZ, rotation XYZW, then scale XYZ.</returns>
    private static int[] TrsBits(Vector3 translation, Quaternion rotation, Vector3 scale)
    {
        return Bits([
            translation.X, translation.Y, translation.Z, rotation.X, rotation.Y, rotation.Z, rotation.W,
            scale.X, scale.Y, scale.Z
        ]);
    }
}
