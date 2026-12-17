// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models;

/// <summary>Checks retained nonunit SRT behavior and the qualified runtime's independently captured geometry matrices.</summary>
public sealed class SceneGrannySrtTests
{
    /// <summary>Raw amplitude, signed zero, singular scale and shear survive construction unchanged.</summary>
    [Fact]
    public void SourceFrameRetainsRawComponents()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var rotation = new Quaternion(-2, 3, negativeZero, .5f);
        var scale = Matrix4x4.Identity;
        scale.M11 = 0;
        scale.M12 = -.25f;
        var frame = new SceneGrannySrt(new Vector3(1, 2, 3), rotation, scale);
        Assert.Equal(rotation, frame.Rotation);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(frame.Rotation.Z));
        Assert.Equal(scale, frame.ScaleShear);
        Assert.Equal(new Vector3(1, 2, 3), frame.Translation);
    }

    /// <summary>
    ///     The native polynomial step preserves zero and changes amplitude/sign instead of projecting to a unit
    ///     quaternion.
    /// </summary>
    /// <param name="input">The raw scalar quaternion component.</param>
    /// <param name="expected">Its independently evaluated native polynomial result.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(.5f, .6875f)]
    [InlineData(2, -1)]
    public void FastStepPreservesNonunitSemantics(float input, float expected)
    {
        Assert.Equal(new Quaternion(0, 0, 0, expected),
            SceneGrannySrtMath.NormalizeCurveRotation(new Quaternion(0, 0, 0, input)));
    }

    /// <summary>Even identity mapping retains the native transpose correction when the composed quaternion is nonunit.</summary>
    [Fact]
    public void CompositionRetainsScaleCorrection()
    {
        var source = new SceneGrannySrt(new Vector3(1, 2, 3), new Quaternion(0, 0, .5f, .5f), Matrix4x4.Identity);
        var composed = SceneGrannySrtMath.Compose(source, SceneGrannySrt.Identity);
        Assert.Equal(new Quaternion(0, 0, .625f, .625f), composed.Rotation);
        Assert.Equal(Matrix4x4.CreateScale(.658203125f, .658203125f, 1), composed.ScaleShear);
        Assert.Equal(source.Translation, composed.Translation);
        Assert.Equal(Matrix4x4.Identity, source.ScaleShear);
        var directUnit = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(source.Rotation));
        var actual = SceneGrannySrtMath.ToLocalMatrix(composed);
        Assert.True(MathF.Abs(actual.M12 - directUnit.M12) > .1f);
    }

    /// <summary>Mapping position uses the complete signed scale/shear and applies the mapping translation afterward.</summary>
    [Fact]
    public void MappingPositionUsesCompleteScaleShear()
    {
        var scale = Matrix4x4.CreateScale(2, 3, 4);
        scale.M12 = .25f;
        var source = new SceneGrannySrt(new Vector3(1, 2, 3), Quaternion.Identity, Matrix4x4.Identity);
        var mapping = new SceneGrannySrt(new Vector3(10, 20, 30), Quaternion.Identity, scale);
        var composed = SceneGrannySrtMath.Compose(source, mapping);
        Assert.Equal(new Vector3(12, 26.25f, 42), composed.Translation);
        Assert.Equal(scale, composed.ScaleShear);
        Assert.Equal(scale, SceneGrannySrtMath.ToLocalMatrix(composed) with { Translation = Vector3.Zero });
    }

    /// <summary>Equal raw bind frames still produce the nonidentity mapping induced by unnormalized source arithmetic.</summary>
    [Fact]
    public void EqualNonunitBindFramesDoNotBecomeIdentityMapping()
    {
        var frame = new SceneGrannySrt(new Vector3(1, 2, 3), new Quaternion(0, 0, .5f, .5f), Matrix4x4.Identity);
        var mapping = SceneGrannySrtMath.CreateMapping(frame, frame);
        Assert.Equal(new Quaternion(0, 0, 0, .5f), mapping.Rotation);
        Assert.Equal(new Vector3(.75f, 1.5f, 0), mapping.Translation);
        Assert.Equal(Matrix4x4.CreateScale(.25f, .25f, 1), mapping.ScaleShear);
    }

    /// <summary>An exactly singular scale uses the qualified source's copy fallback instead of a guessed inverse.</summary>
    [Fact]
    public void SingularBindScaleRetainsSourceFallback()
    {
        var frame = new SceneGrannySrt(Vector3.Zero, Quaternion.Identity, Matrix4x4.CreateScale(0, 2, 3));
        var mapping = SceneGrannySrtMath.CreateMapping(frame, frame);
        Assert.Equal(Quaternion.Identity, mapping.Rotation);
        Assert.Equal(Vector3.Zero, mapping.Translation);
        Assert.Equal(Matrix4x4.CreateScale(0, 4, 9), mapping.ScaleShear);
    }

    /// <summary>The affine hierarchy composes geometry and translation without reconstructing a quaternion from the parent.</summary>
    [Fact]
    public void ParentCompositionRetainsAffineGeometry()
    {
        var local = Matrix4x4.CreateScale(2, 3, -4);
        local.Translation = new Vector3(1, 2, 3);
        var parent = Matrix4x4.Identity;
        parent.M12 = 2;
        parent.M31 = 3;
        parent.Translation = new Vector3(10, 20, 30);
        Assert.Equal(local * parent, SceneGrannySrtMath.ComposeWorld(local, parent));
    }

    /// <summary>Invalid input and overflowing native stores fail explicitly without changing their value inputs.</summary>
    [Fact]
    public void InvalidAndOverflowingFramesAreNotRepaired()
    {
        Assert.Throws<ArgumentException>(() => SceneGrannySrtMath.ToLocalMatrix(default));
        Assert.Throws<ArgumentException>("translation", () => new SceneGrannySrt(new Vector3(float.NaN, 0, 0),
            Quaternion.Identity, Matrix4x4.Identity));
        Assert.Throws<ArgumentException>("rotation", () => new SceneGrannySrt(Vector3.Zero,
            new Quaternion(float.NaN, 0, 0, 1), Matrix4x4.Identity));
        Assert.Throws<ArgumentException>("scaleShear", () => new SceneGrannySrt(Vector3.Zero,
            Quaternion.Identity, Matrix4x4.CreateTranslation(1, 0, 0)));
        var source = new SceneGrannySrt(Vector3.Zero, new Quaternion(float.MaxValue, 0, 0, 1), Matrix4x4.Identity);
        Assert.Throws<ArithmeticException>(() => SceneGrannySrtMath.ToLocalMatrix(source));
        Assert.Equal(float.MaxValue, source.Rotation.X);
    }

    /// <summary>
    ///     Checks actual full matrices from the qualified runtime, without treating its derived decomposition as
    ///     geometry.
    /// </summary>
    [Fact(Explicit = true)]
    public void QualifiedNativeLocalFramesReproduceCapturedWorldGeometry()
    {
        var directory = Environment.GetEnvironmentVariable("MULTITOOL_GRANNY1_ORACLE_EVIDENCE")
                        ?? throw new InvalidOperationException(
                            "Set MULTITOOL_GRANNY1_ORACLE_EVIDENCE to the retained Granny1Abi20260929 evidence directory.");
        var bytes = File.ReadAllBytes(Path.Combine(directory, "rt-world-corrected.json"));
        Assert.Equal("610af1a4c609559b8f0390213b545c876f84fd0577ca1df40c42d758f4559ee0",
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var document = JsonDocument.Parse(bytes);
        var count = 0;
        foreach (var fixture in document.RootElement.EnumerateArray())
        {
            Assert.Equal("d1b4b5912c7e32d354157a0d510a6af0728e7e3e7665bd637e5387d884c9f4dc",
                fixture.GetProperty("runtimeSha256").GetString());
            var samples = fixture.GetProperty("samples").EnumerateArray().ToArray();
            foreach (var local in samples.Where(static sample => sample.GetProperty("Local").GetBoolean()))
            {
                TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
                Assert.Equal(0x9001f, local.GetProperty("FloatingControl").GetInt32());
                var world = Assert.Single(samples, sample => !sample.GetProperty("Local").GetBoolean() &&
                                                             sample.GetProperty("Bone").GetInt32() ==
                                                             local.GetProperty("Bone").GetInt32() &&
                                                             sample.GetProperty("Time").GetRawText() ==
                                                             local.GetProperty("Time").GetRawText());
                var position = Values(local, "Position");
                var rotation = Values(local, "Orientation");
                var scale = Values(local, "ScaleShear");
                var frame = new SceneGrannySrt(new Vector3(position),
                    new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3]),
                    new Matrix4x4(scale[0], scale[1], scale[2], 0, scale[3], scale[4], scale[5], 0,
                        scale[6], scale[7], scale[8], 0, 0, 0, 0, 1));
                var matrix = SceneGrannySrtMath.ToLocalMatrix(frame);
                Assert.Equal(Values(world, "FullMatrix").Select(BitConverter.SingleToInt32Bits),
                    new[]
                        {
                            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31,
                            matrix.M32, matrix.M33
                        }
                        .Select(BitConverter.SingleToInt32Bits));
                Assert.Equal(new Vector3(Values(world, "Position")), matrix.Translation);
                count++;
            }
        }

        Assert.Equal(24, count);
    }

    /// <summary>Reads the retained Float32 values from a named independent native-capture field.</summary>
    /// <param name="sample">One recorded source or geometry sample.</param>
    /// <param name="property">The exact numeric field, whose values are already qualified by the capture hash.</param>
    /// <returns>An independent array of the original Float32 lane values.</returns>
    private static float[] Values(JsonElement sample, string property)
    {
        return sample.GetProperty(property)
            .EnumerateArray().Select(static value => value.GetSingle()).ToArray();
    }
}
