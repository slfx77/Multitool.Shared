using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains exact source billboard state without substituting a supported viewer mode.</summary>
/// <remarks>
///     Directions and offsets use the document's declared source basis and their explicitly declared frames. Values are
///     not normalized.
///     An unknown raw mode may retain partially understood fields, but it does not acquire an aim, roll,
///     or source front by inference. This contract does not perform facing, mesh-front detection, erection,
///     or source-format mode mapping.
/// </remarks>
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
    /// <exception cref="ArgumentException">
    ///     An unknown aim has no raw mode, front/up are parallel, or roll contradicts
    ///     minimum-arc rotation.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     An enum is undefined, a position is nonfinite, or a direction is
    ///     zero/nonfinite.
    /// </exception>
    public SceneBillboard(SceneBillboardAim? aim, Vector3? lockedAxis, bool? rigid,
        Vector3 pivot, Vector3 anchor, ulong? rawMode = null, Vector3? front = null,
        Vector3? up = null, SceneBillboardRoll? roll = null)
        : this(aim, lockedAxis, rigid, pivot, anchor, rawMode, front, up, roll, null)
    {
    }

    /// <summary>Retains explicit axis frames, facing thresholds, reflection and independently established source evidence.</summary>
    /// <param name="aim">The established target direction, or null for a mode whose aim is unknown.</param>
    /// <param name="lockedAxis">An exact nonzero rotation axis in the frame declared by <paramref name="lockedAxisFrame" />.</param>
    /// <param name="rigid">True replaces the pre-facing orientation; false turns it; null leaves the rule unresolved.</param>
    /// <param name="pivot">The point in node-local coordinates that maps to the facing anchor.</param>
    /// <param name="anchor">The document-coordinate offset from the sampled node origin to the facing anchor.</param>
    /// <param name="rawMode">An optional uninterpreted source mode value, retained without a numeric format mapping.</param>
    /// <param name="front">The exact node-local source front, or null when it has not been established.</param>
    /// <param name="up">The exact node-local roll reference, or null when it has not been established.</param>
    /// <param name="roll">An established non-minimized roll rule, or null when absent or unresolved.</param>
    /// <param name="lockedAxisFrame">
    ///     The lock's coordinate frame; null preserves the earlier contract without establishing a
    ///     frame.
    /// </param>
    /// <param name="reflection">A node-local plane normal for a reflection after facing, about the facing anchor.</param>
    /// <param name="planeFallbackCosine">
    ///     The inclusive cosine threshold for camera-position aim to retain its camera-plane
    ///     direction.
    /// </param>
    /// <param name="unfacedDistanceSquared">
    ///     The exclusive squared anchor-to-camera distance below which the node stays
    ///     unfaced.
    /// </param>
    /// <param name="planeFallbackEdge">
    ///     The reader-established outer angle, in radians, at which source arithmetic can retain
    ///     the plane direction.
    /// </param>
    /// <param name="facingProvenance">The evidence category supporting the source facing interpretation.</param>
    /// <param name="facingEvidence">Exact optional evidence for the facing rule and any camera premise used by the edge bound.</param>
    /// <param name="scheduleProvenance">
    ///     The evidence category supporting facing after animated locals and before descendant
    ///     composition, on each draw.
    /// </param>
    /// <param name="scheduleEvidence">Exact optional evidence for the source update schedule.</param>
    /// <exception cref="ArgumentException">Directions or rules contradict one another, or required dependent state is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     An enum is undefined, a vector is invalid, or a scalar is nonfinite or
    ///     outside its domain.
    /// </exception>
    public SceneBillboard(SceneBillboardAim? aim, Vector3? lockedAxis, bool? rigid,
        Vector3 pivot, Vector3 anchor, ulong? rawMode, Vector3? front,
        Vector3? up, SceneBillboardRoll? roll, SceneBillboardAxisFrame? lockedAxisFrame,
        Vector3? reflection = null, double? planeFallbackCosine = null,
        double? unfacedDistanceSquared = null, double? planeFallbackEdge = null,
        SceneValueProvenance facingProvenance = SceneValueProvenance.Unknown, string? facingEvidence = null,
        SceneValueProvenance scheduleProvenance = SceneValueProvenance.Unknown, string? scheduleEvidence = null)
    {
        if (aim is { } actualAim && !Enum.IsDefined(actualAim))
        {
            throw new ArgumentOutOfRangeException(nameof(aim));
        }

        if (roll is { } actualRoll && !Enum.IsDefined(actualRoll))
        {
            throw new ArgumentOutOfRangeException(nameof(roll));
        }

        if (lockedAxisFrame is { } actualFrame && !Enum.IsDefined(actualFrame))
        {
            throw new ArgumentOutOfRangeException(nameof(lockedAxisFrame));
        }

        if (!Enum.IsDefined(facingProvenance))
        {
            throw new ArgumentOutOfRangeException(nameof(facingProvenance));
        }

        if (!Enum.IsDefined(scheduleProvenance))
        {
            throw new ArgumentOutOfRangeException(nameof(scheduleProvenance));
        }

        if (aim is null && rawMode is null)
        {
            throw new ArgumentException("An unresolved billboard aim requires its uninterpreted source mode.",
                nameof(rawMode));
        }

        if (rigid == false && roll is not null)
        {
            throw new ArgumentException("A non-minimized roll rule cannot describe minimum-arc rotation.",
                nameof(roll));
        }

        ValidateVector(pivot, nameof(pivot), false);
        ValidateVector(anchor, nameof(anchor), false);
        if (lockedAxis is { } axis)
        {
            ValidateVector(axis, nameof(lockedAxis), true);
        }

        if (front is { } frontVector)
        {
            ValidateVector(frontVector, nameof(front), true);
        }

        if (up is { } upVector)
        {
            ValidateVector(upVector, nameof(up), true);
        }

        if (reflection is { } normal)
        {
            ValidateVector(normal, nameof(reflection), true);
        }

        if (front is { } declaredFront && up is { } declaredUp)
        {
            ValidateIndependence(declaredFront, declaredUp, nameof(up));
        }

        ValidateFrame(lockedAxisFrame, lockedAxis, rigid, front, up, roll);
        ValidateRoll(aim, rigid, front, up, roll);
        ValidateThresholds(aim, lockedAxis, planeFallbackCosine, unfacedDistanceSquared, planeFallbackEdge);
        Aim = aim;
        LockedAxis = lockedAxis;
        Rigid = rigid;
        Pivot = pivot;
        Anchor = anchor;
        RawMode = rawMode;
        Front = front;
        Up = up;
        Roll = roll;
        LockedAxisFrame = lockedAxisFrame;
        Reflection = reflection;
        PlaneFallbackCosine = planeFallbackCosine;
        UnfacedDistanceSquared = unfacedDistanceSquared;
        PlaneFallbackEdge = planeFallbackEdge;
        FacingProvenance = facingProvenance;
        FacingEvidence = facingEvidence;
        ScheduleProvenance = scheduleProvenance;
        ScheduleEvidence = scheduleEvidence;
    }

    /// <summary>The declared facing target, or null for an unresolved raw mode.</summary>
    public SceneBillboardAim? Aim { get; }

    /// <summary>
    ///     The exact optional rotation axis: node coordinates for a Node frame, document coordinates otherwise; magnitude
    ///     is preserved.
    /// </summary>
    public Vector3? LockedAxis { get; }

    /// <summary>
    ///     Non-minimized (true), minimum-arc (false), or unresolved (null) rotation; with an axis frame, replaces or
    ///     turns the pre-facing orientation.
    /// </summary>
    public bool? Rigid { get; }

    /// <summary>The exact local point mapped to the facing anchor, such as an explicitly resolved bounds center.</summary>
    public Vector3 Pivot { get; }

    /// <summary>The exact document-coordinate offset from the sampled node origin to the facing anchor.</summary>
    public Vector3 Anchor { get; }

    /// <summary>The uninterpreted source mode number; its value alone never establishes supported behavior.</summary>
    public ulong? RawMode { get; }

    /// <summary>The exact node-local source front direction, independent of document forward and triangle-winding heuristics.</summary>
    public Vector3? Front { get; }

    /// <summary>The exact node-local source up direction used by the declared roll policy, without normalization.</summary>
    public Vector3? Up { get; }

    /// <summary>The established non-minimized roll rule, or no interpretation.</summary>
    public SceneBillboardRoll? Roll { get; }

    /// <summary>The lock's declared coordinate frame; null leaves its frame interpretation unestablished.</summary>
    public SceneBillboardAxisFrame? LockedAxisFrame { get; }

    /// <summary>
    ///     The exact node-local plane normal for reflection after facing about the facing anchor; null adds no
    ///     reflection.
    /// </summary>
    public Vector3? Reflection { get; }

    /// <summary>
    ///     Camera-position facing retains the camera-plane direction when its cosine to opposite camera-forward is at
    ///     least this value.
    /// </summary>
    public double? PlaneFallbackCosine { get; }

    /// <summary>The node stays unfaced when the document-space squared anchor-to-camera distance is strictly below this value.</summary>
    public double? UnfacedDistanceSquared { get; }

    /// <summary>
    ///     The reader-established outer angle in radians at which source arithmetic can retain the plane direction; null
    ///     leaves it unbounded.
    /// </summary>
    /// <remarks>
    ///     The bound uses the camera premise stated in <see cref="FacingEvidence" /> and excludes the source's position
    ///     rounding.
    /// </remarks>
    public double? PlaneFallbackEdge { get; }

    /// <summary>The evidence category supporting the declared facing rules, axes, reflection and thresholds.</summary>
    public SceneValueProvenance FacingProvenance { get; }

    /// <summary>The exact optional facing evidence, retained without trimming or rewriting.</summary>
    public string? FacingEvidence { get; }

    /// <summary>Evidence for facing after animated locals and before descendants compose with the faced world, on each draw.</summary>
    public SceneValueProvenance ScheduleProvenance { get; }

    /// <summary>The exact optional source update-schedule evidence, retained without trimming or rewriting.</summary>
    public string? ScheduleEvidence { get; }

    /// <summary>Optional occurrence-specific pre-facing rest world scalar supplied independently from the matrix.</summary>
    /// <remarks>
    ///     Null means unstated, not positive one. The declaration does not establish sampled source-scale
    ///     separation or engine behavior for negative or zero scales; consumers must qualify those separately.
    /// </remarks>
    public SceneBillboardSourceScale? SourceScale { get; init; }

    /// <summary>Rejects axis-frame combinations that cannot retain their declared turn or replacement semantics.</summary>
    /// <param name="lockedAxisFrame">The optional coordinate frame.</param>
    /// <param name="lockedAxis">The exact lock direction.</param>
    /// <param name="rigid">The turn or replacement declaration.</param>
    /// <param name="front">The node-local front.</param>
    /// <param name="up">The node-local up reference.</param>
    /// <param name="roll">Any separate roll declaration.</param>
    private static void ValidateFrame(SceneBillboardAxisFrame? lockedAxisFrame, Vector3? lockedAxis, bool? rigid,
        Vector3? front, Vector3? up, SceneBillboardRoll? roll)
    {
        if (lockedAxisFrame is null)
        {
            return;
        }

        if (lockedAxis is null)
        {
            throw new ArgumentException("An axis frame requires a locked axis.", nameof(lockedAxis));
        }

        if (roll is not null)
        {
            throw new ArgumentException("An axis frame supplies its orientation rule without a separate roll rule.",
                nameof(roll));
        }

        if (lockedAxisFrame == SceneBillboardAxisFrame.Node)
        {
            if (rigid != false)
            {
                throw new ArgumentException("A node-frame lock turns the pre-facing orientation.", nameof(rigid));
            }

            if (front is { } actualFront)
            {
                ValidateIndependence(actualFront, lockedAxis.Value, nameof(lockedAxis));
            }
        }
        else
        {
            if (rigid != true)
            {
                throw new ArgumentException("A document-frame lock replaces the pre-facing orientation.",
                    nameof(rigid));
            }

            RequireAxes(front, up);
        }
    }

    /// <summary>
    ///     Requires complete orientation inputs for node-up and camera-swung roll without interpreting unknown source
    ///     modes.
    /// </summary>
    /// <param name="aim">The established facing target.</param>
    /// <param name="rigid">The replacement declaration.</param>
    /// <param name="front">The node-local front.</param>
    /// <param name="up">The node-local up.</param>
    /// <param name="roll">The optional roll rule.</param>
    private static void ValidateRoll(SceneBillboardAim? aim, bool? rigid, Vector3? front, Vector3? up,
        SceneBillboardRoll? roll)
    {
        if (roll is not (SceneBillboardRoll.NodeUp or SceneBillboardRoll.CameraSwung))
        {
            return;
        }

        if (rigid != true)
        {
            throw new ArgumentException("This roll rule requires replacement of the pre-facing orientation.",
                nameof(rigid));
        }

        RequireAxes(front, up);
        if (roll == SceneBillboardRoll.CameraSwung && aim != SceneBillboardAim.CameraPosition)
        {
            throw new ArgumentException("Camera-swung roll requires camera-position facing.", nameof(aim));
        }
    }

    /// <summary>Rejects missing node-local directions when the declared orientation policy needs both.</summary>
    /// <param name="front">The exact node-local front.</param>
    /// <param name="up">The exact node-local up.</param>
    private static void RequireAxes(Vector3? front, Vector3? up)
    {
        if (front is null)
        {
            throw new ArgumentException("This orientation rule requires a declared front.", nameof(front));
        }

        if (up is null)
        {
            throw new ArgumentException("This orientation rule requires a declared up direction.", nameof(up));
        }
    }

    /// <summary>
    ///     Validates finite position-facing thresholds and their reader-supplied angular bound without introducing source
    ///     constants.
    /// </summary>
    /// <param name="aim">The established facing target.</param>
    /// <param name="lockedAxis">The optional rotation lock.</param>
    /// <param name="planeFallbackCosine">The inclusive plane-fallback cosine.</param>
    /// <param name="unfacedDistanceSquared">The exclusive unfaced radius squared.</param>
    /// <param name="planeFallbackEdge">The outer plane-fallback angle bound in radians.</param>
    private static void ValidateThresholds(SceneBillboardAim? aim, Vector3? lockedAxis,
        double? planeFallbackCosine, double? unfacedDistanceSquared, double? planeFallbackEdge)
    {
        if (planeFallbackCosine is { } cosine)
        {
            if (aim != SceneBillboardAim.CameraPosition || lockedAxis is not null)
            {
                throw new ArgumentException("A plane-fallback threshold requires unlocked camera-position facing.",
                    nameof(planeFallbackCosine));
            }

            if (!double.IsFinite(cosine) || cosine <= -1 || cosine > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(planeFallbackCosine),
                    "A plane-fallback cosine must be finite and in (-1, 1].");
            }
        }

        if (unfacedDistanceSquared is { } distanceSquared)
        {
            if (aim != SceneBillboardAim.CameraPosition || lockedAxis is not null)
            {
                throw new ArgumentException("An unfaced distance requires unlocked camera-position facing.",
                    nameof(unfacedDistanceSquared));
            }

            if (!double.IsFinite(distanceSquared) || distanceSquared < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unfacedDistanceSquared),
                    "An unfaced squared distance must be finite and nonnegative.");
            }
        }

        if (planeFallbackEdge is { } edge)
        {
            if (planeFallbackCosine is not { } declaredCosine)
            {
                throw new ArgumentException("A plane-fallback edge bound requires its cosine threshold.",
                    nameof(planeFallbackEdge));
            }

            if (!double.IsFinite(edge) || edge < Math.Acos(declaredCosine) || edge >= Math.PI / 2)
            {
                throw new ArgumentOutOfRangeException(nameof(planeFallbackEdge),
                    "A plane-fallback edge must lie between acos(cosine), inclusive, and pi/2, exclusive.");
            }
        }
    }

    /// <summary>
    ///     Rejects invalid positions and directions without altering finite components or computing overflow-prone
    ///     lengths.
    /// </summary>
    /// <param name="value">The exact vector being retained.</param>
    /// <param name="parameterName">The public argument used in the failure.</param>
    /// <param name="requireDirection">Whether the zero vector is invalid.</param>
    private static void ValidateVector(Vector3 value, string parameterName, bool requireDirection)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) ||
            (requireDirection && value == Vector3.Zero))
        {
            throw new ArgumentOutOfRangeException(parameterName,
                "Billboard vectors must be finite and declared directions nonzero.");
        }
    }

    /// <summary>Rejects parallel roll references using double products while preserving all original vector components.</summary>
    /// <param name="front">The exact source front.</param>
    /// <param name="up">The exact source up or locked axis.</param>
    /// <param name="parameterName">The public direction argument used in a failure.</param>
    private static void ValidateIndependence(Vector3 front, Vector3 up, string parameterName)
    {
        if ((double)front.Y * up.Z - (double)front.Z * up.Y == 0 &&
            (double)front.Z * up.X - (double)front.X * up.Z == 0 &&
            (double)front.X * up.Y - (double)front.Y * up.X == 0)
        {
            throw new ArgumentException("A billboard's front and orientation reference must be independent.",
                parameterName);
        }
    }
}
