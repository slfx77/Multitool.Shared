using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains exact source billboard state without substituting a supported viewer mode.</summary>
/// <remarks>Directions and offsets use the document's declared source basis. Values are not normalized.
/// An unknown raw mode may retain partially understood fields, but it does not acquire an aim, roll,
/// or source front by inference. This contract does not perform facing, mesh-front detection, erection,
/// or source-format mode mapping.</remarks>
public sealed class SceneBillboard
{
    /// <summary>Retains source directions, pivot, anchor and independently established facing semantics.</summary>
    /// <param name="aim">The established target direction, or null for a mode whose aim is unknown.</param>
    /// <param name="lockedAxis">An optional exact nonzero rotation axis in document coordinates.</param>
    /// <param name="rigid">True declares non-minimized rotation; false declares minimum-arc rotation; null is unresolved.</param>
    /// <param name="pivot">The point in node-local coordinates that maps to the facing anchor.</param>
    /// <param name="anchor">The document-coordinate offset from the sampled node origin to the facing anchor.</param>
    /// <param name="rawMode">An optional uninterpreted source mode value, retained without a numeric format mapping.</param>
    /// <param name="front">The exact source front direction, or null when it has not been established.</param>
    /// <param name="up">The exact roll reference direction, or null when it has not been established.</param>
    /// <param name="roll">An established non-minimized roll rule, or null when absent or unresolved.</param>
    /// <exception cref="ArgumentException">An unknown aim has no raw mode, front/up are parallel, or roll contradicts minimum-arc rotation.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An enum is undefined, a position is nonfinite, or a direction is zero/nonfinite.</exception>
    public SceneBillboard(SceneBillboardAim? aim, Vector3? lockedAxis, bool? rigid,
        Vector3 pivot, Vector3 anchor, ulong? rawMode = null, Vector3? front = null,
        Vector3? up = null, SceneBillboardRoll? roll = null)
    {
        if (aim is { } actualAim && !Enum.IsDefined(actualAim)) throw new ArgumentOutOfRangeException(nameof(aim));
        if (roll is { } actualRoll && !Enum.IsDefined(actualRoll)) throw new ArgumentOutOfRangeException(nameof(roll));
        if (aim is null && rawMode is null)
            throw new ArgumentException("An unresolved billboard aim requires its uninterpreted source mode.", nameof(rawMode));
        if (rigid == false && roll is not null)
            throw new ArgumentException("A non-minimized roll rule cannot describe minimum-arc rotation.", nameof(roll));
        ValidateVector(pivot, nameof(pivot), requireDirection: false);
        ValidateVector(anchor, nameof(anchor), requireDirection: false);
        if (lockedAxis is { } axis) ValidateVector(axis, nameof(lockedAxis), requireDirection: true);
        if (front is { } frontVector) ValidateVector(frontVector, nameof(front), requireDirection: true);
        if (up is { } upVector) ValidateVector(upVector, nameof(up), requireDirection: true);
        if (front is { } declaredFront && up is { } declaredUp)
            ValidateIndependence(declaredFront, declaredUp);
        Aim = aim;
        LockedAxis = lockedAxis;
        Rigid = rigid;
        Pivot = pivot;
        Anchor = anchor;
        RawMode = rawMode;
        Front = front;
        Up = up;
        Roll = roll;
    }

    /// <summary>The declared facing target, or null for an unresolved raw mode.</summary>
    public SceneBillboardAim? Aim { get; }
    /// <summary>The exact optional rotation axis in document coordinates; magnitude is preserved.</summary>
    public Vector3? LockedAxis { get; }
    /// <summary>Non-minimized (true), minimum-arc (false), or unresolved (null) source rotation.</summary>
    public bool? Rigid { get; }
    /// <summary>The exact local point mapped to the facing anchor, such as an explicitly resolved bounds center.</summary>
    public Vector3 Pivot { get; }
    /// <summary>The exact document-coordinate offset from the sampled node origin to the facing anchor.</summary>
    public Vector3 Anchor { get; }
    /// <summary>The uninterpreted source mode number; its value alone never establishes supported behavior.</summary>
    public ulong? RawMode { get; }
    /// <summary>The exact source front direction, independent of document forward and triangle-winding heuristics.</summary>
    public Vector3? Front { get; }
    /// <summary>The exact source up direction used by the declared roll policy, without normalization.</summary>
    public Vector3? Up { get; }
    /// <summary>The established non-minimized roll rule, or no interpretation.</summary>
    public SceneBillboardRoll? Roll { get; }

    /// <summary>Rejects invalid positions and directions without altering finite components or computing overflow-prone lengths.</summary>
    /// <param name="value">The exact vector being retained.</param>
    /// <param name="parameterName">The public argument used in the failure.</param>
    /// <param name="requireDirection">Whether the zero vector is invalid.</param>
    private static void ValidateVector(Vector3 value, string parameterName, bool requireDirection)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) ||
            requireDirection && value == Vector3.Zero)
            throw new ArgumentOutOfRangeException(parameterName, "Billboard vectors must be finite and declared directions nonzero.");
    }

    /// <summary>Rejects parallel roll references using double products while preserving all original vector components.</summary>
    /// <param name="front">The exact source front.</param><param name="up">The exact source up.</param>
    private static void ValidateIndependence(Vector3 front, Vector3 up)
    {
        if ((double)front.Y * up.Z - (double)front.Z * up.Y == 0 &&
            (double)front.Z * up.X - (double)front.X * up.Z == 0 &&
            (double)front.X * up.Y - (double)front.Y * up.X == 0)
            throw new ArgumentException("A billboard's front and up directions must be independent.", nameof(up));
    }
}
