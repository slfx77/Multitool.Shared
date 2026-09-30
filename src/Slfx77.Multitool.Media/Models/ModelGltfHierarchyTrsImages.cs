// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains actual local matrix images after already-qualified ordinary TRS sampling.</summary>
/// <remarks>Source and destination sampling and normalization remain separate caller responsibilities.
/// Matrix construction reuses the quaternion polynomial/store kernel and diagonal scale products. The
/// source's final pure translation product copies the finite linear lanes and stored translation exactly.
/// Work and storage are constant per local; failed optional images leave the original proof intact.</remarks>
internal static class ModelGltfHierarchyTrsImages
{
    /// <summary>Constructs stored local images without recentering them on a common ideal matrix.</summary>
    /// <param name="rotation">Four actual Float32 quaternion component envelopes after normalization, if any.</param>
    /// <param name="translation">Three actual stored translation envelopes.</param>
    /// <param name="scale">Three actual stored diagonal scale envelopes.</param>
    /// <param name="images">Receives sixteen actual matrix lanes or an empty array on failure.</param>
    /// <returns>Whether every declared polynomial and scale schedule has a finite stored image.</returns>
    internal static bool TryEnclose(IReadOnlyList<B> rotation, IReadOnlyList<B> translation,
        IReadOnlyList<B> scale, out B[] images)
    {
        images = [];
        if (rotation.Count != 4 || translation.Count != 3 || scale.Count != 3) return false;
        try
        {
            var quaternion = new B[4];
            for (var lane = 0; lane < quaternion.Length; lane++) quaternion[lane] = Stored(rotation[lane]);
            if (!ModelGltfHeldQuaternionImages.TryRuntimeImages(quaternion, out var matrix)) return false;
            for (var row = 0; row < 3; row++)
            {
                var factor = Stored(scale[row]);
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    matrix[lane] = ModelGltfHeldQuaternionImages.Store(factor * matrix[lane]);
                }
                matrix[12 + row] = Stored(translation[row]);
            }
            images = matrix;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Expands a retained rotation reference by its independently qualified Euclidean runtime error.</summary>
    /// <param name="reference">The unchanged four-component reference enclosure.</param>
    /// <param name="error">Complete nonnegative runtime vector error, hence a bound on every component.</param>
    /// <returns>Conservative actual component envelopes, without another normalization or sample evaluation.</returns>
    internal static B[] RotationBox(IReadOnlyList<B> reference, double error)
    {
        var result = new B[reference.Count];
        for (var lane = 0; lane < result.Length; lane++)
            result[lane] = error.Equals(0d) ? reference[lane] : reference[lane] + B.Around(0, error);
        return result;
    }

    /// <summary>Restricts an already stored operand to the Float32 values inside its established enclosure.</summary>
    /// <param name="value">A finite enclosure known to contain the actual stored operand.</param>
    /// <returns>Inclusive Float32 endpoints with no new arithmetic store or rounding assumption.</returns>
    /// <exception cref="NotSupportedException">The envelope is nonfinite or contains no finite Float32 operand.</exception>
    private static B Stored(B value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Magnitude() > float.MaxValue)
            throw new NotSupportedException("An animated TRS operand has no finite stored image.");
        var low = (float)value.Low;
        var high = (float)value.High;
        if (low < value.Low) low = MathF.BitIncrement(low);
        if (high > value.High) high = MathF.BitDecrement(high);
        if (!float.IsFinite(low) || !float.IsFinite(high) || low > high)
            throw new NotSupportedException("An animated TRS envelope contains no stored operand.");
        return B.FromBounds(low, high);
    }
}
