// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Discriminates ordinary matrix admission using actual validator failures and independent simple transforms.</summary>
public sealed class ModelGltfMatrixAdmissionTests
{
    /// <summary>The retained Khronos 2.0.0-dev.3.10 report rejects these five PSP matrices that SharpGLTF accepts.</summary>
    /// <param name="probeIndex">The original node index in matrices_probe.gltf and matrices_validator.json.</param>
    [Theory]
    [InlineData(21)]
    [InlineData(22)]
    [InlineData(226)]
    [InlineData(464)]
    [InlineData(465)]
    public void ValidatorRejectedPspMatricesRequireLowering(int probeIndex)
    {
        var matrix = PspMatrix(probeIndex);
        Assert.True(Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform));
        Assert.False(ModelGltfMatrixAdmission.IsValid(matrix));
        Assert.True(ModelGltfAffineLowering.RequiresLowering(new SceneNode("PSP", matrix)));
    }

    /// <summary>Identity, reflections, principal half turns and oblique rotations remain ordinary matrix nodes.</summary>
    /// <param name="variant">Selects an ordinary transform, including both quaternion extraction branches.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void OrdinaryTrsAndReflectionsRemainAdmitted(int variant)
    {
        var matrix = variant switch
        {
            0 => Matrix4x4.Identity,
            1 => Matrix4x4.CreateScale(-2, 3, 4),
            2 => Matrix4x4.CreateScale(2, -3, -4),
            3 => Matrix4x4.CreateScale(-2, 3, -4),
            4 => Matrix4x4.CreateScale(-2, -3, 4),
            5 => Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateFromYawPitchRoll(0.6f, -0.3f, 0.8f),
            _ => Matrix4x4.CreateScale(-2, 3, 4) * Matrix4x4.CreateFromYawPitchRoll(0.6f, -0.3f, 0.8f)
        };
        Assert.True(ModelGltfMatrixAdmission.IsValid(matrix));
        Assert.False(ModelGltfAffineLowering.RequiresLowering(new SceneNode("TRS matrix", matrix)));
    }

    /// <summary>A small one-axis shear on either side of the validator's 5e-5 reconstruction threshold changes admission.</summary>
    /// <param name="shear">A source off-diagonal component whose reconstruction residual is approximately half its size.</param>
    /// <param name="admitted">The expected side of the fixed validator threshold; no fitted tolerance is used.</param>
    [Theory]
    [InlineData(0.000099f, true)]
    [InlineData(0.000101f, false)]
    public void SmallShearStraddlesTheFixedValidatorThreshold(float shear, bool admitted)
    {
        var matrix = Matrix4x4.Identity;
        matrix.M12 = shear;
        Assert.True(Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform));
        Assert.Equal(admitted, ModelGltfMatrixAdmission.IsValid(matrix));
    }

    /// <summary>Adjacent float32 inputs at the boundary retain the independently measured validator decisions.</summary>
    /// <param name="shearBits">Exact source bits probed with Khronos glTF-Validator 2.0.0-dev.3.10.</param>
    /// <param name="admitted">The executable's decision, rather than a second implementation of the norm formula.</param>
    [Theory]
    [InlineData(0x38D1B717, true)]
    [InlineData(0x38D1B718, false)]
    public void AdjacentFloat32ShearsMatchTheIndependentValidator(int shearBits, bool admitted)
    {
        var matrix = Matrix4x4.Identity;
        matrix.M12 = BitConverter.Int32BitsToSingle(shearBits);
        Assert.True(Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform));
        Assert.Equal(admitted, ModelGltfMatrixAdmission.IsValid(matrix));
    }

    /// <summary>A large translation dominates the validator norms but cannot bypass SharpGLTF's shear admission.</summary>
    [Fact]
    public void LargeTranslationRetainsBothAdmissionRules()
    {
        var matrix = Matrix4x4.CreateTranslation(1e20f, -1e20f, 1e20f);
        Assert.True(ModelGltfMatrixAdmission.IsValid(matrix));
        matrix.M12 = 0.000101f;
        Assert.True(ModelGltfMatrixAdmission.IsValid(matrix));
        matrix.M12 = 0.35f;
        Assert.False(Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform));
        Assert.False(ModelGltfMatrixAdmission.IsValid(matrix));
    }

    /// <summary>Zero scale and dependent axes are rejected rather than repaired into an invented invertible matrix.</summary>
    [Fact]
    public void SingularMatricesRequireLoweringOrAnExplicitFailure()
    {
        var zeroScale = Matrix4x4.CreateScale(1, 0, 1);
        var dependent = Matrix4x4.Identity;
        dependent.M21 = 1;
        dependent.M22 = 0;
        Assert.False(ModelGltfMatrixAdmission.IsValid(zeroScale));
        Assert.False(ModelGltfMatrixAdmission.IsValid(dependent));
        Assert.True(ModelGltfAffineLowering.RequiresLowering(new SceneNode("zero scale", zeroScale)));
    }

    /// <summary>Nonfinite linear or translation components cannot become standard matrix fields.</summary>
    /// <param name="value">The nonfinite source component.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteMatricesAreRejected(float value)
    {
        var linear = Matrix4x4.Identity;
        linear.M11 = value;
        var translation = Matrix4x4.Identity;
        translation.M41 = value;
        Assert.False(ModelGltfMatrixAdmission.IsValid(linear));
        Assert.False(ModelGltfMatrixAdmission.IsValid(translation));
    }

    /// <summary>Even a small projective component is not rounded away to an affine matrix.</summary>
    [Fact]
    public void ProjectiveComponentsAreNotSnapped()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M14 = float.Epsilon;
        Assert.False(ModelGltfMatrixAdmission.IsValid(matrix));
    }

    /// <summary>
    ///     Exact float32 inputs retained from BMT's psp-zone-export-20261027/census/out/matrices_probe.gltf. The companion
    ///     matrices_validator.json reports NODE_MATRIX_NON_TRS for nodes 21, 22, 226, 464 and 465. The expected decisions
    ///     come from that executable report, not another implementation of this admission formula.
    /// </summary>
    internal static Matrix4x4 PspMatrix(int probeIndex)
    {
        return probeIndex switch
        {
            21 => new Matrix4x4(
                1.4718835f, -1.8325897e-16f, 1.0526878f, 0,
                -2.6881385e-17f, 1.0174121f, -2.241543e-16f, 0,
                -0.63561565f, -1.2399617e-16f, 0.70589656f, 0,
                -0.015660882f, -0.029465783f, -0.060955804f, 1),
            22 => new Matrix4x4(
                1.1765035f, -1.5818489e-16f, 0.8414325f, 0,
                -2.2210655e-17f, 0.84063333f, -1.47157e-16f, 0,
                -0.60850805f, 5.1261187e-17f, 0.6757916f, 0,
                0, 0, 0, 1),
            226 => new Matrix4x4(
                1.1765035f, -3.0611804e-17f, 0.8414325f, 0,
                1.373165e-17f, 0.84063333f, 5.831439e-17f, 0,
                -0.60850805f, -7.2032185e-17f, 0.6757916f, 0,
                0, 0, 0, 1),
            464 => new Matrix4x4(
                1.4718835f, 8.678268e-18f, 1.0526878f, 0,
                -1.4224525e-18f, 1.0174121f, -3.075697e-18f, 0,
                -0.63561565f, -1.6333053e-19f, 0.70589656f, 0,
                -0.015660882f, -0.029465783f, -0.060955804f, 1),
            465 => new Matrix4x4(
                1.1765035f, 4.0234636e-18f, 0.8414325f, 0,
                -6.8653737e-19f, 0.84063333f, -5.5526637e-18f, 0,
                -0.60850805f, 3.4105664e-18f, 0.6757916f, 0,
                0, 0, 0, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(probeIndex))
        };
    }
}
