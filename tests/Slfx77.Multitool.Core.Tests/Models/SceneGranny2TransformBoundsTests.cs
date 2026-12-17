// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks qualified matrix enclosures against native captures and successful finite runtime evaluations.</summary>
public sealed class SceneGranny2TransformBoundsTests
{
    private static readonly SceneGranny2Precision[] Precisions =
        [SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53];

    private static readonly float[] ParentParameters = [-1, -.5f, 0, .5f, 1];
    private static readonly (float Start, float Stop)[] SampleWindows = [(.25f, .3f), (.5f, MathF.BitIncrement(.5f))];

    private static readonly SceneGranny2TransformComponents[] SkinOverflowFlags =
        [SceneGranny2TransformComponents.None, SceneGranny2TransformComponents.ScaleShear];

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

    /// <summary>Native flag dispatch differs from public composite construction, including nonunit rotation amplitude.</summary>
    /// <param name="flags">The native transform flags.</param>
    /// <param name="compositeBits">The sixteen recorded public-composite lanes.</param>
    /// <param name="worldBits">The sixteen recorded identity-parent world lanes.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0,
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[] { 1065353216, 0, 0, 0, 0, 1065353216, 0, 0, 0, 0, 1065353216, 0, 0, 0, 0, 1065353216 })]
    [InlineData((SceneGranny2TransformComponents)1,
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[]
        {
            1065353216, 0, 0, 0, 0, 1065353216, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128, 1084227584,
            1065353216
        })]
    [InlineData((SceneGranny2TransformComponents)2,
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        })]
    [InlineData((SceneGranny2TransformComponents)3,
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[]
        {
            1056964608, 1061158912, 0, 0, -1086324736, 1056964608, 0, 0, 0, 0, 1065353216, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        })]
    [InlineData((SceneGranny2TransformComponents)4,
        new[]
        {
            1065353216, 1069547520, 0, 0, -1072693248, 1069547520, 0, 0, 0, 0, 1082130432, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[]
        {
            1065353216, 1069547520, 0, 0, -1072693248, 1069547520, 0, 0, 0, 0, 1082130432, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        })]
    [InlineData((SceneGranny2TransformComponents)7,
        new[]
        {
            1065353216, 1069547520, 0, 0, -1072693248, 1069547520, 0, 0, 0, 0, 1082130432, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        },
        new[]
        {
            1065353216, 1069547520, 0, 0, -1072693248, 1069547520, 0, 0, 0, 0, 1082130432, 0, 1073741824, 1077936128,
            1084227584, 1065353216
        })]
    public void SyntheticFlagsMatchNativeBits(SceneGranny2TransformComponents flags, int[] compositeBits,
        int[] worldBits)
    {
        // LcpNativeLocalMatrix01/samples.json, synthetic inputs 756..761 in both native precision modes.
        var local = new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(0, 0, .5f, .75f),
            Matrix4x4.CreateScale(2, 3, 4));
        foreach (var precision in Precisions)
        {
            var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(local, flags, precision),
                TestContext.Current.CancellationToken);
            AssertMatrixBits(compositeBits,
                SceneGranny2TransformBounds.BuildLocalComposite(frame, TestContext.Current.CancellationToken));
            AssertMatrixBits(worldBits, SceneGranny2TransformBounds.ComposeWorld(frame,
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Captured rotations and reflected shear preserve precision-specific rounding and signed zero.</summary>
    /// <param name="precision">The native matrix operation precision, independent of the source pose precision.</param>
    /// <param name="sourceBits">The original flags and sixteen stored transform components.</param>
    /// <param name="compositeBits">The independently recorded public-composite lanes.</param>
    /// <param name="worldBits">The independently recorded identity-parent world lanes.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            3, 1015482784, 1093404366, 1110456983, 0, 0, -1087519913, 1060896490, 1065353216, 0, 0, 0, 1065353216, 0, 0,
            0, 1065353216
        },
        new[]
        {
            1033954936, -1082182290, int.MinValue, 0, 1065301358, 1033954936, 0, 0, 0, int.MinValue, 1065353216, 0,
            1015482784, 1093404366, 1110456983, 1065353216
        },
        new[]
        {
            1033954936, -1082182290, 0, 0, 1065301358, 1033954936, 0, 0, 0, 0, 1065353216, 0, 1015482784, 1093404366,
            1110456983, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            3, 1015482784, 1093404366, 1110456983, 0, 0, -1087519913, 1060896490, 1065353216, 0, 0, 0, 1065353216, 0, 0,
            0, 1065353216
        },
        new[]
        {
            1033954934, -1082182290, int.MinValue, 0, 1065301358, 1033954934, 0, 0, 0, int.MinValue, 1065353216, 0,
            1015482784, 1093404366, 1110456983, 1065353216
        },
        new[]
        {
            1033954936, -1082182290, 0, 0, 1065301358, 1033954936, 0, 0, 0, 0, 1065353216, 0, 1015482784, 1093404366,
            1110456983, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            7, 1115632256, 1106081983, 1098469366, 1059001652, 1059001667, -1095974943, 1051508727, 1065353216,
            -1450803726, 730264504, -1457413540, 1065353216, -1458415235, -1417219144, 681133424, -1082130432
        },
        new[]
        {
            -1258291199, 1057713544, -1084837105, 0, 1065353214, 903872512, 878706691, 0, -1245708288, 1062646542,
            1057713544, 0, 1115632256, 1106081983, 1098469366, 1065353216
        },
        new[]
        {
            -1258291199, 1057713544, -1084837105, 0, 1065353214, 903872512, 878706691, 0, -1245708288, 1062646542,
            1057713544, 0, 1115632256, 1106081983, 1098469366, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            7, 1115632256, 1106081983, 1098469366, 1059001652, 1059001667, -1095974943, 1051508727, 1065353216,
            -1450803726, 730264504, -1457413540, 1065353216, -1458415235, -1417219144, 681133424, -1082130432
        },
        new[]
        {
            -1257173488, 1057713545, -1084837105, 0, 1065353214, 903987400, 878706691, 0, -1245708288, 1062646542,
            1057713543, 0, 1115632256, 1106081983, 1098469366, 1065353216
        },
        new[]
        {
            -1257173488, 1057713545, -1084837105, 0, 1065353214, 903987400, 878706691, 0, -1245708288, 1062646542,
            1057713543, 0, 1115632256, 1106081983, 1098469366, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            3, 1083722675, -1136261110, 1083734799, -1086495650, -1088867597, 1032150180, 1050271262, 1065353216, 0, 0,
            0, 1065353216, 0, 0, 0, 1065353216
        },
        new[]
        {
            1049424040, 1064088158, 1049023464, 0, 1062774872, -1110232064, -1090139894, 0, -1091994218, 1052492587,
            -1085303148, 0, 1083722675, -1136261110, 1083734799, 1065353216
        },
        new[]
        {
            1049424040, 1064088158, 1049023464, 0, 1062774872, -1110232064, -1090139894, 0, -1091994218, 1052492587,
            -1085303148, 0, 1083722675, -1136261110, 1083734799, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            3, 1083722675, -1136261110, 1083734799, -1086495650, -1088867597, 1032150180, 1050271262, 1065353216, 0, 0,
            0, 1065353216, 0, 0, 0, 1065353216
        },
        new[]
        {
            1049424039, 1064088158, 1049023464, 0, 1062774873, -1110232069, -1090139894, 0, -1091994218, 1052492587,
            -1085303147, 0, 1083722675, -1136261110, 1083734799, 1065353216
        },
        new[]
        {
            1049424040, 1064088158, 1049023464, 0, 1062774872, -1110232064, -1090139894, 0, -1091994218, 1052492587,
            -1085303148, 0, 1083722675, -1136261110, 1083734799, 1065353216
        })]
    public void CapturedFramesMatchNativeBits(SceneGranny2Precision precision, int[] sourceBits,
        int[] compositeBits, int[] worldBits)
    {
        // LcpNativeLocalMatrix01/samples.json inputs 0 (Bip01), 8 (Box07), 36 (R Finger0).
        // Input frames are PC24 controlled-pose samples at time zero; the matrix probe independently selects PC24/PC53.
        // Receipt SHA256 41d7e7f827c58fd8984cd44996f7b4cca276874305240676a94d23a19564a6ca.
        // Granny 2.4.0.10 DLL SHA256 bf8352a753a7b769faa3fdd4b10ed1b95bf5de2b5432ff5c097a7d87bfb6fb33.
        var local = FromNativeBits(sourceBits);
        var flags = (SceneGranny2TransformComponents)sourceBits[0];
        var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(local, flags, precision),
            TestContext.Current.CancellationToken);
        AssertMatrixBits(compositeBits,
            SceneGranny2TransformBounds.BuildLocalComposite(frame, TestContext.Current.CancellationToken));
        AssertMatrixBits(worldBits, SceneGranny2TransformBounds.ComposeWorld(frame,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), TestContext.Current.CancellationToken));
    }

    /// <summary>Nonidentity parent fixtures distinguish copy, x87 translation, SSE rotation and full scale/shear paths.</summary>
    /// <param name="precision">The captured x87 precision; SSE operations retain their separate binary32 policy.</param>
    /// <param name="sourceBits">The original flags and sixteen stored transform components.</param>
    /// <param name="parentBits">The sixteen original row-vector parent matrix components.</param>
    /// <param name="worldBits">The independently recorded parent-composed output.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            0, 1073741824, 1077936128, 1084227584, 0, 0, 1056964608, 1061158912, -1073741824, 0, 0, 0, 1077936128, 0, 0,
            0, 1056964608
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            0, 1073741824, 1077936128, 1084227584, 0, 0, 1056964608, 1061158912, -1073741824, 0, 0, 0, 1077936128, 0, 0,
            0, 1056964608
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            1, 1073741824, 1077936128, 1084227584, 0, 0, 1056964608, 1061158912, -1073741824, 0, 0, 0, 1077936128, 0, 0,
            0, 1056964608
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            -1097229928, 1074161673, 1085276160, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            1, 1073741824, 1077936128, 1084227584, 0, 0, 1056964608, 1061158912, -1073741824, 0, 0, 0, 1077936128, 0, 0,
            0, 1056964608
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            -1097229930, 1074161674, 1085276160, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            3, -1058537472, 1023410176, 1075838976, 1036831949, -1102263091, 1050253722, 1061158912, -1073741824,
            1048576000, -1090519040, 1061158912, 1077936128, 1067450368, -1107296256, 1056964608, 1059061760
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1089545962, 1049817514, 1053474948, 0, 1055286886, 1057971241, 1023879939, 0, 1056494846, -1103001288,
            1065185444, 0, 1088998604, 1018430698, 1076887552, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            3, -1058537472, 1023410176, 1075838976, 1036831949, -1102263091, 1050253722, 1061158912, -1073741824,
            1048576000, -1090519040, 1061158912, 1077936128, 1067450368, -1107296256, 1056964608, 1059061760
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            -1089545962, 1049817514, 1053474948, 0, 1055286886, 1057971241, 1023879939, 0, 1056494846, -1103001288,
            1065185444, 0, 1088998604, 1018430698, 1076887552, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc24,
        new[]
        {
            7, -1058537472, 1023410176, 1075838976, 1036831949, -1102263091, 1050253722, 1061158912, -1073741824,
            1048576000, -1090519040, 1061158912, 1077936128, 1067450368, -1107296256, 1056964608, 1059061760
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            1068647842, -1106935545, -1083959148, 0, 1069157450, 1070866629, 1060202611, 0, 1066571662, 1054896815,
            1055689539, 0, 1088998604, 1018430698, 1076887552, 1065353216
        })]
    [InlineData(SceneGranny2Precision.Pc53,
        new[]
        {
            7, -1058537472, 1023410176, 1075838976, 1036831949, -1102263091, 1050253722, 1061158912, -1073741824,
            1048576000, -1090519040, 1061158912, 1077936128, 1067450368, -1107296256, 1056964608, 1059061760
        },
        new[]
        {
            -1083808154, int.MinValue, 0, 0, 0, 1060320051, int.MinValue, int.MinValue, 1050253722, 0, 1066192077, 0,
            int.MinValue, 953267991, 0, 1065353216
        },
        new[]
        {
            1068647841, -1106935544, -1083959148, 0, 1069157449, 1070866629, 1060202611, 0, 1066571661, 1054896815,
            1055689539, 0, 1088998604, 1018430698, 1076887552, 1065353216
        })]
    public void NonidentityParentMatchesNativeBits(SceneGranny2Precision precision, int[] sourceBits,
        int[] parentBits, int[] worldBits)
    {
        // LcpNativeParentMatrix01/samples.json inputs 18/19/33/35: flags 0/1/3/7, non-dyadic signed-zero parent.
        // Inputs 18/19 use the offunit signed diagonal payload; 33/35 use the non-dyadic offunit shear payload.
        // Receipt SHA256 8766f8eceed115d39a374cffe829fdb9e4ab00a5fdc15b99f427f43d670d7e6c.
        var local = FromNativeBits(sourceBits);
        var parent = MatrixFromBits(parentBits);
        var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(local,
            (SceneGranny2TransformComponents)sourceBits[0], precision), TestContext.Current.CancellationToken);
        AssertMatrixBits(worldBits, SceneGranny2TransformBounds.ComposeWorld(frame,
            SceneAffineMatrixEnvelope.FromMatrix(parent), TestContext.Current.CancellationToken));
    }

    /// <summary>The original Box09 palette capture rejects a generic inverse-bind product as a singleton oracle.</summary>
    [Fact]
    public void CapturedBox09PaletteRetainsNativeBits()
    {
        // LcpNativeVertex03 sample 1 and Granny2HierarchyNative02 row 6: PC24, idle t=0, identity root.
        // Exact native inputs and expected composite are shared with SceneRigidSkinNativeMatrixTests.
        var result = SceneGranny2TransformBounds.ComposeSkinMatrix(MatrixFromBits(InverseBindBits),
            SceneAffineMatrixEnvelope.FromMatrix(MatrixFromBits(JointWorldBits)),
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        AssertMatrixBits(PaletteBits, result);
    }

    /// <summary>Successful Float32 subnormal translations survive source stores through all three singleton stages.</summary>
    /// <param name="precision">
    ///     The source operation precision, whose intermediate exponent range is distinct from Float32
    ///     storage.
    /// </param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void TinyStoredTranslationsAreNotFlushedToZero(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(float.Epsilon, -float.Epsilon, 2 * float.Epsilon);
        var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(
            new SceneGrannySrt(translation, Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, precision), token);
        var expected = Bits(Matrix4x4.CreateTranslation(translation));
        AssertMatrixBits(expected, SceneGranny2TransformBounds.BuildLocalComposite(frame, token));
        var world = SceneGranny2TransformBounds.ComposeWorld(frame,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
        AssertMatrixBits(expected, world);
        AssertMatrixBits(expected, SceneGranny2TransformBounds.ComposeSkinMatrix(Matrix4x4.Identity, world,
            SceneGranny2TransformComponents.Translation, precision, token));
    }

    /// <summary>Every admitted flag mask retains all stored runtime bits through local, world and palette singleton stages.</summary>
    /// <param name="flags">The complete native component mask.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0)]
    [InlineData((SceneGranny2TransformComponents)1)]
    [InlineData((SceneGranny2TransformComponents)2)]
    [InlineData((SceneGranny2TransformComponents)3)]
    [InlineData((SceneGranny2TransformComponents)4)]
    [InlineData((SceneGranny2TransformComponents)5)]
    [InlineData((SceneGranny2TransformComponents)6)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void AllFlagPathsRetainSingletonRuntimeBits(SceneGranny2TransformComponents flags)
    {
        var token = TestContext.Current.CancellationToken;
        var local = new SceneGrannySrt(new Vector3(-7, .03125f, 2.5f), new Quaternion(.1f, -.2f, .3f, .75f),
            new Matrix4x4(-2, .75f, -.25f, 0, .25f, 3, .5f, 0, -.5f, 1.25f, .625f, 0, 0, 0, 0, 1));
        var parent = Parent(.5f);
        parent.M14 = parent.M24 = parent.M34 = BitConverter.Int32BitsToSingle(int.MinValue);
        var inverse = Matrix4x4.CreateTranslation(1, -2, 3);
        foreach (var precision in Precisions)
        {
            var frame = new SceneGranny2Frame(local, flags, precision);
            var bounds = SceneGranny2FrameBounds.FromFrame(frame, token);
            AssertMatrixBits(Bits(frame.ToLocalMatrix(token)),
                SceneGranny2TransformBounds.BuildLocalComposite(bounds, token));
            var actualWorld = frame.ComposeWorld(parent, token);
            var world = SceneGranny2TransformBounds.ComposeWorld(bounds, SceneAffineMatrixEnvelope.FromMatrix(parent),
                token);
            AssertMatrixBits(Bits(actualWorld), world);
            AssertMatrixBits(Bits(frame.ComposeSkinMatrix(inverse, actualWorld, token)),
                SceneGranny2TransformBounds.ComposeSkinMatrix(inverse, world, flags, precision, token));
        }
    }

    /// <summary>
    ///     Hand-derived cancellation fixtures retain source reduction order and precision instead of ordinary affine
    ///     multiplication.
    /// </summary>
    /// <param name="flags">The complete native dispatch mask.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0)]
    [InlineData((SceneGranny2TransformComponents)1)]
    [InlineData((SceneGranny2TransformComponents)2)]
    [InlineData((SceneGranny2TransformComponents)3)]
    [InlineData((SceneGranny2TransformComponents)4)]
    [InlineData((SceneGranny2TransformComponents)5)]
    [InlineData((SceneGranny2TransformComponents)6)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void PaletteReductionRetainsIndependentCancellationResult(SceneGranny2TransformComponents flags)
    {
        const float large = 16777216;
        var inverse = Matrix4x4.CreateTranslation(1, 1, 1);
        var world = new Matrix4x4(large, 0, 0, 0, 1, 1, 0, 0, 1, 0, 1, 0, -large, 0, 0, 1);
        foreach (var precision in Precisions)
        {
            // Existing SkinMatrixTests derives SSE x,y,translation,z -> 1; x87 z,x,y,translation -> PC24 0 or PC53 2.
            var x = 1f;
            if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
            {
                x = precision == SceneGranny2Precision.Pc24 ? 0f : 2f;
            }

            var expected = world;
            expected.Translation = new Vector3(x, 1, 1);
            AssertMatrixBits(Bits(expected), SceneGranny2TransformBounds.ComposeSkinMatrix(inverse,
                SceneAffineMatrixEnvelope.FromMatrix(world), flags, precision, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Real sampled SRT frames and independently varying parent matrices stay inside local, world and skin envelopes.</summary>
    /// <param name="flags">Presence of the actual source channels.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0)]
    [InlineData((SceneGranny2TransformComponents)1)]
    [InlineData((SceneGranny2TransformComponents)2)]
    [InlineData((SceneGranny2TransformComponents)3)]
    [InlineData((SceneGranny2TransformComponents)4)]
    [InlineData((SceneGranny2TransformComponents)5)]
    [InlineData((SceneGranny2TransformComponents)6)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void SampledFramesAndVariableParentsRemainEnclosed(SceneGranny2TransformComponents flags)
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = new Matrix4x4(1, .25f, -.5f, 0, -.125f, -2, .25f, 0, .5f, .125f, 1.5f, 0, 3, -4, 2, 1);
        var parent = ParentEnvelope();
        foreach (var precision in Precisions)
        {
            var source = Source(flags, precision);
            foreach (var window in SampleWindows)
            {
                var frame = SceneGranny2SrtBounds.Enclose(source, window.Start, window.Stop, token);
                var local = SceneGranny2TransformBounds.BuildLocalComposite(frame, token);
                var world = SceneGranny2TransformBounds.ComposeWorld(frame, parent, token);
                var skin = SceneGranny2TransformBounds.ComposeSkinMatrix(inverse, world, flags, precision, token);
                for (var step = 0; step <= 64; step++)
                {
                    var seconds = (float)(window.Start + ((double)window.Stop - window.Start) * step / 64);
                    var sampled = source.SampleFrame(seconds, token);
                    AssertContains(local, sampled.ToLocalMatrix(token));
                    foreach (var parentParameter in ParentParameters)
                    {
                        var sampledWorld = sampled.ComposeWorld(Parent(parentParameter), token);
                        AssertContains(world, sampledWorld);
                        AssertContains(skin, sampled.ComposeSkinMatrix(inverse, sampledWorld, token));
                    }
                }
            }
        }
    }

    /// <summary>Null inputs, invalid skin policies and malformed inverse binds are refused before a result is returned.</summary>
    [Fact]
    public void InvalidInputsAndPoliciesRemainRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53), token);
        var world = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArgumentNullException>(() => SceneGranny2TransformBounds.BuildLocalComposite(null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneGranny2TransformBounds.ComposeWorld(null!, world, token));
        Assert.Throws<ArgumentNullException>(() => SceneGranny2TransformBounds.ComposeWorld(frame, null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(Matrix4x4.Identity,
            null!, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(
            Matrix4x4.Identity,
            world, (SceneGranny2TransformComponents)8, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(
            Matrix4x4.Identity,
            world, SceneGranny2TransformComponents.None, (SceneGranny2Precision)(-1), token));
        var projective = Matrix4x4.Identity;
        projective.M14 = 1;
        var nonfinite = Matrix4x4.Identity;
        nonfinite.M22 = float.NaN;
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(projective, world,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(nonfinite, world,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
    }

    /// <summary>Pre-cancellation prevents all three stages while immutable source ranges remain available for later calls.</summary>
    [Fact]
    public void CancellationLeavesRetainedInputsUsable()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53), token);
        var parent = SceneAffineMatrixEnvelope.FromMatrix(Parent(.5f));
        var lanes = frame.Lanes.ToArray();
        var components = parent.Components.ToArray();
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2TransformBounds.BuildLocalComposite(frame, canceled));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2TransformBounds.ComposeWorld(frame, parent, canceled));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformBounds.ComposeSkinMatrix(
            Matrix4x4.Identity,
            parent, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, canceled));
        Assert.Equal(lanes, frame.Lanes);
        Assert.Equal(components, parent.Components);
        AssertMatrixBits(Bits(Matrix4x4.Identity), SceneGranny2TransformBounds.BuildLocalComposite(frame, token));
        AssertMatrixBits(Bits(Parent(.5f)), SceneGranny2TransformBounds.ComposeWorld(frame, parent, token));
    }

    /// <summary>Required overflow remains visible while the zero-flag world copy still ignores unused finite raw rotation.</summary>
    /// <param name="precision">The selected source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonfiniteOutputIsNotClampedOrHidden(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var huge = new SceneGrannySrt(Vector3.Zero, new Quaternion(float.MaxValue, 0, 0, 1), Matrix4x4.Identity);
        var raw = SceneGranny2FrameBounds.FromFrame(
            new SceneGranny2Frame(huge, SceneGranny2TransformComponents.None, precision), token);
        var rotated =
            SceneGranny2FrameBounds.FromFrame(
                new SceneGranny2Frame(huge, SceneGranny2TransformComponents.Rotation, precision), token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArithmeticException>(() => SceneGranny2TransformBounds.BuildLocalComposite(raw, token));
        Assert.Throws<ArithmeticException>(() => SceneGranny2TransformBounds.ComposeWorld(rotated, identity, token));
        AssertMatrixBits(Bits(Matrix4x4.Identity), SceneGranny2TransformBounds.ComposeWorld(raw, identity, token));
        var inverse = Matrix4x4.CreateScale(float.MaxValue, 1, 1);
        var doubled = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        foreach (var flags in SkinOverflowFlags)
        {
            Assert.Throws<ArithmeticException>(() =>
                SceneGranny2TransformBounds.ComposeSkinMatrix(inverse, doubled, flags, precision, token));
        }
    }

    /// <summary>Creates actual optional source channels whose raw curves require sampling and quaternion finalization.</summary>
    /// <param name="flags">The desired channel-presence mask.</param>
    /// <param name="precision">The binding and sampling precision.</param>
    /// <returns>The unchanged bounded SRT source.</returns>
    private static SceneGranny2SrtCurve Source(SceneGranny2TransformComponents flags, SceneGranny2Precision precision)
    {
        var translation = (flags & SceneGranny2TransformComponents.Translation) == 0
            ? null
            : new SceneGrannyCurve(1, 3, [0, 1], [-1, 2, -3, 4, -.5f, 2]);
        var rotation = (flags & SceneGranny2TransformComponents.Rotation) == 0
            ? null
            : new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, .1f, -.2f, .15f, .95f]);
        SceneGrannyCurve[]? scale = (flags & SceneGranny2TransformComponents.ScaleShear) == 0
            ? null
            :
            [
                new SceneGrannyCurve(1, 3, [0, 1], [-1, .125f, -.25f, -2, .25f, .5f]),
                new SceneGrannyCurve(1, 3, [0, 1], [.25f, 1.5f, -.125f, -.5f, 2, .25f]),
                new SceneGrannyCurve(1, 3, [0, 1], [-.125f, .25f, 1, .5f, -.25f, .75f])
            ];
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, scale,
            precision, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Provides a signed affine parent with independently varying basis and translation lanes.</summary>
    /// <param name="amount">A dyadic parameter from minus one to one.</param>
    /// <returns>The finite row-vector parent, with no matrix multiplication hidden in the fixture.</returns>
    private static Matrix4x4 Parent(float amount)
    {
        return new Matrix4x4(
            1 + .125f * amount, .25f, -.125f, 0,
            -.25f, -2 + .25f * amount, .5f, 0,
            .125f, -.25f, 1.5f - .125f * amount, 0,
            2 + amount, -3 + .5f * amount, 4 - .25f * amount, 1);
    }

    /// <summary>Encloses the independent affine parent fixture by its exact monotone endpoint lanes.</summary>
    /// <returns>A finite envelope containing every admitted parent parameter.</returns>
    private static SceneAffineMatrixEnvelope ParentEnvelope()
    {
        var first = Values(Parent(-1));
        var last = Values(Parent(1));
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Bound.FromBounds(Math.Min(first[lane], last[lane]), Math.Max(first[lane], last[lane]));
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Checks each successful finite runtime matrix against its qualified output range.</summary>
    /// <param name="envelope">The complete finite affine interval result.</param>
    /// <param name="actual">One real sampled source output, not a definedness proof for other inputs.</param>
    private static void AssertContains(SceneAffineMatrixEnvelope envelope, Matrix4x4 actual)
    {
        var values = Values(actual);
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.True(double.IsFinite(envelope.Components[lane].Low));
            Assert.True(double.IsFinite(envelope.Components[lane].High));
            Assert.InRange(values[lane], envelope.Components[lane].Low, envelope.Components[lane].High);
        }
    }

    /// <summary>Checks singleton endpoints against independently expected widened Float32 bits, including zero signs.</summary>
    /// <param name="expected">Sixteen original row-major IEEE binary32 encodings.</param>
    /// <param name="actual">The complete matrix enclosure returned by the tested stage.</param>
    private static void AssertMatrixBits(int[] expected, SceneAffineMatrixEnvelope actual)
    {
        Assert.Equal(16, actual.Components.Count);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            var bits = BitConverter.DoubleToInt64Bits(Float(expected[lane]));
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].Low));
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].High));
        }
    }

    /// <summary>Exposes stored matrix lanes without recomposition or normalization.</summary>
    /// <param name="value">The complete row-vector affine matrix.</param>
    /// <returns>Sixteen component values in M11 through M44 order.</returns>
    private static float[] Values(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44
        ];
    }

    /// <summary>Retains each source matrix lane's IEEE encoding for exact singleton comparison.</summary>
    /// <param name="value">The finite sampled matrix.</param>
    /// <returns>The sixteen stored Float32 bit patterns.</returns>
    private static int[] Bits(Matrix4x4 value)
    {
        return Array.ConvertAll(Values(value), BitConverter.SingleToInt32Bits);
    }

    /// <summary>Converts the retained native column-vector scale/shear storage to the scene row-vector contract.</summary>
    /// <param name="bits">Exactly seventeen fixture values: flags, translation, quaternion and native scale/shear.</param>
    /// <returns>The unchanged numeric source frame with only its scale/shear layout transposed.</returns>
    private static SceneGrannySrt FromNativeBits(int[] bits)
    {
        var translation = new Vector3(Float(bits[1]), Float(bits[2]), Float(bits[3]));
        var rotation = new Quaternion(Float(bits[4]), Float(bits[5]), Float(bits[6]), Float(bits[7]));
        var scaleShear = new Matrix4x4(
            Float(bits[8]), Float(bits[11]), Float(bits[14]), 0,
            Float(bits[9]), Float(bits[12]), Float(bits[15]), 0,
            Float(bits[10]), Float(bits[13]), Float(bits[16]), 0,
            0, 0, 0, 1);
        return new SceneGrannySrt(translation, rotation, scaleShear);
    }

    /// <summary>Reconstructs an independently recorded row-vector affine parent without modifying signed zeros.</summary>
    /// <param name="bits">The sixteen recorded row-major matrix bit patterns.</param>
    /// <returns>The unchanged parent matrix.</returns>
    private static Matrix4x4 MatrixFromBits(int[] bits)
    {
        return new Matrix4x4(
            Float(bits[0]), Float(bits[1]), Float(bits[2]), Float(bits[3]),
            Float(bits[4]), Float(bits[5]), Float(bits[6]), Float(bits[7]),
            Float(bits[8]), Float(bits[9]), Float(bits[10]), Float(bits[11]),
            Float(bits[12]), Float(bits[13]), Float(bits[14]), Float(bits[15]));
    }

    /// <summary>Reinterprets one independently captured Float32 bit pattern without numeric conversion.</summary>
    /// <param name="bits">The original signed Int32 bit representation.</param>
    /// <returns>The corresponding Float32 value, including signed zero.</returns>
    private static float Float(int bits)
    {
        return BitConverter.Int32BitsToSingle(bits);
    }
}
