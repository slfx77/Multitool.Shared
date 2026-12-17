// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks qualified Granny 2 local and parent-composed matrices against retained native bits.</summary>
public sealed class SceneGranny2TransformMathTests
{
    private static readonly SceneGranny2Precision[] Precisions =
        [SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53];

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
            AssertMatrixBits(compositeBits, SceneGranny2TransformMath.BuildLocalComposite(local, flags, precision,
                TestContext.Current.CancellationToken));
            AssertMatrixBits(worldBits, SceneGranny2TransformMath.ComposeWorld(local, Matrix4x4.Identity, flags,
                precision, TestContext.Current.CancellationToken));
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
        AssertMatrixBits(compositeBits, SceneGranny2TransformMath.BuildLocalComposite(local, flags, precision,
            TestContext.Current.CancellationToken));
        AssertMatrixBits(worldBits, SceneGranny2TransformMath.ComposeWorld(local, Matrix4x4.Identity, flags,
            precision, TestContext.Current.CancellationToken));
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
        AssertMatrixBits(worldBits, SceneGranny2TransformMath.ComposeWorld(local, parent,
            (SceneGranny2TransformComponents)sourceBits[0], precision, TestContext.Current.CancellationToken));
    }

    /// <summary>Default source frames are invalid even when the selected world flag path could ignore their fields.</summary>
    [Fact]
    public void InvalidFrameIsRejectedBeforeFlagDispatch()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformMath.BuildLocalComposite(default,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformMath.ComposeWorld(default, Matrix4x4.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
    }

    /// <summary>Unknown flag bits and precisions fail admission for both public matrix stages.</summary>
    [Fact]
    public void UnknownPolicyValuesAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.BuildLocalComposite(
            SceneGrannySrt.Identity, (SceneGranny2TransformComponents)8, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.ComposeWorld(
            SceneGrannySrt.Identity, Matrix4x4.Identity, (SceneGranny2TransformComponents)(-1),
            SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.BuildLocalComposite(
            SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, (SceneGranny2Precision)(-1), token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.ComposeWorld(
            SceneGrannySrt.Identity, Matrix4x4.Identity, SceneGranny2TransformComponents.None,
            (SceneGranny2Precision)(-1), token));
    }

    /// <summary>World composition validates every parent lane and its affine border before any flag fast path.</summary>
    [Fact]
    public void InvalidParentIsRejectedBeforeFlagDispatch()
    {
        var nonfinite = Matrix4x4.Identity;
        nonfinite.M41 = float.PositiveInfinity;
        var nonaffine = Matrix4x4.Identity;
        nonaffine.M14 = 1;
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformMath.ComposeWorld(SceneGrannySrt.Identity,
            nonfinite, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformMath.ComposeWorld(SceneGrannySrt.Identity,
            nonaffine, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
    }

    /// <summary>Finite source components cannot publish a matrix when required rotation products overflow.</summary>
    /// <param name="precision">The selected x87 operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonfiniteMatrixOutputIsRejected(SceneGranny2Precision precision)
    {
        var local = new SceneGrannySrt(Vector3.Zero, new Quaternion(float.MaxValue, 0, 0, 1), Matrix4x4.Identity);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArithmeticException>(() => SceneGranny2TransformMath.BuildLocalComposite(local,
            SceneGranny2TransformComponents.Rotation, precision, token));
        Assert.Throws<ArithmeticException>(() => SceneGranny2TransformMath.ComposeWorld(local, Matrix4x4.Identity,
            SceneGranny2TransformComponents.Rotation, precision, token));
    }

    /// <summary>Cancellation prevents both stages from publishing even an identity result.</summary>
    [Fact]
    public void CancellationPreventsMatrixPublication()
    {
        var token = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformMath.BuildLocalComposite(
            SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53, token));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformMath.ComposeWorld(
            SceneGrannySrt.Identity, Matrix4x4.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53, token));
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

    /// <summary>Compares all sixteen row-vector matrix components by exact bits, including signed zeros.</summary>
    /// <param name="expected">The sixteen independent native expected bit patterns.</param>
    /// <param name="actual">The complete matrix returned by the stage under test.</param>
    private static void AssertMatrixBits(int[] expected, Matrix4x4 actual)
    {
        Assert.Equal(expected, new[]
        {
            BitConverter.SingleToInt32Bits(actual.M11), BitConverter.SingleToInt32Bits(actual.M12),
            BitConverter.SingleToInt32Bits(actual.M13), BitConverter.SingleToInt32Bits(actual.M14),
            BitConverter.SingleToInt32Bits(actual.M21), BitConverter.SingleToInt32Bits(actual.M22),
            BitConverter.SingleToInt32Bits(actual.M23), BitConverter.SingleToInt32Bits(actual.M24),
            BitConverter.SingleToInt32Bits(actual.M31), BitConverter.SingleToInt32Bits(actual.M32),
            BitConverter.SingleToInt32Bits(actual.M33), BitConverter.SingleToInt32Bits(actual.M34),
            BitConverter.SingleToInt32Bits(actual.M41), BitConverter.SingleToInt32Bits(actual.M42),
            BitConverter.SingleToInt32Bits(actual.M43), BitConverter.SingleToInt32Bits(actual.M44)
        });
    }
}
