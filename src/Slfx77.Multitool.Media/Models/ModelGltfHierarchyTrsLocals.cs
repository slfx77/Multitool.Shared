// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies ordinary keyed local TRS against its actual unchanged GLB channels, without fitting samples.</summary>
internal static class ModelGltfHierarchyTrsLocals
{
    /// <summary>Encloses all source and target matrices over held points and synchronized original-key spans.</summary>
    internal static SceneHierarchyConversionNode Enclose(SceneNode node, IReadOnlyList<SceneTransformTrack> tracks,
        IReadOnlyList<SceneTransformTrack> written, int? parent, float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (node.LocalTrs is not { } rest)
            throw new NotSupportedException("Ordinary animated hierarchy nodes require their authored TRS rest.");
        var boundaries = new SortedSet<float> { first, last };
        foreach (var times in tracks.Select(static track => track.Times))
        {
            for (var key = Upper(times, first); key < times.Count && times[key] < last; key++)
            {
                token.ThrowIfCancellationRequested();
                boundaries.Add(times[key]);
            }
        }
        var source = new B[16];
        var destination = new B[16];
        var maximum = 0d;
        var initial = true;
        float? previous = null;
        foreach (var boundary in boundaries)
        {
            token.ThrowIfCancellationRequested();
            if (previous is { } start && MathF.BitIncrement(start) <= MathF.BitDecrement(boundary))
                Accumulate(rest, tracks, written, MathF.BitIncrement(start), MathF.BitDecrement(boundary),
                    source, destination, ref maximum, ref initial);
            Accumulate(rest, tracks, written, boundary, boundary, source, destination, ref maximum, ref initial);
            previous = boundary;
        }
        token.ThrowIfCancellationRequested();
        return new SceneHierarchyConversionNode(parent, new SceneAffineMatrixEnvelope(source), maximum,
            [new SceneAffineMatrixEnvelope(destination)], node.WorldComposition);
    }

