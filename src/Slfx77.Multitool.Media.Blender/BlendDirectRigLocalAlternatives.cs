// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Preserves shared stored quaternion components and normalization reciprocals through pose composition.</summary>
/// <remarks>Each partition includes every Float32 outcome within its bounds. Wider domains keep their
/// interval image. Component ranges cover the caller's entire time window.</remarks>
internal static class BlendDirectRigLocalAlternatives
{
    internal const int MaximumCount = 8;

    /// <summary>Prepares the full basis and its complete bounded partition from one shared normalization.</summary>
    /// <remarks>A singleton or wide reciprocal domain reuses the full matrix instead of composing it twice.</remarks>
    internal static IReadOnlyList<BlendMatrixEnvelope> Enclose(IReadOnlyList<B> translation,
        IReadOnlyList<B> rotation, IReadOnlyList<B> scale, out BlendMatrixEnvelope matrix, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (translation.Count != 3 || rotation.Count != 4 || scale.Count != 3)
        {
            throw new NotSupportedException("Direct Blender basis bounds require three, four and three native components.");
        }
        var reciprocal = BlendOrdinaryLocalDestinationArithmetic.NormalizationReciprocal(rotation, out var raw, token);
        matrix = Compose(translation, raw, scale, reciprocal, token);
        var count = StoredValueCount(reciprocal);
        if (count < 2)
        {
            return Array.AsReadOnly(new[] { matrix });
        }
        var matrices = new BlendMatrixEnvelope[count];
        var value = (float)reciprocal.Low;
        for (var index = 0; index < count; index++, value = MathF.BitIncrement(value))
        {
            matrices[index] = Compose(translation, raw, scale, B.Exact(value), token);
        }
        return Array.AsReadOnly(matrices);
    }

    /// <summary>Enumerates stored component and reciprocal outcomes together when the complete cover fits.</summary>
    internal static IReadOnlyList<BlendMatrixEnvelope>? TryPartitionComponent(IReadOnlyList<B> translation,
        IReadOnlyList<B> rotation, IReadOnlyList<B> scale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var counts = rotation.Select(StoredValueCount).ToArray();
        var widest = -1;
        var largestWidth = 0d;
        for (var lane = 0; lane < counts.Length; lane++)
        {
            var width = rotation[lane].High - rotation[lane].Low;
            if (counts[lane] >= 2 && width > largestWidth)
            {
                widest = lane;
                largestWidth = width;
            }
        }
        if (widest < 0)
        {
            return null;
        }
        if (counts.All(count => count > 0) && counts.Aggregate(1, (total, count) => total * count) <= MaximumCount)
        {
            var complete = PartitionComponents(translation, rotation, scale, counts, token);
            if (complete is not null || counts.Count(count => count > 1) == 1)
            {
                return complete;
            }
        }
        var selectedCount = counts[widest];
        Array.Fill(counts, 1);
        counts[widest] = selectedCount;
        return PartitionComponents(translation, rotation, scale, counts, token);
    }

    private static IReadOnlyList<BlendMatrixEnvelope>? PartitionComponents(IReadOnlyList<B> translation,
        IReadOnlyList<B> raw, IReadOnlyList<B> scale, int[] counts, CancellationToken token)
    {
        var matrices = new List<BlendMatrixEnvelope>(MaximumCount);
        var selected = raw.ToArray();
        var combinations = counts.Aggregate(1, (total, count) => total * count);
        for (var combination = 0; combination < combinations; combination++)
        {
            token.ThrowIfCancellationRequested();
            var remaining = combination;
            for (var lane = 0; lane < counts.Length; lane++)
            {
                if (counts[lane] > 1)
                {
                    var value = (float)raw[lane].Low;
                    for (var index = 0; index < remaining % counts[lane]; index++)
                    {
                        value = MathF.BitIncrement(value);
                    }
                    selected[lane] = B.Exact(value);
                    remaining /= counts[lane];
                }
            }
            var reciprocal = BlendOrdinaryLocalDestinationArithmetic.NormalizationReciprocal(selected,
                out var stored, token);
            var count = StoredValueCount(reciprocal);
            if (count == 0 || count > MaximumCount - matrices.Count)
            {
                return null;
            }
            var inverseLength = (float)reciprocal.Low;
            for (var index = 0; index < count; index++, inverseLength = MathF.BitIncrement(inverseLength))
            {
                matrices.Add(Compose(translation, stored, scale, B.Exact(inverseLength), token));
            }
        }
        return matrices.AsReadOnly();
    }

    /// <summary>Counts all representable values in a small stored interval, returning zero for broader domains.</summary>
    private static int StoredValueCount(B range)
    {
        var first = (float)range.Low;
        var last = (float)range.High;
        if (!float.IsFinite(first) || !float.IsFinite(last) ||
            !((double)first).Equals(range.Low) || !((double)last).Equals(range.High))
        {
            return 0;
        }
        for (var count = 1; count <= MaximumCount; count++, first = MathF.BitIncrement(first))
        {
            if (first.Equals(last))
            {
                return count;
            }
        }
        return 0;
    }

    /// <summary>Uses the prepared raw components and common reciprocal without repeating their norm calculation.</summary>
    private static BlendMatrixEnvelope Compose(IReadOnlyList<B> translation, B[] raw, IReadOnlyList<B> scale,
        B reciprocal, CancellationToken token)
    {
        var normalized = BlendOrdinaryLocalDestinationArithmetic.ApplyReciprocal(raw, reciprocal);
        return BlendMatrixEnvelope.FromAffine(
            BlendOrdinaryLocalDestinationArithmetic.EncloseNormalized(translation, normalized, scale, token));
    }
}
