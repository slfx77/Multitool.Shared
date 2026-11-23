namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes a clamped linear opacity ramp over the signed or absolute normal/view dot product.</summary>
/// <remarks>
///     The dot-product endpoints are retained as declared, not converted from degrees. Active ramps
///     use t = clamp((dot - start) / (stop - start), 0, 1), then startOpacity + t * (stopOpacity - startOpacity).
///     A zero span, or a span whose magnitude is below DegenerateSpanTolerance, uses DegenerateWeight for t.
///     Only the interpolation weight is clamped; final alpha clamping belongs to the explicit presentation policy.
///     Disabled ramps supply a multiplier of one while retaining their parameters. The reader chooses the
///     degenerate-span rule explicitly when it differs from the default midpoint policy.
/// </remarks>
public sealed class SceneViewAngleOpacity
{
    /// <summary>Retains exact ramp parameters without evaluating view geometry or baking opacity.</summary>
    /// <param name="startCosine">The dot-product value corresponding to the start opacity.</param>
    /// <param name="stopCosine">The dot-product value corresponding to the stop opacity; either direction is allowed.</param>
    /// <param name="startOpacity">The finite source opacity multiplier at the start endpoint.</param>
    /// <param name="stopOpacity">The finite source opacity multiplier at the stop endpoint.</param>
    /// <param name="absoluteDot">Whether the input is the absolute normal/view dot product.</param>
    /// <param name="enabled">Whether the authored ramp is active.</param>
    /// <param name="degenerateSpanTolerance">A nonnegative span magnitude below which the declared degenerate weight is used.</param>
    /// <param name="degenerateWeight">The interpolation weight for a zero or sufficiently small span, in [0,1].</param>
    /// <param name="provenance">The evidence category supporting this ramp interpretation.</param>
    /// <param name="evidence">Optional reader evidence, retained exactly.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A parameter is nonfinite, a tolerance/weight is invalid, or provenance is
    ///     undefined.
    /// </exception>
    public SceneViewAngleOpacity(double startCosine, double stopCosine, double startOpacity, double stopOpacity,
        bool absoluteDot = true, bool enabled = true, double degenerateSpanTolerance = 0, double degenerateWeight = .5,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (!double.IsFinite(startCosine))
        {
            throw new ArgumentOutOfRangeException(nameof(startCosine));
        }

        if (!double.IsFinite(stopCosine))
        {
            throw new ArgumentOutOfRangeException(nameof(stopCosine));
        }

        if (!double.IsFinite(startOpacity))
        {
            throw new ArgumentOutOfRangeException(nameof(startOpacity));
        }

        if (!double.IsFinite(stopOpacity))
        {
            throw new ArgumentOutOfRangeException(nameof(stopOpacity));
        }

        if (!double.IsFinite(degenerateSpanTolerance) || degenerateSpanTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(degenerateSpanTolerance));
        }

        if (!double.IsFinite(degenerateWeight) || degenerateWeight is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(degenerateWeight));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        StartCosine = startCosine;
        StopCosine = stopCosine;
        StartOpacity = startOpacity;
        StopOpacity = stopOpacity;
        AbsoluteDot = absoluteDot;
        Enabled = enabled;
        DegenerateSpanTolerance = degenerateSpanTolerance;
        DegenerateWeight = degenerateWeight;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The source dot product at the start of the ramp.</summary>
    public double StartCosine { get; }

    /// <summary>The source dot product at the end of the ramp.</summary>
    public double StopCosine { get; }

    /// <summary>The retained starting multiplier, without opacity clamping.</summary>
    public double StartOpacity { get; }

    /// <summary>The retained ending multiplier, without opacity clamping.</summary>
    public double StopOpacity { get; }

    /// <summary>Whether the input normal/view dot product is made absolute.</summary>
    public bool AbsoluteDot { get; }

    /// <summary>Whether the ramp affects opacity; inactive parameters remain retained.</summary>
    public bool Enabled { get; }

    /// <summary>The declared small-span threshold.</summary>
    public double DegenerateSpanTolerance { get; }

    /// <summary>The interpolation weight for degenerate spans.</summary>
    public double DegenerateWeight { get; }

    /// <summary>The evidence category for the interpretation.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The exact reader evidence, if supplied.</summary>
    public string? Evidence { get; }
}
