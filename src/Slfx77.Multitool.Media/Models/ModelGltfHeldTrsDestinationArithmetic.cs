// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Arithmetic = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Bounds held factors whose exact stored rotations provably bypass SharpGLTF normalization.</summary>
/// <remarks>
///     The complete rounded length test is enclosed before selecting the retained-quaternion branch. Matrix construction
///     then uses the shared polynomial and diagonal-scale proof, including its association, fusion and gradual-underflow
///     premises. This is constant work over two endpoint values; it neither samples an interior time nor qualifies LINEAR
///     interpolation. Uncertain sanitation returns to the existing proof covering both branches.
/// </remarks>
internal static class ModelGltfHeldTrsDestinationArithmetic
{
    /// <summary>Encloses actual held SRT construction directly, preserving asymmetric and singleton stored images.</summary>
    /// <param name="factor">Exact stored components before the pinned destination's conditional sanitation.</param>
    /// <param name="images">Receives sixteen finite actual ranges, including copied translation and affine constants.</param>
    /// <returns>Whether sanitation retains the raw rotation and every stored scale product is finite.</returns>
    /// <remarks>
    ///     The pinned destination forms Scale * QuaternionMatrix and then assigns translation. A diagonal
    ///     scale leaves exactly one product in each finite linear lane; zero products and additions do not round.
    ///     This does not qualify LINEAR interpolation, hierarchy multiplication or an uncertain normalization branch.
    /// </remarks>
    internal static bool TryImages(SceneTrs factor, out Bound[] images)
    {
        images = [];
        var q = Components(factor.Rotation);
        var norm = SceneQuaternionGeometry.Norm(q);
        if (!(norm.Low >= .5 && norm.High <= 2) || !RetainsRotation(q) ||
            !ModelGltfHeldQuaternionImages.TryImages(q, out var rotation))
        {
            return false;
        }

        try
        {
            for (var row = 0; row < 3; row++)
            {
                if (!float.IsFinite(factor.Scale[row]) || !float.IsFinite(factor.Translation[row]))
                {
                    return false;
                }

                var scale = Bound.Exact(factor.Scale[row]);
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    rotation[lane] = ModelGltfHeldQuaternionImages.Store(scale * rotation[lane]);
                }

                rotation[12 + row] = Bound.Exact(factor.Translation[row]);
            }

            images = rotation;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Bounds both possible held endpoints against their independently normalized ideal factor matrices.</summary>
    /// <param name="first">Exact first retained factor.</param>
    /// <param name="last">Exact last retained factor.</param>
    /// <param name="errors">Receives sixteen complete component bounds only when both branch proofs pass.</param>
    /// <returns>Whether no endpoint can execute conditional normalization under the declared runtime premises.</returns>
    /// <exception cref="NotSupportedException">A matrix operation can leave the admitted finite arithmetic domain.</exception>
    internal static bool TryErrors(SceneTrs first, SceneTrs last, out double[] errors)
    {
        errors = [];
        if (!TryFactor(first, out var a) || !TryFactor(last, out var b))
        {
            return false;
        }

        for (var lane = 0; lane < a.Length; lane++)
        {
            a[lane] = Math.Max(a[lane], b[lane]);
        }

        errors = a;
        return true;
    }

    /// <summary>Separates the exact raw-amplitude difference from actual matrix arithmetic for one retained factor.</summary>
    /// <param name="factor">Stored finite TRS value, before sanitation.</param>
    /// <param name="errors">Receives per-lane errors; affine constants and copied translation remain exact.</param>
    /// <returns>Whether the retained rotation branch is proven for this endpoint.</returns>
    private static bool TryFactor(SceneTrs factor, out double[] errors)
    {
        errors = [];
        var q = Components(factor.Rotation);
        var norm = SceneQuaternionGeometry.Norm(q);
        if (!(norm.Low >= .5 && norm.High <= 2) || !RetainsRotation(q))
        {
            return false;
        }

        var normalized = new Bound[4];
        SceneQuaternionGeometry.Normalize(q, normalized);
        var raw = ModelGltfTrsMatrixArithmetic.Matrix(q);
        var ideal = ModelGltfTrsMatrixArithmetic.Matrix(normalized);
        var rotationErrors = ModelGltfTrsMatrixArithmetic.RotationErrors(q, 0, norm.High);
        var result = new double[16];
        for (var row = 0; row < 3; row++)
        {
            var scale = Bound.Exact(factor.Scale[row]);
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var amplitude = Arithmetic.Multiply(scale.Magnitude(), (raw[lane] - ideal[lane]).Magnitude());
                var runtime = ModelGltfTrsMatrixArithmetic.ScaleError(raw[lane], scale, rotationErrors[lane], 0);
                result[lane] = Arithmetic.Add(amplitude, runtime);
            }
        }

        errors = result;
        return true;
    }

    /// <summary>Encloses every rounded operation in the pinned 0.00769 Float32 length-tolerance decision.</summary>
    /// <param name="q">Exact finite stored components with a previously proven normal-length domain.</param>
    /// <returns>Whether the rounded absolute length difference is certainly at or below the library threshold.</returns>
    private static bool RetainsRotation(Bound[] q)
    {
        var squared = Bound.Exact(0);
        for (var lane = 0; lane < 4; lane++)
        {
            squared += q[lane].Square();
        }

        // Four products and any three-addition reduction, including fused schedules, have this common
        // nonnegative sum bound. The complete sum and square root remain normal on the admitted [0.5, 2]
        // domain; individual products retain the common gradual-underflow allowance.
        double dotError = 0;
        for (var operation = 0; operation < 7; operation++)
        {
            dotError = Arithmetic.Add(dotError, Arithmetic.Round(Arithmetic.Add(squared.High, dotError)));
        }

        var length = (squared + Bound.Around(0, dotError)).Sqrt();
        var roundedLength = length + Bound.Around(0, Arithmetic.Round(length.Magnitude()));
        var difference = roundedLength - Bound.Exact(1);
        var roundedDifference = difference + Bound.Around(0, Arithmetic.Round(difference.Magnitude()));
        return roundedDifference.Magnitude() <= .00769f;
    }

    /// <summary>Retains all four raw Float32 quaternion components as exact binary64 constants.</summary>
    /// <param name="rotation">The original stored quaternion; signs and amplitude are not changed.</param>
    /// <returns>Four exact component intervals in XYZW order.</returns>
    private static Bound[] Components(Quaternion rotation)
    {
        return [Bound.Exact(rotation.X), Bound.Exact(rotation.Y), Bound.Exact(rotation.Z), Bound.Exact(rotation.W)];
    }
}
