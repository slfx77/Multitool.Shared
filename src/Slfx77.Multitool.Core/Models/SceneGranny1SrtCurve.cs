// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains and evaluates one qualified Granny 1.2b default-animation SRT source without matrix key baking.</summary>
/// <remarks>
/// The PC default-animation caller stores time as Float32 before sampling. Present partial tracks start from identity
/// components; absent tracks are omitted by the reader rather than represented by this type. Source controls and the
/// original bind frame remain immutable. The raw numeric sampler, quaternion stages, rest mapping and complete affine
/// arithmetic are shared implementations. This contract does not qualify rebased animation, native layer blending,
/// other runtime revisions, or every x87 exponent/subnormal case. Public matrices use the scene's row-vector convention.
/// </remarks>
public sealed class SceneGranny1SrtCurve
{
    /// <summary>Retains original controls and prepares the default animation mapping from the unchanged target bind frame.</summary>
    /// <param name="bindFrame">The original finite, unnormalized target bind frame in Shared row-vector convention.</param>
    /// <param name="translation">Optional three-component source positions; absence supplies zero.</param>
    /// <param name="rotation">Optional four-component raw XYZW controls; absence supplies identity without a curve step.</param>
    /// <param name="scaleRows">Optional three width-three curves sharing degree and exact knots, one per scale/shear row.</param>
    /// <param name="cancellationToken">Cancels bounded row/domain validation and publication.</param>
    /// <exception cref="ArgumentException">The bind frame, source widths, scale domains or all-absent track are invalid.</exception>
    /// <exception cref="ArithmeticException">The bind mapping cannot retain finite native intermediate results.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled.</exception>
    /// <remarks>Preparation is O(scale control count) time and O(1) auxiliary ownership; existing immutable curves are shared.</remarks>
    public SceneGranny1SrtCurve(SceneGrannySrt bindFrame, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IEnumerable<SceneGrannyCurve>? scaleRows = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SceneGrannySrt.Validate(bindFrame, nameof(bindFrame));
        if (translation is not null && translation.ComponentCount != 3)
            throw new ArgumentException("A Granny position curve requires three components.", nameof(translation));
        if (rotation is not null && rotation.ComponentCount != 4)
            throw new ArgumentException("A Granny quaternion curve requires four raw components.", nameof(rotation));
        ScaleRows = OwnRows(scaleRows, cancellationToken);
        if (translation is null && rotation is null && ScaleRows.Count == 0)
            throw new ArgumentException("An absent Granny track must be omitted, not replaced by identity animation.");
        BindFrame = bindFrame;
        Mapping = SceneGrannySrtMath.CreateMapping(bindFrame, bindFrame);
        Translation = translation;
        Rotation = rotation;
        var start = float.PositiveInfinity;
        var stop = float.NegativeInfinity;
        IncludeDomain(translation, ref start, ref stop);
        IncludeDomain(rotation, ref start, ref stop);
        if (ScaleRows.Count != 0) IncludeDomain(ScaleRows[0], ref start, ref stop);
        StartSeconds = start;
        StopSeconds = stop;
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The original target bind frame, including quaternion amplitude and complete signed scale/shear.</summary>
    public SceneGrannySrt BindFrame { get; }

    /// <summary>The prepared default rest mapping, retaining residuals instead of assuming identical binds cancel exactly.</summary>
    public SceneGrannySrt Mapping { get; }

    /// <summary>The original position controls, or null for the native partial-track zero position.</summary>
    public SceneGrannyCurve? Translation { get; }

    /// <summary>The original raw quaternion controls, or null for the native partial-track identity rotation.</summary>
    public SceneGrannyCurve? Rotation { get; }

    /// <summary>Zero or three immutable source row curves, with shared degree and knot bit patterns.</summary>
    public IReadOnlyList<SceneGrannyCurve> ScaleRows { get; }

    /// <summary>The earliest authored knot across present channels, independently of the containing clip clock.</summary>
    public float StartSeconds { get; }

    /// <summary>The latest authored knot across present channels, independently of the containing clip clock.</summary>
    public float StopSeconds { get; }

    /// <summary>Samples the source, mapping and local geometry stages without changing controls or accumulating deformation.</summary>
    /// <param name="seconds">Finite caller time; the qualified default-animation caller stores it as Float32.</param>
    /// <param name="cancellationToken">Cancels sampling and final publication.</param>
    /// <returns>The complete finite row-vector local matrix, including native scale/shear correction.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite.</exception>
    /// <exception cref="ArithmeticException">A required source divisor or finite native storage boundary is invalid.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled.</exception>
    public Matrix4x4 Sample(double seconds, CancellationToken cancellationToken = default)
    {
        var frame = SampleFrame(seconds, cancellationToken);
        var matrix = SceneGrannySrtMath.ToLocalMatrix(frame);
        cancellationToken.ThrowIfCancellationRequested();
        return matrix;
    }

    /// <summary>Samples and composes the complete local SRT before its separate geometry quaternion step.</summary>
    /// <param name="seconds">Finite default-animation caller time, before its explicit Float32 storage boundary.</param>
    /// <param name="cancellationToken">Cancels before work and between the independent source channels.</param>
    /// <returns>The native composed local frame; no quaternion or matrix decomposition is used.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite.</exception>
    /// <exception cref="ArithmeticException">Time, required divisions or resulting native stores cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled.</exception>
    /// <remarks>Sampling costs O(log(P) + log(Q) + log(S)) time and O(1) stack space for present source domains.</remarks>
    public SceneGrannySrt SampleFrame(double seconds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        var sourceTime = (float)seconds;
        if (!float.IsFinite(sourceTime)) throw new ArithmeticException("Granny caller time cannot be stored as Float32.");
        Span<float> values = stackalloc float[9];
        var position = Vector3.Zero;
        var orientation = Quaternion.Identity;
        var scale = Matrix4x4.Identity;
        if (Translation is { } translation)
        {
            SceneGranny1CurveSampler.Sample(translation, sourceTime, values, cancellationToken);
            position = new Vector3(values[..3]);
        }
        if (Rotation is { } rotation)
        {
            SceneGranny1CurveSampler.Sample(rotation, sourceTime, values, cancellationToken);
            orientation = SceneGrannySrtMath.NormalizeCurveRotation(new Quaternion(values[0], values[1], values[2], values[3]));
        }
        if (ScaleRows.Count != 0)
        {
            for (var row = 0; row < 3; row++)
                SceneGranny1CurveSampler.Sample(ScaleRows[row], sourceTime, values.Slice(row * 3, 3), cancellationToken);
            scale = new Matrix4x4(values[0], values[1], values[2], 0, values[3], values[4], values[5], 0,
                values[6], values[7], values[8], 0, 0, 0, 0, 1);
        }
        var result = SceneGrannySrtMath.Compose(new SceneGrannySrt(position, orientation, scale), Mapping);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Owns only the fixed row references and verifies that they represent one unchanged nine-lane source.</summary>
    /// <param name="rows">Optional source row sequence, consumed at most four times.</param>
    /// <param name="cancellationToken">Cancels enumeration and bounded batches of domain comparisons.</param>
    /// <returns>An immutable empty or three-row snapshot sharing already immutable curve payloads.</returns>
    /// <exception cref="ArgumentException">The row count, width, degree or exact knot domain is inconsistent.</exception>
    private static IReadOnlyList<SceneGrannyCurve> OwnRows(IEnumerable<SceneGrannyCurve>? rows,
        CancellationToken cancellationToken)
    {
        if (rows is null) return Array.Empty<SceneGrannyCurve>();
        var result = new List<SceneGrannyCurve>(3);
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Count == 3 || row is null || row.ComponentCount != 3)
                throw new ArgumentException("Granny scale/shear requires three width-three rows.", nameof(rows));
            if (result.Count != 0)
            {
                var first = result[0];
                if (row.Degree != first.Degree || row.ControlPointCount != first.ControlPointCount)
                    throw new ArgumentException("Granny scale/shear rows require one source degree and knot domain.", nameof(rows));
                for (var index = 0; index < first.ControlPointCount; index++)
                {
                    if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                    if (BitConverter.SingleToInt32Bits(row.Times[index]) != BitConverter.SingleToInt32Bits(first.Times[index]))
                        throw new ArgumentException("Granny scale/shear rows require identical source knot bits.", nameof(rows));
                }
            }
            result.Add(row);
        }
        if (result.Count is not (0 or 3))
            throw new ArgumentException("Granny scale/shear requires zero or three rows.", nameof(rows));
        return result.AsReadOnly();
    }

    /// <summary>Accumulates a present channel's authored interval without inventing playback duration.</summary>
    /// <param name="curve">A present immutable source, or null for an absent identity component.</param>
    /// <param name="start">The minimum source knot accumulated so far.</param>
    /// <param name="stop">The maximum source knot accumulated so far.</param>
    private static void IncludeDomain(SceneGrannyCurve? curve, ref float start, ref float stop)
    {
        if (curve is null) return;
        start = Math.Min(start, curve.Times[0]);
        stop = Math.Max(stop, curve.Times[^1]);
    }
}
