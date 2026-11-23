// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks the reusable raw-runtime proof against actual .NET SLERP without changing ordinary conversion tests.</summary>
public sealed class SceneQuaternionRuntimeChordTests
{
    /// <summary>Varying, near-coincident, opposite-sign and nonunit endpoints retain the certified raw chord error.</summary>
    /// <param name="angle">Last endpoint rotation angle, in radians.</param>
    /// <param name="magnitude">Authored last quaternion magnitude, not silently normalized.</param>
    /// <param name="negate">Whether the authored last quaternion has the equivalent opposite sign.</param>
    [Theory]
    [InlineData(.0001f, 1f, false)]
    [InlineData(.9f, 1f, false)]
    [InlineData(2.8f, 1f, true)]
    [InlineData(.2f, 1.5f, false)]
    public void ActualRawSlerpIsInsideContinuousChordBound(float angle, float magnitude, bool negate)
    {
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.15f);
        var last = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle) * magnitude;
        if (negate)
        {
            last = -last;
        }

        var original = last;
        var bound = SceneQuaternionComponentConversion.RawRuntimeChordError(first, last);
        var aligned = Quaternion.Dot(first, last) < 0 ? -last : last;
        Assert.True(double.IsFinite(bound) && bound > 0);
        for (var index = 0; index <= 128; index++)
        {
            var parameter = index / 128d;
            var actual = Quaternion.Slerp(first, last, (float)parameter);
            double squared = 0;
            for (var lane = 0; lane < 4; lane++)
            {
                var reference = (1 - parameter) * first[lane] + parameter * aligned[lane];
                var error = actual[lane] - reference;
                squared += error * error;
            }

            Assert.InRange(Math.Sqrt(squared), 0, bound);
        }

        Assert.Equal(original, last);
    }

    /// <summary>Invalid or unqualified amplitudes fail explicitly before returning a numerical certificate.</summary>
    [Fact]
    public void InvalidRuntimeDomainIsNotNormalizedIntoAdmission()
    {
        Assert.Throws<ArgumentException>(() =>
            SceneQuaternionComponentConversion.RawRuntimeChordError(default, Quaternion.Identity));
        Assert.Throws<ArgumentException>(() =>
            SceneQuaternionComponentConversion.RawRuntimeChordError(new Quaternion(float.NaN, 0, 0, 1),
                Quaternion.Identity));
        Assert.Throws<NotSupportedException>(() =>
            SceneQuaternionComponentConversion.RawRuntimeChordError(Quaternion.Identity, Quaternion.Identity * 3));
    }
}
