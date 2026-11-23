namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Immutable collision dimensions expressed explicitly in the current document's units.</summary>
/// <remarks>
///     The horizontal sweep clips walls between eye minus eye height plus step height and eye plus head clearance.
///     Floor support and vertical movement remain the caller's responsibility; these values do not infer physical scale.
/// </remarks>
public sealed class SceneWalkBody
{
    /// <summary>Validates the body interval, circular footprint and contact retreat without applying a unit conversion.</summary>
    /// <param name="eyeHeight">Positive distance from the feet to the eye.</param>
    /// <param name="maximumStepHeight">Nonnegative height ignored below the body; must be less than eye height.</param>
    /// <param name="radius">Positive horizontal footprint radius.</param>
    /// <param name="headClearance">Nonnegative body height above the eye.</param>
    /// <param name="contactOffset">Nonnegative retreat along a contacting move, no greater than the radius.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is nonfinite or outside its stated interval.</exception>
    public SceneWalkBody(float eyeHeight, float maximumStepHeight, float radius, float headClearance,
        float contactOffset)
    {
        if (!float.IsFinite(eyeHeight) || eyeHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eyeHeight));
        }

        if (!float.IsFinite(maximumStepHeight) || maximumStepHeight < 0 || maximumStepHeight >= eyeHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumStepHeight));
        }

        if (!float.IsFinite(radius) || radius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius));
        }

        if (!float.IsFinite(headClearance) || headClearance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(headClearance));
        }

        if (!float.IsFinite(contactOffset) || contactOffset < 0 || contactOffset > radius)
        {
            throw new ArgumentOutOfRangeException(nameof(contactOffset));
        }

        EyeHeight = eyeHeight;
        MaximumStepHeight = maximumStepHeight;
        Radius = radius;
        HeadClearance = headClearance;
        ContactOffset = contactOffset;
    }

    /// <summary>The positive distance from feet to eye, in document units.</summary>
    public float EyeHeight { get; }

    /// <summary>The height beneath which vertical obstacle faces remain the step sampler's responsibility.</summary>
    public float MaximumStepHeight { get; }

    /// <summary>The positive radius of the horizontal circular footprint.</summary>
    public float Radius { get; }

    /// <summary>The nonnegative collision height above the eye.</summary>
    public float HeadClearance { get; }

    /// <summary>The explicit contact retreat in document units; zero admits contact without a skin.</summary>
    public float ContactOffset { get; }
}
