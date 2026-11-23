using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An immutable componentwise blend factor of Constant + Scale times Input.</summary>
/// <remarks>
///     Constants and scales may be signed or greater than one. Evaluation uses double intermediates
///     and rounds the returned components to single precision; it does not reproduce a device's fixed-point
///     rounding or clamp the factor. Record equality compares the retained numeric fields and selector.
/// </remarks>
public sealed record SceneBlendTerm
{
    /// <summary>Creates an affine factor without normalizing, clamping, or simplifying its declaration.</summary>
    /// <param name="constant">The finite constant for each RGBA component.</param>
    /// <param name="scale">The finite multiplier for each selected input component.</param>
    /// <param name="input">The expression evaluated from the source and destination colors.</param>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite or the input is undefined.</exception>
    public SceneBlendTerm(Vector4 constant, Vector4 scale, SceneBlendInput input = SceneBlendInput.Zero)
    {
        ValidateColor(constant, nameof(constant));
        ValidateColor(scale, nameof(scale));
        if (!Enum.IsDefined(input))
        {
            throw new ArgumentOutOfRangeException(nameof(input));
        }

        Constant = constant;
        Scale = scale;
        Input = input;
    }

    /// <summary>The retained componentwise constant.</summary>
    public Vector4 Constant { get; }

    /// <summary>The retained componentwise input multiplier.</summary>
    public Vector4 Scale { get; }

    /// <summary>The input expression; selecting Zero leaves Scale retained but inactive.</summary>
    public SceneBlendInput Input { get; }

    /// <summary>A factor of zero in every component.</summary>
    public static SceneBlendTerm Zero { get; } = new(Vector4.Zero, Vector4.Zero);

    /// <summary>A factor of one in every component.</summary>
    public static SceneBlendTerm One { get; } = new(Vector4.One, Vector4.Zero);

    /// <summary>Evaluates the factor independently of multiplication by a source or destination color.</summary>
    /// <param name="source">Finite source RGBA values in the intended blending domain.</param>
    /// <param name="destination">Finite destination RGBA values in the same domain.</param>
    /// <returns>The unclamped affine factor rounded to single precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either color contains a nonfinite component.</exception>
    /// <exception cref="InvalidDataException">An evaluated component cannot be represented as a finite single.</exception>
    public Vector4 Evaluate(Vector4 source, Vector4 destination)
    {
        ValidateColor(source, nameof(source));
        ValidateColor(destination, nameof(destination));
        return new Vector4(ToSingle(EvaluateComponent(source, destination, 0)),
            ToSingle(EvaluateComponent(source, destination, 1)),
            ToSingle(EvaluateComponent(source, destination, 2)),
            ToSingle(EvaluateComponent(source, destination, 3)));
    }

    /// <summary>Evaluates one factor component using double intermediates after the caller validates both colors.</summary>
    /// <param name="source">The validated source color.</param>
    /// <param name="destination">The validated destination color.</param>
    /// <param name="component">The zero-based RGBA component, from zero through three.</param>
    /// <returns>The unrounded affine factor; this may exceed the single-precision range before an equation cancels it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    internal double EvaluateComponent(Vector4 source, Vector4 destination, int component)
    {
        ReadOnlySpan<double> sourceValues = [source.X, source.Y, source.Z, source.W];
        ReadOnlySpan<double> destinationValues = [destination.X, destination.Y, destination.Z, destination.W];
        return EvaluateComponent(sourceValues, destinationValues, component);
    }

    /// <summary>Evaluates a factor without rounding an earlier texture-layer stage to single precision.</summary>
    /// <param name="source">At least four validated finite source RGBA components.</param>
    /// <param name="destination">At least four validated finite destination RGBA components.</param>
    /// <param name="component">The zero-based RGBA component, from zero through three.</param>
    /// <returns>The unrounded affine factor, which may exceed the single-precision range.</returns>
    /// <exception cref="ArgumentException">Either input contains fewer than four components.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    /// <exception cref="InvalidDataException">The input selector is undefined.</exception>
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

        var input = Input switch
        {
            SceneBlendInput.Zero => 0,
            SceneBlendInput.SourceColor => source[component],
            SceneBlendInput.DestinationColor => destination[component],
            SceneBlendInput.SourceAlpha => source[3],
            SceneBlendInput.DestinationAlpha => destination[3],
            SceneBlendInput.SourceAlphaSaturate => component == 3 ? 1 : Math.Min(source[3], 1.0 - destination[3]),
            _ => throw new InvalidDataException("The blend input is undefined.")
        };
        return GetComponent(Constant, component) + GetComponent(Scale, component) * input;
    }

    /// <summary>Rejects nonfinite RGBA input while retaining signed values and values greater than one.</summary>
    /// <param name="value">The color or coefficient to inspect.</param>
    /// <param name="parameterName">The caller's parameter name for an invalid value.</param>
    /// <exception cref="ArgumentOutOfRangeException">At least one component is not finite.</exception>
    internal static void ValidateColor(Vector4 value, string parameterName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) ||
            !float.IsFinite(value.Z) || !float.IsFinite(value.W))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Blend components must be finite.");
        }
    }

    /// <summary>Reads one component as a double without losing the retained single-precision value.</summary>
    /// <param name="value">The source vector.</param>
    /// <param name="component">The zero-based RGBA component, from zero through three.</param>
    /// <returns>The selected component.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    internal static double GetComponent(Vector4 value, int component)
    {
        return component switch
        {
            0 => value.X,
            1 => value.Y,
            2 => value.Z,
            3 => value.W,
            _ => throw new ArgumentOutOfRangeException(nameof(component))
        };
    }

    /// <summary>Rounds a representable result to single precision without permitting an infinite output.</summary>
    /// <param name="value">The final component before single-precision rounding.</param>
    /// <returns>The finite single-precision component.</returns>
    /// <exception cref="InvalidDataException">The value is nonfinite or rounds to a nonfinite single-precision result.</exception>
    internal static float ToSingle(double value)
    {
        var rounded = (float)value;
        if (!double.IsFinite(value) || !float.IsFinite(rounded))
        {
            throw new InvalidDataException(
                "The blend result cannot be represented as a finite single-precision component.");
        }

        return rounded;
    }
}
