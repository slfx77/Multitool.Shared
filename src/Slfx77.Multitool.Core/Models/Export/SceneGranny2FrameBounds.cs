// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns immutable runtime ranges for a qualified Granny 2 frame's sixteen stored SRT lanes.</summary>
/// <remarks>These are raw translation, quaternion and scale/shear ranges, not a composite matrix or a hierarchy proof.
/// The component flags retain channel presence independently of the numerical ranges.</remarks>
public sealed class SceneGranny2FrameBounds
{
    /// <summary>Copies finite ordered lane ranges and retains the source frame's explicit dispatch policies.</summary>
    /// <param name="lanes">Translation XYZ, quaternion XYZW, then nine row-major scale/shear lanes.</param>
    /// <param name="components">The original frame's native component-presence flags.</param>
    /// <param name="precision">The original frame's qualified operation precision.</param>
    /// <exception cref="ArgumentNullException">The lane collection is null.</exception>
    /// <exception cref="ArgumentException">The lane count or an interval is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component flags or precision are unknown.</exception>
    /// <remarks>Construction takes constant time and space and never borrows mutable caller storage.</remarks>
    public SceneGranny2FrameBounds(IReadOnlyList<Bound> lanes, SceneGranny2TransformComponents components,
        SceneGranny2Precision precision)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        const SceneGranny2TransformComponents known = SceneGranny2TransformComponents.Translation |
            SceneGranny2TransformComponents.Rotation | SceneGranny2TransformComponents.ScaleShear;
        if ((components & ~known) != 0) throw new ArgumentOutOfRangeException(nameof(components));
        if (!Enum.IsDefined(precision)) throw new ArgumentOutOfRangeException(nameof(precision));
        if (lanes.Count != 16) throw new ArgumentException("A Granny 2 frame enclosure requires sixteen lanes.", nameof(lanes));
        var copy = new Bound[16];
        for (var index = 0; index < copy.Length; index++)
        {
            var lane = lanes[index];
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.High < lane.Low)
                throw new ArgumentException("Granny 2 frame ranges must be finite and ordered.", nameof(lanes));
            copy[index] = lane;
        }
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

    /// <summary>Retains every raw Float32 component of an explicit rest or already sampled frame as a singleton.</summary>
    /// <param name="frame">The qualified frame; its quaternion is not finalized again.</param>
    /// <param name="cancellationToken">Cancels before validation or publication.</param>
    /// <returns>An immutable enclosure preserving all source scalar bits, component flags and precision.</returns>
    /// <exception cref="ArgumentException">The frame is invalid, including a default-constructed frame.</exception>
    /// <exception cref="OperationCanceledException">No result is published after cancellation.</exception>
    public static SceneGranny2FrameBounds FromFrame(SceneGranny2Frame frame, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SceneGranny2Frame.Validate(frame, nameof(frame));
        var p = frame.Transform.Translation;
        var q = frame.Transform.Rotation;
        var s = frame.Transform.ScaleShear;
        float[] values = [p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33];
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++) lanes[lane] = Bound.Exact(values[lane]);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny2FrameBounds(lanes, frame.Components, frame.Precision);
    }
}
