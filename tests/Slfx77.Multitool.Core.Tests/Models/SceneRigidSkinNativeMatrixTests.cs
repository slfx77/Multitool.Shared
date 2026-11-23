// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks a rigid palette binding against independently captured original matrix bits.</summary>
public sealed class SceneRigidSkinNativeMatrixTests
{
    // Numerical observations, not copied implementation: LCP PC final, Granny 2.4.0.10 pre-release,
    // DLL SHA256 bf8352a753a7b769faa3fdd4b10ed1b95bf5de2b5432ff5c097a7d87bfb6fb33.
    // LcpNativeRigid01 identifies mesh binding 1 -> Box09 bone 6. LcpNativeVertex03 sample 1
    // and Granny2HierarchyNative02 row 6 capture PC24, idle t=0, identity actor root.
    // The controlled local below is deliberately reused as fixture rest; it is not the file rest frame.
    private static readonly int[] ParentWorldBits =
    [
        860032444, 901037505, 1065353216, 0,
        953682944, -1082130432, 901278601, 0,
        1065353215, 953677824, -1301803606, 0,
        1048653112, 1090014635, 1125790117, 1065353216
    ];

    private static readonly int[] JointWorldBits =
    [
        1065207804, 1040615199, -1274016404, 0,
        866239393, 882046832, 1065353216, 0,
        1040615197, -1082275843, 877965435, 0,
        1097146269, -1045315959, 1128563288, 1065353216
    ];

    private static readonly int[] InverseBindBits =
    [
        1065208034, 867415705, 1040608252, 0,
        1040608252, 870536300, -1082275614, 0,
        -1277450854, 1065353216, 868841717, 0,
        -1053775465, -1018922300, -1044442038, 1065353216
    ];

    private static readonly int[] PaletteBits =
    [
        1065353216, 953874432, -1295500331, 0,
        -1193611264, 1065353216, -1276628969, 0,
        -1301539420, 875799637, 1065353216, 0,
        1047678272, 1008166912, 1022522900, 1065353216
    ];

    /// <summary>The joint, palette and rigid mesh retain captured bits through pose and camera-free presentation.</summary>
    /// <param name="sampleClip">Whether an ordinary descendant's translation channel is sampled.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CapturedBox09CompositeReachesRigidChildAndDescendant(bool sampleClip)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        if (sampleClip)
        {
            evaluator.EvaluateClip(pose, 0, 1, token);
        }
        else
        {
            evaluator.EvaluateRest(pose, token);
        }

        Assert.Equal(ParentWorldBits, Bits(pose.WorldMatrices.Span[0]));
        Assert.Equal(JointWorldBits, Bits(pose.WorldMatrices.Span[1]));
        Assert.Equal(PaletteBits, Bits(Assert.Single(pose.GetSkinMatrices(0).ToArray())));
        Assert.Equal(PaletteBits, Bits(pose.WorldMatrices.Span[2]));
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[2]);
        Assert.Null(document.Nodes[2].SkinIndex);
        Assert.Null(document.Meshes[0].Primitives[0].SkinInfluences);

        // This descendant uses the ordinary scene matrix contract, not an original GPU arithmetic claim.
        var descendantLocal = sampleClip ? Matrix4x4.CreateTranslation(2, 3, 5) : Matrix4x4.Identity;
        var descendantWorld = descendantLocal * Matrix(PaletteBits);
        Assert.Equal(descendantLocal, pose.LocalMatrices.Span[3]);
        Assert.Equal(Bits(descendantWorld), Bits(pose.WorldMatrices.Span[3]));

        presentation.Update(pose, null, token);
        Assert.False(presentation.RequiresCamera);
        Assert.Equal(JointWorldBits, Bits(presentation.GetWorldTransform(1)));
        Assert.Equal(PaletteBits, Bits(presentation.GetWorldTransform(2)));
        Assert.Equal(Bits(descendantWorld), Bits(presentation.GetWorldTransform(3)));
    }

    /// <summary>Retains captured parent, quaternion and inverse bits while collapsing unrelated source ancestors.</summary>
    /// <returns>A four-node scene with one unskinned rigid mesh and an ordinary animated descendant.</returns>
    private static ModelDocument Document()
    {
        var transform = new SceneGrannySrt(
            new Vector3(Float(1110000320), Float(1106236681), Float(1096878476)),
            new Quaternion(Float(-1091658970), Float(-1091658951), Float(-1089985420), Float(1057498238)),
            Matrix4x4.Identity);
        var frame = new SceneGranny2Frame(transform,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc24);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "captured Box09 composite", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("captured bone 5 world", Matrix(ParentWorldBits), [1]),
                new SceneNode("Box09", frame, [2]),
                new SceneNode("rigid mesh", Matrix4x4.Identity, [3], 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
                new SceneNode("ordinary descendant", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ],
            [new SceneMesh("mesh", [primitive])], animations:
            [
                new SceneAnimation("descendant translation", [], transformTracks:
                    [new SceneTransformTrack(3, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 3, 5])])
            ],
            skins: [new SceneSkin("original inverse", [1], [Matrix(InverseBindBits)], 1)]);
    }

    /// <summary>Decodes a captured scalar without decimal conversion or normalization.</summary>
    /// <param name="bits">The signed IEEE binary32 encoding.</param>
    /// <returns>The exact captured Float32 value.</returns>
    private static float Float(int bits)
    {
        return BitConverter.Int32BitsToSingle(bits);
    }

    /// <summary>Decodes the captured row-major matrix layout without transposition.</summary>
    /// <param name="bits">Sixteen captured Float32 encodings.</param>
    /// <returns>The complete stored scene matrix.</returns>
    private static Matrix4x4 Matrix(ReadOnlySpan<int> bits)
    {
        return new Matrix4x4(
            Float(bits[0]), Float(bits[1]), Float(bits[2]), Float(bits[3]),
            Float(bits[4]), Float(bits[5]), Float(bits[6]), Float(bits[7]),
            Float(bits[8]), Float(bits[9]), Float(bits[10]), Float(bits[11]),
            Float(bits[12]), Float(bits[13]), Float(bits[14]), Float(bits[15]));
    }

    /// <summary>Reads all stored matrix bits, including the homogeneous row and signed zeros.</summary>
    /// <param name="value">The published row-vector matrix.</param>
    /// <returns>Sixteen ordered IEEE binary32 encodings.</returns>
    private static int[] Bits(Matrix4x4 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.M11), BitConverter.SingleToInt32Bits(value.M12),
            BitConverter.SingleToInt32Bits(value.M13), BitConverter.SingleToInt32Bits(value.M14),
            BitConverter.SingleToInt32Bits(value.M21), BitConverter.SingleToInt32Bits(value.M22),
            BitConverter.SingleToInt32Bits(value.M23), BitConverter.SingleToInt32Bits(value.M24),
            BitConverter.SingleToInt32Bits(value.M31), BitConverter.SingleToInt32Bits(value.M32),
            BitConverter.SingleToInt32Bits(value.M33), BitConverter.SingleToInt32Bits(value.M34),
            BitConverter.SingleToInt32Bits(value.M41), BitConverter.SingleToInt32Bits(value.M42),
            BitConverter.SingleToInt32Bits(value.M43), BitConverter.SingleToInt32Bits(value.M44)
        ];
    }
}
