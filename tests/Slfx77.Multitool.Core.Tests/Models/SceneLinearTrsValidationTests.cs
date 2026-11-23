// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks channel admission on linear-slot components against the same node declared matrix-only.</summary>
/// <remarks>
///     Every admission is paired with the node rebuilt from its bit-identical composite matrix, which must keep the
///     unchanged refusal, so admission follows the declaration rather than the matrix value.
/// </remarks>
public sealed class SceneLinearTrsValidationTests
{
    private const string TransformRefusal =
        "Transform channels require explicit authored base components; matrix decomposition is not implicit.";

    private const string EulerRefusal =
        "Euler channels require explicit authored base components; matrix decomposition is not implicit.";

    private const string BasisRefusal =
        "Transform bases require explicit authored base components; matrix decomposition is not implicit.";

    private const string MatrixComponentConflict =
        "A clip cannot drive both a full matrix and a transform component on one node.";

    /// <summary>Driven channels are admitted on linear-slot components and refused, unchanged, on the equal matrix.</summary>
    /// <param name="channel">The driven channel family.</param>
    /// <param name="refusal">The unchanged message for the same channel on a matrix-only node.</param>
    /// <remarks>
    ///     Control: the matrix-only node has the bit-identical local transform and still receives the original
    ///     message from every validator (rejects "admit any node whose matrix could be decomposed").
    /// </remarks>
    [Theory]
    [InlineData("rotation-keyed", TransformRefusal)]
    [InlineData("rotation-constant", TransformRefusal)]
    [InlineData("translation-keyed", TransformRefusal)]
    [InlineData("scale-keyed", TransformRefusal)]
    [InlineData("euler", EulerRefusal)]
    [InlineData("basis", BasisRefusal)]
    public void ChannelsFollowTheDeclarationRatherThanTheMatrixValue(string channel, string refusal)
    {
        var token = TestContext.Current.CancellationToken;
        var linear = Document(true, [Clip(channel)]);
        var matrixOnly = Document(false, [Clip(channel)]);
        Assert.Equal(MatrixBits(linear.Nodes[0].LocalTransform), MatrixBits(matrixOnly.Nodes[0].LocalTransform));
        Assert.Null(matrixOnly.Nodes[0].LocalLinearTrs);

        foreach (var validate in Validators())
        {
            Assert.Null(Record.Exception(() => validate(linear, token)));
            Assert.Equal(refusal, Assert.Throws<InvalidDataException>(() => validate(matrixOnly, token)).Message);
        }
    }

