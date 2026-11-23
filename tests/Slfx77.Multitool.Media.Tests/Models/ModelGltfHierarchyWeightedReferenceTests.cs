// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks weighted reference images against retained key motion and independently executed quaternion samples.</summary>
public sealed class ModelGltfHierarchyWeightedReferenceTests
{
    /// <summary>
    ///     Equal and nearby keys remain narrow across broad time windows while independent raw and normalized executions
    ///     stay enclosed.
    /// </summary>
    /// <param name="storedFraction">
    ///     Uses the specialized common-stored-fraction reference instead of the general exact-time
    ///     reference.
    /// </param>
    /// <param name="nearby">Introduces real key motion instead of repeating one rotation.</param>
    /// <param name="antipodal">Retains the opposite authored sign on the final quaternion.</param>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void ReferencesFollowKeyMotionAndContainIndependentSamples(bool storedFraction, bool nearby, bool antipodal)
    {
        var first = Quaternion.Normalize(new Quaternion(-.2f, .4f, -.1f, .85f));
        var last = nearby ? Quaternion.Normalize(first + new Quaternion(1e-4f, -2e-5f, 3e-5f, 0)) : first;
        if (antipodal)
        {
            last = -last;
        }

        Assert.True(MathF.Abs(Quaternion.Dot(first, last)) > 1f - 1e-6f);
        (float First, float Last)[] windows = [(.1f, .9f), (.6f, .9f)];
        foreach (var window in windows)
        {
            B[] reference;
            double sourceError, destinationError;
            if (storedFraction)
            {
                Assert.True(ModelGltfHierarchyWeightedRotation.TryEnclose((0, 1), window,
                    first, last, out reference, out sourceError, out destinationError));
            }
            else
            {
                var result = ModelGltfHierarchyTrsRotation.Linear(first, last,
                    B.FromBounds(window.First, window.Last), A.FractionError(0, 1));
                reference = result.Reference;
                sourceError = result.SourceError;
                destinationError = result.DestinationError;
            }

            // These keys move by less than .001 per component. Repeated keys have no exact-real motion;
            // only the specialized reference retains the actual Float32 complement's rounding variation.
            var widthLimit = storedFraction ? 1e-6 : 1e-12;
            if (nearby)
            {
                widthLimit = .001;
            }

            foreach (var component in reference)
            {
                Assert.InRange(component.High - component.Low, 0, widthLimit);
            }

            for (var sample = 0; sample <= 16; sample++)
            {
                var amount = (float)(window.First + ((double)window.Last - window.First) * sample / 16);
                foreach (var raw in Samples(first, last, amount))
                {
                    Check(NormalizeSource(raw), reference, sourceError);
                    var destination = new AffineTransform(Vector3.One, raw, Vector3.Zero).Rotation;
                    Check(destination, reference, destinationError);
                }
            }
        }
    }

    /// <summary>
    ///     Executes the retained native interpolation and distinct product/FMA schedules with the original authored
    ///     signs.
    /// </summary>
    /// <param name="first">First stored key.</param>
    /// <param name="last">Final stored key before shortest-path sign alignment.</param>
    /// <param name="amount">Actual stored fraction in an admitted weighted branch.</param>
    /// <returns>Three independently rounded raw quaternion results before either normalization policy.</returns>
    private static Quaternion[] Samples(Quaternion first, Quaternion last, float amount)
    {
        var native = Quaternion.Slerp(first, last, amount);
        if (Quaternion.Dot(first, last) < 0)
        {
            last = -last;
        }

        var complement = 1f - amount;
        var separate = new Quaternion(first.X * complement + last.X * amount,
            first.Y * complement + last.Y * amount, first.Z * complement + last.Z * amount,
            first.W * complement + last.W * amount);
        var fused = new Quaternion(MathF.FusedMultiplyAdd(first.X, complement, last.X * amount),
            MathF.FusedMultiplyAdd(first.Y, complement, last.Y * amount),
            MathF.FusedMultiplyAdd(first.Z, complement, last.Z * amount),
            MathF.FusedMultiplyAdd(first.W, complement, last.W * amount));
        return [native, separate, fused];
    }

    /// <summary>Executes the source's ordered binary64 normalization followed by independent Float32 stores.</summary>
    /// <param name="raw">One actual stored interpolation result.</param>
    /// <returns>The stored source quaternion.</returns>
    private static Quaternion NormalizeSource(Quaternion raw)
    {
        var length = Math.Sqrt((double)raw.X * raw.X + (double)raw.Y * raw.Y +
                               (double)raw.Z * raw.Z + (double)raw.W * raw.W);
        return new Quaternion((float)(raw.X / length), (float)(raw.Y / length),
            (float)(raw.Z / length), (float)(raw.W / length));
    }

    /// <summary>
    ///     Checks an actual independently stored sample against the common reference and its complete unchanged scalar
    ///     error.
    /// </summary>
    /// <param name="sample">Actual source or destination quaternion.</param>
    /// <param name="reference">Four admitted normalized reference images.</param>
    /// <param name="error">The corresponding Euclidean deviation bound.</param>
    private static void Check(Quaternion sample, B[] reference, double error)
    {
        float[] lanes = [sample.X, sample.Y, sample.Z, sample.W];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            Assert.InRange(lanes[lane], Math.BitDecrement(reference[lane].Low - error),
                Math.BitIncrement(reference[lane].High + error));
        }
    }
}