    /// <summary>Merges one complete stable key branch, charging source and destination arithmetic against one reference.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107", Justification =
        "The bounded accumulator keeps source and destination evidence buffers and publication state explicit; no sampler or ownership context is hidden.")]
    private static void Accumulate(SceneTrs rest, IReadOnlyList<SceneTransformTrack> tracks,
        IReadOnlyList<SceneTransformTrack> written, float first, float last, B[] source, B[] destination,
        ref double maximum, ref bool initial)
    {
        var translation = Vector(Find(tracks, SceneTransformProperty.Translation), rest.Translation, first, last);
        var scale = Vector(Find(tracks, SceneTransformProperty.Scale), rest.Scale, first, last);
        var rotation = Rotation(Find(tracks, SceneTransformProperty.Rotation),
            Find(written, SceneTransformProperty.Rotation), rest.Rotation, first, last);
        var matrix = Matrix(rotation.Reference);
        var sourceRotation = RotationError(rotation.Reference, rotation.SourceError);
        var targetRotation = RotationError(rotation.Reference, rotation.DestinationError);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var value = matrix[lane] * scale.Reference[row];
                var sourceError = ScaleError(matrix[lane], scale.Reference[row], sourceRotation, scale.SourceError[row]);
                var targetError = ScaleError(matrix[lane], scale.Reference[row], targetRotation, scale.DestinationError[row]);
                Merge(lane, value, sourceError, targetError, source, destination, ref maximum, initial);
            }
            Merge(12 + row, translation.Reference[row], translation.SourceError[row],
                translation.DestinationError[row], source, destination, ref maximum, initial);
        }
        source[15] = B.Exact(1);
        destination[15] = B.Exact(1);
        initial = false;
    }

    /// <summary>Combines one exact-scale/rotation product with independently bounded inputs and native matrix arithmetic.</summary>
    private static double ScaleError(B rotation, B scale, double rotationError, double scaleError)
    {
        var error = A.Add(A.Add(A.Multiply(scale.Magnitude(), rotationError),
            A.Multiply(rotation.Magnitude(), scaleError)), A.Multiply(rotationError, scaleError));
        var magnitude = A.Multiply(A.Add(rotation.Magnitude(), rotationError), A.Add(scale.Magnitude(), scaleError));
        // Both source S*R and target S*R execute a four-term matrix dot. Source's following pure-translation
        // product copies these finite lanes exactly (one multiply by one and additions of exact zero).
        for (var operation = 0; operation < 4; operation++) error = A.Add(error, A.Round(A.Add(magnitude, error)));
        return error;
    }

    /// <summary>Bounds polynomial quaternion matrix sensitivity and binary32 construction without normalization assumptions.</summary>
    private static double RotationError(B[] reference, double inputError)
    {
        var magnitude = reference.Max(static value => value.Magnitude());
        var error = A.Multiply(4, A.Add(A.Multiply(2 * magnitude, inputError), A.Multiply(inputError, inputError)));
        var actual = A.Add(magnitude, inputError);
        var value = A.Add(1, A.Multiply(4, A.Multiply(actual, actual)));
        for (var operation = 0; operation < 8; operation++) error = A.Add(error, A.Round(A.Add(value, error)));
        return error;
    }

    /// <summary>Encloses the exact quaternion matrix polynomial in the scene's row-vector convention.</summary>
    private static B[] Matrix(B[] q)
    {
        var x = q[0]; var y = q[1]; var z = q[2]; var w = q[3];
        var one = B.Exact(1); var two = B.Exact(2);
        var result = new B[16];
        result[0] = one - two * (y.Square() + z.Square());
        result[1] = two * (x * y + z * w); result[2] = two * (x * z - y * w);
        result[4] = two * (x * y - z * w); result[5] = one - two * (x.Square() + z.Square());
        result[6] = two * (y * z + x * w); result[8] = two * (x * z + y * w);
        result[9] = two * (y * z - x * w); result[10] = one - two * (x.Square() + y.Square());
        result[15] = one;
        return result;
    }

    /// <summary>Retains a common moving vector reference and separate binary64/source-store and binary32 destination errors.</summary>
    private static (B[] Reference, double[] SourceError, double[] DestinationError) Vector(
        SceneTransformTrack? track, Vector3 rest, float first, float last)
    {
        var values = new B[3]; var sourceErrors = new double[3]; var targetErrors = new double[3];
        if (track is null)
        {
            for (var lane = 0; lane < 3; lane++) values[lane] = B.Exact(rest[lane]);
            return (values, sourceErrors, targetErrors);
        }
        if (track.State == SceneAnimationChannelState.Constant)
        {
            for (var lane = 0; lane < 3; lane++) values[lane] = B.Exact(track.StaticValue![lane]);
            return (values, sourceErrors, targetErrors);
        }
        var upper = Upper(track.Times, first);
        var lower = Math.Max(0, upper - 1);
        if (upper == 0 || upper == track.Times.Count || track.Interpolation == SceneInterpolation.Step)
        {
            for (var lane = 0; lane < 3; lane++) values[lane] = B.Exact(track.Values[lower * 3 + lane]);
            return (values, sourceErrors, targetErrors);
        }
        var amount = Fraction(track.Times[lower], track.Times[upper], first, last);
        var fractionError = A.FractionError(track.Times[lower], track.Times[upper]);
        for (var lane = 0; lane < 3; lane++)
        {
            var a = track.Values[lower * 3 + lane]; var b = track.Values[upper * 3 + lane];
            var magnitude = Math.Max(Math.Abs((double)a), Math.Abs((double)b));
            var difference = (B.Exact(b) - B.Exact(a)).Magnitude();
            values[lane] = B.Exact(a) + (B.Exact(b) - B.Exact(a)) * amount;
            // Exact retained Float32 operands, two binary64 subtractions/division, weighted products/sum,
            // then one Float32 store. 32 binary64 unit roundoffs conservatively cover all intermediate terms.
            var sourceArithmetic = A.Multiply(magnitude, 32d / 9007199254740992);
            sourceErrors[lane] = A.Add(sourceArithmetic, A.Round(A.Add(magnitude, sourceArithmetic)));
            var targetError = A.Multiply(difference, fractionError);
            var sum = A.Add(Math.Abs((double)a), Math.Abs((double)b));
            for (var operation = 0; operation < 8; operation++) targetError = A.Add(targetError, A.Round(A.Add(sum, targetError)));
            targetErrors[lane] = targetError;
        }
        return (values, sourceErrors, targetErrors);
    }

    /// <summary>Handles actual held/key-point execution separately from continuous ordinary rotation spans.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored seconds identify a singleton execution; approximate equality could discard a real interpolation interval.")]
    private static (B[] Reference, double SourceError, double DestinationError) Rotation(
        SceneTransformTrack? track, SceneTransformTrack? written, Quaternion rest, float first, float last)
    {
        if (track is null) return ModelGltfHierarchyTrsRotation.Held(rest, rest, false);
        if (written is null) throw new NotSupportedException("An ordinary source rotation has no emitted channel.");
        var upper = Upper(track.Times, first);
        if (first.Equals(last) || track.State == SceneAnimationChannelState.Constant ||
            track.Interpolation == SceneInterpolation.Step || upper == 0 || upper == track.Times.Count)
            return ModelGltfHierarchyTrsRotation.Held(ReadSample(track, first, false), ReadSample(written, first, true), true);
        var lower = upper - 1;
        var amount = Fraction(track.Times[lower], track.Times[upper], first, last);
        var error = A.FractionError(track.Times[lower], track.Times[upper]);
        return ModelGltfHierarchyTrsRotation.Linear(Read(track.Values, lower), Read(track.Values, upper), amount, error);
    }

    /// <summary>Executes an exactly specified held or singleton-time raw sample, before each consumer's normalization.</summary>
    private static Quaternion ReadSample(SceneTransformTrack track, float seconds, bool destination)
    {
        if (track.State == SceneAnimationChannelState.Constant) return Read(track.StaticValue!, 0);
        var upper = Upper(track.Times, seconds);
        var lower = Math.Max(0, upper - 1);
        var first = Read(track.Values, lower);
        if (track.Interpolation != SceneInterpolation.Linear || track.Times.Count == 1) return first;
        if (upper == 0)
            return destination ? Quaternion.Slerp(first, Read(track.Values, 1), 0) : first;
        if (upper == track.Times.Count)
            return destination ? Quaternion.Slerp(first, first, 0) : first;
        var last = Read(track.Values, upper);
        var amount = destination
            ? (seconds - track.Times[lower]) / (track.Times[upper] - track.Times[lower])
            : (float)(((double)seconds - track.Times[lower]) / ((double)track.Times[upper] - track.Times[lower]));
        return Quaternion.Slerp(first, last, amount);
    }

    /// <summary>Constructs an outward exact-time fraction; no playback-clock conversion is inferred.</summary>
    private static B Fraction(float firstKey, float lastKey, float first, float last)
    {
        var numerator = ModelGltfHierarchyTrsRotation.Hull(first, last) - B.Exact(firstKey);
        return numerator / (B.Exact(lastKey) - B.Exact(firstKey));
    }

    /// <summary>Finds the exact first later key; STEP ownership and endpoint holds match both retained samplers.</summary>
    private static int Upper(IReadOnlyList<float> times, float seconds)
    {
        var lower = 0; var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= seconds) lower = middle + 1;
            else upper = middle;
        }
        return lower;
    }

    /// <summary>Reads one raw retained XYZW key without normalization or sign changes.</summary>
    private static Quaternion Read(IReadOnlyList<float> values, int key) =>
        new(values[key * 4], values[key * 4 + 1], values[key * 4 + 2], values[key * 4 + 3]);

    /// <summary>Finds the unique driven component already checked during phase preparation.</summary>
    private static SceneTransformTrack? Find(IReadOnlyList<SceneTransformTrack> tracks, SceneTransformProperty property) =>
        tracks.FirstOrDefault(track => track.Property == property);

    /// <summary>Publishes one affine lane while preserving moving-reference correlation in its local error.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107", Justification =
        "Separate reference, source error, destination error and output buffers preserve the proof's error domains explicitly.")]
    private static void Merge(int lane, B reference, double sourceError, double targetError, B[] source,
        B[] destination, ref double maximum, bool initial)
    {
        var a = sourceError == 0 ? reference : reference + B.Around(0, sourceError);
        var b = targetError == 0 ? reference : reference + B.Around(0, targetError);
        if (a.Magnitude() > float.MaxValue || b.Magnitude() > float.MaxValue)
            throw new NotSupportedException("An ordinary animated local matrix may leave finite binary32.");
        source[lane] = initial ? a : ModelGltfHierarchyTrsRotation.Hull(Math.Min(source[lane].Low, a.Low), Math.Max(source[lane].High, a.High));
        destination[lane] = initial ? b : ModelGltfHierarchyTrsRotation.Hull(Math.Min(destination[lane].Low, b.Low), Math.Max(destination[lane].High, b.High));
        maximum = Math.Max(maximum, A.Add(sourceError, targetError));
    }
}