    /// <summary>An undriven channel needs no component base on either form, so its skip still precedes the base check.</summary>
    /// <remarks>
    ///     Control: the same rotation channel made Constant is refused on the matrix-only form (previous test), so
    ///     only the NotDriven state admits it there.
    /// </remarks>
    [Fact]
    public void NotDrivenChannelsNeedNoComponentBase()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimation("undriven", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
                state: SceneAnimationChannelState.NotDriven)
        ]);

        foreach (var linear in new[] { true, false })
        {
            var document = Document(linear, [clip]);
            foreach (var validate in Validators())
            {
                Assert.Null(Record.Exception(() => validate(document, token)));
            }
        }
    }

    /// <summary>Exclusivity and repeated-driver rules still apply, unchanged, to a node that admits component channels.</summary>
    /// <param name="conflict">The competing driver pair on the linear-slot node.</param>
    /// <param name="message">The unchanged ownership refusal on the linear-slot node.</param>
    /// <param name="matrixOnlyRefusal">The earlier missing-base refusal of the same clip on the matrix-only node.</param>
    /// <remarks>
    ///     Control: the matrix-only node fails earlier with its missing-base message, so the ownership message on
    ///     the linear-slot node shows that the base check passed and the unchanged ownership rule then refused the clip.
    /// </remarks>
    [Theory]
    [InlineData("matrix-and-translation", MatrixComponentConflict, TransformRefusal)]
    [InlineData("matrix-and-euler", MatrixComponentConflict, EulerRefusal)]
    [InlineData("matrix-and-basis", "A clip cannot drive both a full matrix and a transform basis on one node.",
        BasisRefusal)]
    [InlineData("euler-and-rotation",
        "A clip cannot repeat a node's rotation driver, including Euler and quaternion channels.", TransformRefusal)]
    public void ExclusiveDriversAreStillRefusedOnLinearSlotNodes(string conflict, string message,
        string matrixOnlyRefusal)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)],
            SceneMatrixInterpolation.LinearClamped);
        var euler = Clip("euler").EulerRotationTracks[0];
        var clip = conflict switch
        {
            "matrix-and-translation" => new SceneAnimation(conflict, [],
                transformTracks: Clip("translation-keyed").TransformTracks, matrixTracks: [matrix]),
            "matrix-and-euler" => new SceneAnimation(conflict, [], matrixTracks: [matrix],
                eulerRotationTracks: [euler]),
            "matrix-and-basis" => new SceneAnimation(conflict, [], matrixTracks: [matrix],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.Identity)]),
            _ => new SceneAnimation(conflict, [], transformTracks: Clip("rotation-keyed").TransformTracks,
                eulerRotationTracks: [euler])
        };
        var document = Document(true, [clip]);
        var matrixOnly = Document(false, [clip]);

        foreach (var validate in Validators())
        {
            Assert.Equal(message, Assert.Throws<InvalidDataException>(() => validate(document, token)).Message);
            Assert.Equal(matrixOnlyRefusal,
                Assert.Throws<InvalidDataException>(() => validate(matrixOnly, token)).Message);
        }
    }

    /// <summary>A matrix channel alone needs no component base and stays admitted on linear-slot components.</summary>
    /// <remarks>
    ///     Control: the previous test shows the same matrix channel refused beside a component driver, so admission
    ///     here is the exclusivity rule, not an absent check.
    /// </remarks>
    [Fact]
    public void MatrixChannelsAloneStayAdmitted()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(true,
        [
            new SceneAnimation("matrix", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)],
                    SceneMatrixInterpolation.LinearClamped)
            ])
        ]);

        foreach (var validate in Validators())
        {
            Assert.Null(Record.Exception(() => validate(document, token)));
        }
    }

    /// <summary>Linear-slot components require standard world composition, as a Granny 2 frame does.</summary>
    /// <remarks>
    ///     Control: the matrix-only node with the same composite and the same policy is admitted, so the refusal
    ///     follows the linear-slot declaration.
    /// </remarks>
    [Fact]
    public void LinearSlotComponentsRefuseAnotherWorldCompositionPolicy()
    {
        var token = TestContext.Current.CancellationToken;
        var linear = Document(true, composition: SceneWorldComposition.Granny1Pc53);
        var matrixOnly = Document(false, composition: SceneWorldComposition.Granny1Pc53);

        foreach (var validate in Validators())
        {
            Assert.Equal("Node 0 mixes linear-slot components with another world-composition policy.",
                Assert.Throws<InvalidDataException>(() => validate(linear, token)).Message);
        }

        Assert.Null(Record.Exception(() => SceneValidation.ValidateStructure(matrixOnly, token)));
        Assert.Null(Record.Exception(() => SceneValidation.ValidatePose(matrixOnly, token)));
    }

    /// <summary>A rigid palette binding refuses linear-slot components even when they compose to identity.</summary>
    /// <remarks>
    ///     Control: the identity matrix-only attachment with the same binding is admitted, and the linear-slot node's
    ///     composite is identity too, so only the declaration can refuse it.
    /// </remarks>
    [Fact]
    public void RigidPaletteBindingRefusesLinearSlotComponents()
    {
        var token = TestContext.Current.CancellationToken;
        var binding = new SceneRigidSkinBinding(0, 0);
        var linear = RigidDocument(new SceneNode("rigid",
            new SceneLinearTrs(Vector3.Zero, Matrix4x4.Identity, Vector3.One), meshIndex: 0)
        {
            RigidSkinBinding = binding
        });
        var matrixOnly = RigidDocument(new SceneNode("rigid", Matrix4x4.Identity, meshIndex: 0)
        {
            RigidSkinBinding = binding
        });
        Assert.True(linear.Nodes[1].LocalTransform.IsIdentity);

        Action<ModelDocument, CancellationToken>[] validators =
            [SceneValidation.ValidateStructure, SceneValidation.ValidatePose];
        foreach (var validate in validators)
        {
            Assert.Equal("Rigid node 1 requires an unskinned mesh and an identity matrix-only local transform.",
                Assert.Throws<InvalidDataException>(() => validate(linear, token)).Message);
            Assert.Null(Record.Exception(() => validate(matrixOnly, token)));
        }
    }

    /// <summary>Lists the structural, pose and legacy validators, which share the channel and node rules.</summary>
    /// <returns>Each public validation entry point as a delegate.</returns>
    private static Action<ModelDocument, CancellationToken>[] Validators()
    {
        return [SceneValidation.ValidateStructure, SceneValidation.ValidatePose, SceneValidation.Validate];
    }

    /// <summary>Builds one clip that drives node 0 with the named channel family.</summary>
    /// <param name="channel">The channel family.</param>
    /// <returns>A structurally valid clip for a node with an explicit component base.</returns>
    private static SceneAnimation Clip(string channel)
    {
        var angle = new SceneCurve(1, [0, 1], [0, .5f]);
        return channel switch
        {
            "rotation-keyed" => new SceneAnimation(channel, [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, .6f, .8f])]),
            "rotation-constant" => new SceneAnimation(channel, [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.Constant, staticValue: [0, 0, .6f, .8f])
            ]),
            "translation-keyed" => new SceneAnimation(channel, [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 2, 3, 4, 5, 6])]),
            "scale-keyed" => new SceneAnimation(channel, [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1.5f, 1.5f, 1.5f, 2, 2, 2])]),
            "euler" => new SceneAnimation(channel, [], eulerRotationTracks:
                [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, angle, angle, angle)]),
            _ => new SceneAnimation(channel, [],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(1, 0, 0))])
        };
    }

    /// <summary>Builds one placed node whose sheared slot no TRS can hold, declared as components or as their composite.</summary>
    /// <param name="linear">True for linear-slot components; false for the matrix-only node with the same composite.</param>
    /// <param name="clips">Optional clips under validation.</param>
    /// <param name="composition">The node's declared world-composition policy.</param>
    /// <returns>A one-node, one-triangle document.</returns>
    private static ModelDocument Document(bool linear, IEnumerable<SceneAnimation>? clips = null,
        SceneWorldComposition composition = SceneWorldComposition.Standard)
    {
        var components = new SceneLinearTrs(new Vector3(1, 2, 3),
            new Matrix4x4(1, .25f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), new Vector3(1.5f, 1.5f, 1.5f));
        var node = linear
            ? new SceneNode("node", components, meshIndex: 0) { WorldComposition = composition }
            : new SceneNode("node", components.ToMatrix(), meshIndex: 0) { WorldComposition = composition };
        return new ModelDocument("fixture", "linear-slot", [new SceneDefinition("scene", [0])], [node],
            [ScenePoseTestScenes.Triangle()], animations: clips);
    }

    /// <summary>Builds a palette joint with one rigid attachment, following the ordinary rigid-binding fixture.</summary>
    /// <param name="rigid">The attachment node, bound to palette entry zero.</param>
    /// <returns>A two-node document whose skin's only joint is the attachment's parent.</returns>
    private static ModelDocument RigidDocument(SceneNode rigid)
    {
        var joint = Matrix4x4.CreateScale(2, 3, 4);
        joint.Translation = new Vector3(10, 20, 30);
        return new ModelDocument("fixture", "rigid-palette", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", joint, [1]), rigid], [ScenePoseTestScenes.Triangle()],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.CreateTranslation(-1, -2, -3)], 0)]);
    }

    /// <summary>Reads all sixteen row-major matrix lanes as raw bit patterns.</summary>
    /// <param name="matrix">The matrix under comparison.</param>
    /// <returns>The sixteen bit patterns in row-major order.</returns>
    private static int[] MatrixBits(Matrix4x4 matrix)
    {
        float[] lanes =
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
        return Array.ConvertAll(lanes, BitConverter.SingleToInt32Bits);
    }
}
