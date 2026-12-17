// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Combines shared source channel kernels into complete local matrix ranges without destination execution.</summary>
internal static class SceneOrdinaryTrsLocalBounds
{
    /// <summary>Splits at original keys and encloses each held point and complete stable interpolation branch.</summary>
    internal static SceneAffineMatrixEnvelope Enclose(SceneTrs rest, IReadOnlyList<SceneTransformTrack> tracks,
        float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var boundaries = new SortedSet<float> { first, last };
        foreach (var times in tracks.Select(static track => track.Times))
        {
            for (var key = SceneTrsSourceChannels.Upper(times, first); key < times.Count && times[key] < last; key++)
            {
                token.ThrowIfCancellationRequested();
                boundaries.Add(times[key]);
            }
        }

        var result = new B[16];
        var initial = true;
        float? previous = null;
        foreach (var boundary in boundaries)
        {
            token.ThrowIfCancellationRequested();
            if (previous is { } start && MathF.BitIncrement(start) <= MathF.BitDecrement(boundary))
            {
                Accumulate(rest, tracks, MathF.BitIncrement(start), MathF.BitDecrement(boundary), result, ref initial,
                    token);
            }

            Accumulate(rest, tracks, boundary, boundary, result, ref initial, token);
            previous = boundary;
        }

        token.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(result);
    }

    /// <summary>Merges source sampling, normalization and local construction evidence for one stable branch atomically.</summary>
    private static void Accumulate(SceneTrs rest, IReadOnlyList<SceneTransformTrack> tracks, float first, float last,
        B[] result, ref bool initial, CancellationToken token)
    {
        var translation = SceneTrsSourceChannels.Vector(Find(tracks, SceneTransformProperty.Translation),
            rest.Translation, first, last, true);
        var scale = SceneTrsSourceChannels.Vector(Find(tracks, SceneTransformProperty.Scale), rest.Scale, first, last,
            true);
        var rotation =
            SceneTrsSourceChannels.Rotation(Find(tracks, SceneTransformProperty.Rotation), rest.Rotation, first, last);
        var matrix = SceneTrsMatrixArithmetic.Matrix(rotation.Reference);
        var errors =
            SceneTrsMatrixArithmetic.RotationErrors(rotation.Reference, rotation.Error, rotation.ReferenceNorm);
        var quaternion = rotation.Images ?? SceneTrsLocalImages.RotationBox(rotation.Reference, rotation.Error);
        var hasImage = SceneTrsLocalImages.TryEnclose(quaternion, translation.Images, scale.Images, out var images);
        if (hasImage && rotation.Raw.Length == 4)
        {
            images = SceneTrsLocalImages.RefineNormalizedSource(images, rotation.Raw, translation.Images, scale.Images,
                token);
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var value = matrix[lane] * scale.Reference[row];
                var error = SceneTrsMatrixArithmetic.ScaleError(matrix[lane], scale.Reference[row], errors[lane],
                    scale.Errors[row]);
                Merge(lane, value, error, result, initial, hasImage ? images[lane] : null);
            }

            Merge(12 + row, translation.Reference[row], translation.Errors[row], result, initial,
                hasImage ? images[12 + row] : null);
        }

        result[15] = B.Exact(1);
        initial = false;
    }

    /// <summary>Admits the original finite source envelope before intersecting independently proved stored images.</summary>
    private static void Merge(int lane, B reference, double error, B[] result, bool initial, B? image)
    {
        var value = error == 0 ? reference : reference + B.Around(0, error);
        if (value.Magnitude() > float.MaxValue)
        {
            throw new NotSupportedException("An ordinary animated source local matrix may leave finite binary32.");
        }

        if (image is { } candidate)
        {
            value = SceneTrsSourceChannels.Intersect(value, candidate);
        }

        result[lane] = initial
            ? value
            : B.FromBounds(Math.Min(result[lane].Low, value.Low), Math.Max(result[lane].High, value.High));
    }

    /// <summary>Finds the unique selected component admitted by the immutable source owner.</summary>
    private static SceneTransformTrack? Find(IReadOnlyList<SceneTransformTrack> tracks, SceneTransformProperty property)
    {
        return tracks.FirstOrDefault(track => track.Property == property);
    }
}
