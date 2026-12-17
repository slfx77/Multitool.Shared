using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An immutable equation combining source times SourceFactor and destination times DestinationFactor.</summary>
/// <remarks>
///     Min and Max compare the factored terms, just like the other operations. Factors are not clamped.
///     Only the final output is optionally clamped to [0, 1]. Double intermediates avoid premature single-precision
///     overflow; this is analytic reference evaluation, not a claim about a GPU's rounding or blend color space.
/// </remarks>
public sealed record SceneBlendEquation
{
    /// <summary>Creates a componentwise blend equation with explicit operation and final clamping.</summary>
    /// <param name="sourceFactor">The affine factor multiplied by source RGBA.</param>
    /// <param name="destinationFactor">The affine factor multiplied by destination RGBA.</param>
    /// <param name="operation">The operation applied to the two factored terms.</param>
    /// <param name="clamp">Whether to clamp the operation's finite result to [0, 1].</param>
    /// <exception cref="ArgumentNullException">Either factor is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The operation is undefined.</exception>
    public SceneBlendEquation(SceneBlendTerm sourceFactor, SceneBlendTerm destinationFactor,
        SceneBlendOperation operation = SceneBlendOperation.Add, bool clamp = true)
    {
        ArgumentNullException.ThrowIfNull(sourceFactor);
        ArgumentNullException.ThrowIfNull(destinationFactor);
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        SourceFactor = sourceFactor;
        DestinationFactor = destinationFactor;
        Operation = operation;
        Clamp = clamp;
    }

    /// <summary>The exact affine source multiplier.</summary>
    public SceneBlendTerm SourceFactor { get; }

    /// <summary>The exact affine destination multiplier.</summary>
    public SceneBlendTerm DestinationFactor { get; }

    /// <summary>The operation applied to the factored source and destination.</summary>
    public SceneBlendOperation Operation { get; }

    /// <summary>Whether the final result is clamped to [0, 1].</summary>
    public bool Clamp { get; }

    /// <summary>Evaluates every RGBA component in the caller's numeric blending domain.</summary>
    /// <param name="source">Finite source RGBA values.</param>
    /// <param name="destination">Finite destination RGBA values in the same domain.</param>
    /// <returns>The equation result, clamped only when requested and rounded to single precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either color contains a nonfinite component.</exception>
    /// <exception cref="InvalidDataException">An output is nonfinite or cannot be represented as a finite single.</exception>
    public Vector4 Evaluate(Vector4 source, Vector4 destination)
    {
        SceneBlendTerm.ValidateColor(source, nameof(source));
        SceneBlendTerm.ValidateColor(destination, nameof(destination));
        return new Vector4(EvaluateComponent(source, destination, 0), EvaluateComponent(source, destination, 1),
            EvaluateComponent(source, destination, 2), EvaluateComponent(source, destination, 3));
    }

    /// <summary>Evaluates one output component after the caller validates both colors.</summary>
    /// <param name="source">The validated source RGBA values.</param>
    /// <param name="destination">The validated destination RGBA values.</param>
    /// <param name="component">The zero-based RGBA component, from zero through three.</param>
    /// <returns>The optionally clamped output rounded to single precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    /// <exception cref="InvalidDataException">The result is nonfinite or cannot be represented as a finite single.</exception>
    internal float EvaluateComponent(Vector4 source, Vector4 destination, int component)
    {
        ReadOnlySpan<double> sourceValues = [source.X, source.Y, source.Z, source.W];
        ReadOnlySpan<double> destinationValues = [destination.X, destination.Y, destination.Z, destination.W];
        return SceneBlendTerm.ToSingle(EvaluateComponent(sourceValues, destinationValues, component));
    }

    /// <summary>Evaluates an equation while retaining double intermediates for later texture-layer scaling.</summary>
    /// <param name="source">At least four validated finite source RGBA components.</param>
    /// <param name="destination">At least four validated finite destination RGBA components.</param>
    /// <param name="component">The zero-based RGBA component, from zero through three.</param>
    /// <returns>The finite, optionally clamped output without single-precision rounding.</returns>
    /// <exception cref="ArgumentException">Either input contains fewer than four components.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    /// <exception cref="InvalidDataException">The result is nonfinite or the operation is undefined.</exception>
    internal double EvaluateComponent(ReadOnlySpan<double> source, ReadOnlySpan<double> destination, int component)
    {
        if ((uint)component >= 4)
        {
            throw new ArgumentOutOfRangeException(nameof(component));
        }

        if (source.Length < 4)
        {
            throw new ArgumentException("Source RGBA requires four components.", nameof(source));
        }

        if (destination.Length < 4)
        {
            throw new ArgumentException("Destination RGBA requires four components.", nameof(destination));
        }

        var sourceTerm = source[component] *
                         SourceFactor.EvaluateComponent(source, destination, component);
        var destinationTerm = destination[component] *
                              DestinationFactor.EvaluateComponent(source, destination, component);
        var result = Operation switch
        {
            SceneBlendOperation.Add => sourceTerm + destinationTerm,
            SceneBlendOperation.Subtract => sourceTerm - destinationTerm,
            SceneBlendOperation.ReverseSubtract => destinationTerm - sourceTerm,
            SceneBlendOperation.Min => Math.Min(sourceTerm, destinationTerm),
            SceneBlendOperation.Max => Math.Max(sourceTerm, destinationTerm),
            _ => throw new InvalidDataException("The blend operation is undefined.")
        };
        if (!double.IsFinite(result))
        {
            throw new InvalidDataException("The blend operation produced a nonfinite result.");
        }

        return Clamp ? Math.Clamp(result, 0, 1) : result;
    }
}
