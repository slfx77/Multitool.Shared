// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns immutable runtime ranges for a qualified Granny 2 frame's sixteen stored SRT lanes.</summary>
/// <remarks>
///     These are raw translation, quaternion and scale/shear ranges, not a composite matrix or a hierarchy proof.
///     The component flags retain channel presence independently of the numerical ranges. Internally produced frames
///     may additionally retain two complete quaternion alternatives or an independently proved nine-lane SSE basis
///     image, with its original raw normalization box and execution errors when available. Public component ranges
///     remain their original hull; independently supplied frames acquire none of these correlation premises.
/// </remarks>
public sealed class SceneGranny2FrameBounds
{
    /// <summary>The unchanged unit-weight contribution slot; also the independent public-frame default.</summary>
    internal const int KeepRotationSign = 1;

    /// <summary>The globally negated unit-weight contribution slot.</summary>
    internal const int NegateRotationSign = 2;

    private readonly Bound[]? _rotationAlternatives;

    /// <summary>Copies finite ordered lane ranges and retains the source frame's explicit dispatch policies.</summary>
    /// <param name="lanes">Translation XYZ, quaternion XYZW, then nine row-major scale/shear lanes.</param>
    /// <param name="components">The original frame's native component-presence flags.</param>
    /// <param name="precision">The original frame's qualified operation precision.</param>
    /// <exception cref="ArgumentNullException">The lane collection is null.</exception>
    /// <exception cref="ArgumentException">The lane count or an interval is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component flags or precision are unknown.</exception>
    /// <remarks>Construction takes constant time and space and never borrows mutable caller storage.</remarks>
    public SceneGranny2FrameBounds(IReadOnlyList<Bound> lanes, SceneGranny2TransformComponents components,
        SceneGranny2Precision precision) : this(lanes, components, precision, KeepRotationSign, [])
    {
    }

    /// <summary>Copies at most two complete quaternion alternatives without changing the public component hull.</summary>
    /// <param name="lanes">The unchanged complete stored-component hull.</param>
    /// <param name="components">Original native dispatch flags.</param>
    /// <param name="precision">Original precision.</param>
    /// <param name="rotationSigns">Present contribution-sign slots; a single slot reuses the public rotation ranges.</param>
    /// <param name="rotationAlternatives">Eight ranges, keep then negate, only when both slots are present.</param>
    /// <param name="sseRotationImage">
    ///     An optional complete nine-lane image proved from the original admitted source;
    ///     consumers must admit and intersect their original SSE basis before using it. Never x87 evidence.
    /// </param>
    /// <remarks>
    ///     Additional owned storage is bounded by eight alternative and nine basis intervals. Publicly supplied
    ///     independent ranges occupy one slot without acquiring any new correlation premise. All evidence is copied.
    /// </remarks>
    internal SceneGranny2FrameBounds(IReadOnlyList<Bound> lanes, SceneGranny2TransformComponents components,
        SceneGranny2Precision precision, int rotationSigns, ReadOnlySpan<Bound> rotationAlternatives,
        ReadOnlySpan<Bound> sseRotationImage = default)
        : this(lanes, components, precision, rotationSigns, rotationAlternatives, sseRotationImage, null)
    {
    }

    /// <summary>Also retains immutable normalized point evidence from the same admitted native source frame.</summary>
    /// <param name="lanes">The unchanged complete stored-component hull.</param>
    /// <param name="components">Original native dispatch flags.</param>
    /// <param name="precision">Original precision.</param>
    /// <param name="rotationSigns">Present contribution signs; normalized evidence requires one stable sign.</param>
    /// <param name="rotationAlternatives">The original complete alternatives when both signs are possible.</param>
    /// <param name="sseRotationImage">The original independently completed SSE basis evidence.</param>
    /// <param name="normalizedRotationEvidence">Optional raw-box and native-error evidence from that same basis proof.</param>
    /// <exception cref="ArgumentException">An evidence shape, domain or dispatch premise is invalid.</exception>
    /// <remarks>
    ///     All original frame validation remains mandatory. Normalized evidence is immutable and costs four
    ///     intervals plus nine errors; it is shared without repeating normalization. Public frames, unsupported
    ///     dispatches and source-cell unions do not acquire it. Construction takes O(1) work and storage.
    /// </remarks>
    internal SceneGranny2FrameBounds(IReadOnlyList<Bound> lanes, SceneGranny2TransformComponents components,
        SceneGranny2Precision precision, int rotationSigns, ReadOnlySpan<Bound> rotationAlternatives,
        ReadOnlySpan<Bound> sseRotationImage, SceneGranny2NormalizedRotationEvidence? normalizedRotationEvidence)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        const SceneGranny2TransformComponents known = SceneGranny2TransformComponents.Translation |
                                                      SceneGranny2TransformComponents.Rotation |
                                                      SceneGranny2TransformComponents.ScaleShear;
        if ((components & ~known) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(components));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        if (lanes.Count != 16)
        {
            throw new ArgumentException("A Granny 2 frame enclosure requires sixteen lanes.", nameof(lanes));
        }

        var copy = new Bound[16];
        for (var index = 0; index < copy.Length; index++)
        {
            var lane = lanes[index];
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.High < lane.Low)
            {
                throw new ArgumentException("Granny 2 frame ranges must be finite and ordered.", nameof(lanes));
            }

