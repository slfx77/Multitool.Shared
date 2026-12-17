// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains actual local matrix images after already-qualified ordinary TRS sampling.</summary>
/// <remarks>
///     Source and destination sampling and normalization remain separate caller responsibilities.
///     Matrix construction reuses the quaternion polynomial/store kernel and diagonal scale products. The
///     source's final pure translation product copies the finite linear lanes and stored translation exactly.
///     Work and storage are constant per local; failed optional images leave the original proof intact.
/// </remarks>
public static class SceneTrsLocalImages
{
    /// <summary>Retains actual written TRS operands beside an unchanged, completely admitted local matrix.</summary>
    /// <param name="original">The existing finite matrix enclosure for this same executed local.</param>
    /// <param name="rotation">Four actual stored quaternion ranges after the destination's sampling and sanitation.</param>
    /// <param name="translation">Three actual stored translation ranges from the same complete window.</param>
    /// <param name="scale">Three actual stored diagonal-scale ranges from the same complete window.</param>
    /// <returns>An immutable enriched envelope, or the identical original when optional evidence is unsupported.</returns>
    /// <exception cref="ArgumentNullException">A required owner or operand collection is null.</exception>
    /// <remarks>
    ///     The caller establishes correspondence with the original local and covers every window branch.
    ///     This factory copies ten operands and retains existing matrix/scale construction losses; it does not
    ///     normalize a quaternion, sample a track, change matrix bounds, or establish source/written correlation.
    ///     Work and storage are O(1). Unsupported shapes, nonfinite domains or arithmetic retain the original.
    /// </remarks>
    public static SceneAffineMatrixEnvelope WithPointEvidence(SceneAffineMatrixEnvelope original,
        IReadOnlyList<B> rotation, IReadOnlyList<B> translation, IReadOnlyList<B> scale)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(rotation);
        ArgumentNullException.ThrowIfNull(translation);
        ArgumentNullException.ThrowIfNull(scale);
        var evidence = SceneTrsPointEvidence.TryCreate(rotation, translation, scale);
        return evidence is null ? original : new SceneAffineMatrixEnvelope(original, evidence);
    }

    /// <summary>Constructs stored local images without recentering them on a common ideal matrix.</summary>
    /// <param name="rotation">Four actual Float32 quaternion component envelopes after normalization, if any.</param>
    /// <param name="translation">Three actual stored translation envelopes.</param>
    /// <param name="scale">Three actual stored diagonal scale envelopes.</param>
    /// <param name="images">Receives sixteen actual matrix lanes or an empty array on failure.</param>
    /// <returns>Whether every declared polynomial and scale schedule has a finite stored image.</returns>
    public static bool TryEnclose(IReadOnlyList<B> rotation, IReadOnlyList<B> translation,
        IReadOnlyList<B> scale, out B[] images)
    {
        images = [];
        if (rotation.Count != 4 || translation.Count != 3 || scale.Count != 3)
        {
            return false;
        }

        try
        {
            var quaternion = new B[4];
            for (var lane = 0; lane < quaternion.Length; lane++)
            {
                quaternion[lane] = Stored(rotation[lane]);
            }

            if (!SceneTrsQuaternionImages.TryRuntimeImages(quaternion, out var matrix))
            {
                return false;
            }

            for (var row = 0; row < 3; row++)
            {
                var factor = Stored(scale[row]);
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    matrix[lane] = SceneTrsQuaternionImages.Store(factor * matrix[lane]);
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

    /// <summary>Refines an admitted source local image while retaining normalization dependencies through matrix construction.</summary>
    /// <param name="original">Sixteen finite source local images already admitted by the original proof.</param>
    /// <param name="raw">Four stored source quaternion images before source normalization.</param>
    /// <param name="translation">Three unchanged stored source translation images.</param>
    /// <param name="scale">Three unchanged stored source scale images.</param>
    /// <param name="token">Cancels the bounded tuple enumeration before a result is returned.</param>
    /// <returns>A complete no-wider source image, or the unchanged original on unsupported arithmetic or tuple counts.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>
    ///     The destination, reference-relative losses and previous branches are not modified. The capped
    ///     enumeration uses constant work and storage per local. No partial intersection is published.
    /// </remarks>
    public static B[] RefineNormalizedSource(B[] original, IReadOnlyList<B> raw,
        IReadOnlyList<B> translation, IReadOnlyList<B> scale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (original.Length != 16 || translation.Count != 3 || scale.Count != 3 ||
            !SceneTrsNormalizedRotationMatrixImages.TryEnclose(raw, out var candidate, token))
        {
            return original;
        }

        try
        {
            for (var row = 0; row < 3; row++)
            {
                var factor = Stored(scale[row]);
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    candidate[lane] = SceneTrsQuaternionImages.Store(factor * candidate[lane]);
                }

                candidate[12 + row] = Stored(translation[row]);
            }

            for (var lane = 0; lane < candidate.Length; lane++)
            {
                var low = Math.Max(original[lane].Low, candidate[lane].Low);
                var high = Math.Min(original[lane].High, candidate[lane].High);
                if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
                {
                    return original;
                }

                candidate[lane] = B.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            return candidate;
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Expands a retained rotation reference by its independently qualified Euclidean runtime error.</summary>
    /// <param name="reference">The unchanged four-component reference enclosure.</param>
    /// <param name="error">Complete nonnegative runtime vector error, hence a bound on every component.</param>
    /// <returns>Conservative actual component envelopes, without another normalization or sample evaluation.</returns>
    public static B[] RotationBox(IReadOnlyList<B> reference, double error)
    {
        var result = new B[reference.Count];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = error.Equals(0d) ? reference[lane] : reference[lane] + B.Around(0, error);
        }

        return result;
    }

    /// <summary>Restricts an already stored operand to the Float32 values inside its established enclosure.</summary>
    /// <param name="value">A finite enclosure known to contain the actual stored operand.</param>
    /// <returns>Inclusive Float32 endpoints with no new arithmetic store or rounding assumption.</returns>
    /// <exception cref="NotSupportedException">The envelope is nonfinite or contains no finite Float32 operand.</exception>
    internal static B Stored(B value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Magnitude() > float.MaxValue)
        {
            throw new NotSupportedException("An animated TRS operand has no finite stored image.");
        }

        var low = (float)value.Low;
        var high = (float)value.High;
        if (low < value.Low)
        {
            low = MathF.BitIncrement(low);
        }

        if (high > value.High)
        {
            high = MathF.BitDecrement(high);
        }

        if (!float.IsFinite(low) || !float.IsFinite(high) || low > high)
        {
            throw new NotSupportedException("An animated TRS envelope contains no stored operand.");
        }

        return B.FromBounds(low, high);
    }
}