            copy[index] = lane;
        }

        if (rotationSigns is < KeepRotationSign or > (KeepRotationSign | NegateRotationSign))
        {
            throw new ArgumentOutOfRangeException(nameof(rotationSigns));
        }

        var bothSigns = rotationSigns == (KeepRotationSign | NegateRotationSign);
        if (rotationAlternatives.Length != (bothSigns ? 8 : 0))
        {
            throw new ArgumentException("Two quaternion alternatives require exactly eight ranges.",
                nameof(rotationAlternatives));
        }

        for (var index = 0; index < rotationAlternatives.Length; index++)
        {
            var lane = rotationAlternatives[index];
            var hull = copy[3 + index % 4];
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.High < lane.Low ||
                lane.Low < hull.Low || lane.High > hull.High)
            {
                throw new ArgumentException("Quaternion alternatives must be finite subsets of the public hull.",
                    nameof(rotationAlternatives));
            }
        }

        if (sseRotationImage.Length is not (0 or 9))
        {
            throw new ArgumentException("An optional SSE rotation image requires nine ranges.",
                nameof(sseRotationImage));
        }

        foreach (var lane in sseRotationImage)
        {
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.High < lane.Low)
            {
                throw new ArgumentException("SSE rotation images must be finite and ordered.",
                    nameof(sseRotationImage));
            }
        }

        if (normalizedRotationEvidence is not null && (bothSigns || sseRotationImage.IsEmpty ||
                                                       (components & SceneGranny2TransformComponents.Rotation) == 0 ||
                                                       (components & SceneGranny2TransformComponents.ScaleShear) != 0))
        {
            throw new ArgumentException("Normalized point evidence requires one admitted SSE rotation branch.",
                nameof(normalizedRotationEvidence));
        }

        _rotationAlternatives = bothSigns ? rotationAlternatives.ToArray() : null;
        SseRotationImage = sseRotationImage.IsEmpty ? null : Array.AsReadOnly(sseRotationImage.ToArray());
        NormalizedRotationEvidence = normalizedRotationEvidence;
        RotationSigns = rotationSigns;
        Lanes = Array.AsReadOnly(copy);
        Translation = Array.AsReadOnly(copy[..3]);
        Rotation = Array.AsReadOnly(copy[3..7]);
        ScaleShear = Array.AsReadOnly(copy[7..]);
        Components = components;
        Precision = precision;
    }

    /// <summary>The complete immutable translation XYZ, quaternion XYZW and row-major scale/shear ranges.</summary>
    public IReadOnlyList<Bound> Lanes { get; }

    /// <summary>The three stored position ranges in XYZ order.</summary>
    public IReadOnlyList<Bound> Translation { get; }

    /// <summary>The four stored orientation ranges in XYZW order without exact unit projection.</summary>
    public IReadOnlyList<Bound> Rotation { get; }

    /// <summary>The nine signed scale/shear ranges in scene row-vector row-major order.</summary>
    public IReadOnlyList<Bound> ScaleShear { get; }

    /// <summary>The retained native component-presence flags, including explicitly authored identity channels.</summary>
    public SceneGranny2TransformComponents Components { get; }

    /// <summary>The retained PC24 or PC53 operation policy for later native matrix dispatch.</summary>
    public SceneGranny2Precision Precision { get; }

    /// <summary>Present keep/negate contribution slots, retained independently across source selector windows.</summary>
    internal int RotationSigns { get; }

    /// <summary>An independently proved stored SSE basis in row-major order, or null for independent component ranges.</summary>
    /// <remarks>
    ///     Only the original SSE rotation graph may consume this immutable evidence, after its complete
    ///     admission and an atomic intersection. X87 local composites and scale/shear composition never use it.
    /// </remarks>
    internal IReadOnlyList<Bound>? SseRotationImage { get; }

    /// <summary>Original polynomial normalization inputs and complete native SSE errors, or null without that proof.</summary>
    /// <remarks>
    ///     Only a qualified source-produced frame owns this immutable evidence. Point consumers must finish
    ///     their original stored-basis and world-rounding proof before using it for a second atomic intersection.
    /// </remarks>
    internal SceneGranny2NormalizedRotationEvidence? NormalizedRotationEvidence { get; }

    /// <summary>Copies one complete quaternion box; absent alternatives never manufacture zero components.</summary>
    /// <param name="sign">One present keep or negate contribution sign.</param>
    /// <param name="destination">Four private scratch lanes.</param>
    internal void CopyRotationAlternative(int sign, Span<Bound> destination)
    {
        if (sign is not (KeepRotationSign or NegateRotationSign) || (RotationSigns & sign) == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sign));
        }

        if (destination.Length != 4)
        {
            throw new ArgumentException("A quaternion requires four ranges.", nameof(destination));
        }

        if (_rotationAlternatives is { } alternatives)
        {
            alternatives.AsSpan(sign == KeepRotationSign ? 0 : 4, 4).CopyTo(destination);
        }
        else
        {
            for (var lane = 0; lane < destination.Length; lane++)
            {
                destination[lane] = Rotation[lane];
            }
        }
    }

    /// <summary>Retains every raw Float32 component of an explicit rest or already sampled frame as a singleton.</summary>
    /// <param name="frame">The qualified frame; its quaternion is not finalized again.</param>
    /// <param name="cancellationToken">Cancels before validation or publication.</param>
    /// <returns>An immutable enclosure preserving all source scalar bits, component flags and precision.</returns>
    /// <exception cref="ArgumentException">The frame is invalid, including a default-constructed frame.</exception>
    /// <exception cref="OperationCanceledException">No result is published after cancellation.</exception>
    public static SceneGranny2FrameBounds FromFrame(SceneGranny2Frame frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SceneGranny2Frame.Validate(frame, nameof(frame));
        var p = frame.Transform.Translation;
        var q = frame.Transform.Rotation;
        var s = frame.Transform.ScaleShear;
        float[] values =
        [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ];
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Bound.Exact(values[lane]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny2FrameBounds(lanes, frame.Components, frame.Precision);
    }
}
