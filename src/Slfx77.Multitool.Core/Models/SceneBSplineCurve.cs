// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns exact Float32 or signed Int16 controls for an open-uniform clamped B-spline of degree zero through three.</summary>
/// <remarks>
///     Cubic basis and compact decoding follow BethesdaMultitool's NifOpenUniformCubicBspline and
///     NifBsplineTransformReader behavior. No NifTools source is included. Lower degrees use the same explicit
///     open-uniform clamped knot definition. Controls are source values, not ordinary time/value keys: they are
///     never normalized, hemisphere-adjusted or replaced by sampled keys. Source handles and encoded byte order
///     belong to reader provenance. Quaternion normalization, when applicable, belongs to the rotation consumer.
/// </remarks>
public sealed class SceneBSplineCurve
{
    /// <summary>The inclusive point limit, matching the existing BMT source-reader admission bound.</summary>
    public const int MaximumControlPointCount = 1_048_576;

    private readonly float[] _controlPoints;
    private readonly short[] _quantizedControlPoints;

    /// <summary>Copies one bounded finite source control buffer without changing component values.</summary>
    /// <param name="degree">The polynomial degree, from zero through three.</param>
    /// <param name="componentCount">The number of components per control, from one through four.</param>
    /// <param name="startSeconds">The finite signed source start.</param>
    /// <param name="stopSeconds">The finite signed source stop, strictly greater than the start.</param>
    /// <param name="controlPoints">Flattened control-major source values; at least degree + 1 complete controls.</param>
    /// <exception cref="ArgumentNullException">The source controls are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Degree, dimension, interval, count or a scalar is invalid.</exception>
    /// <exception cref="ArgumentException">The controls do not contain complete component tuples.</exception>
    public SceneBSplineCurve(int degree, int componentCount, float startSeconds, float stopSeconds,
        IEnumerable<float> controlPoints)
    {
        ValidateDomain(degree, componentCount, startSeconds, stopSeconds);
        var owned = CopyControls(controlPoints, componentCount, nameof(controlPoints));
        ValidateCount(owned.Length, degree, componentCount, nameof(controlPoints));
        foreach (var value in owned)
        {
            if (!float.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(controlPoints), "Spline controls must be finite.");
            }
        }

        Degree = degree;
        ComponentCount = componentCount;
        ControlPointCount = owned.Length / componentCount;
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        _controlPoints = owned;
        _quantizedControlPoints = [];
        ControlPoints = Array.AsReadOnly(owned);
        QuantizedControlPoints = Array.Empty<short>();
    }

    /// <summary>
    ///     Copies exact signed compact controls and their shared channel quantization without storing a second decoded
    ///     buffer.
    /// </summary>
    /// <param name="degree">The polynomial degree, from zero through three.</param>
    /// <param name="componentCount">The number of components per control, from one through four.</param>
    /// <param name="startSeconds">The finite signed source start.</param>
    /// <param name="stopSeconds">The finite signed source stop, strictly greater than the start.</param>
    /// <param name="quantizedControlPoints">
    ///     Flattened signed Int16 controls, including the complete -32768 through 32767
    ///     domain.
    /// </param>
    /// <param name="bias">The finite channel offset shared by all components.</param>
    /// <param name="multiplier">The finite channel multiplier shared by all components; its sign and zero are preserved.</param>
    /// <exception cref="ArgumentNullException">The source controls are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The domain, count or quantization is invalid, or decoded controls are
    ///     nonfinite.
    /// </exception>
    /// <exception cref="ArgumentException">The controls do not contain complete component tuples.</exception>
    /// <remarks>
    ///     Decode is Float32 bias + (signedValue / 32767f) * multiplier, in that order, without clamping.
    ///     Format-specific restrictions on multiplier sign remain reader admission responsibilities.
    /// </remarks>
    public SceneBSplineCurve(int degree, int componentCount, float startSeconds, float stopSeconds,
        IEnumerable<short> quantizedControlPoints, float bias, float multiplier)
    {
        ValidateDomain(degree, componentCount, startSeconds, stopSeconds);
        if (!float.IsFinite(bias))
        {
            throw new ArgumentOutOfRangeException(nameof(bias));
        }

        if (!float.IsFinite(multiplier))
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        }

        var owned = CopyControls(quantizedControlPoints, componentCount, nameof(quantizedControlPoints));
        ValidateCount(owned.Length, degree, componentCount, nameof(quantizedControlPoints));
        foreach (var value in owned)
        {
            if (!float.IsFinite(Decode(value, bias, multiplier)))
            {
                throw new ArgumentOutOfRangeException(nameof(quantizedControlPoints),
                    "Decoded spline controls must be finite.");
            }
        }

        Degree = degree;
        ComponentCount = componentCount;
        ControlPointCount = owned.Length / componentCount;
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        Bias = bias;
        Multiplier = multiplier;
        IsQuantized = true;
        _controlPoints = [];
        _quantizedControlPoints = owned;
        ControlPoints = Array.Empty<float>();
        QuantizedControlPoints = Array.AsReadOnly(owned);
    }

    /// <summary>The open-uniform polynomial degree.</summary>
    public int Degree { get; }

    /// <summary>The complete scalar dimension of each control.</summary>
    public int ComponentCount { get; }

    /// <summary>The source control count; it is not an animation frame count.</summary>
    public int ControlPointCount { get; }

    /// <summary>The signed source start, at which the first control is sampled exactly.</summary>
    public float StartSeconds { get; }

    /// <summary>The signed source stop, at which the final control is sampled exactly.</summary>
    public float StopSeconds { get; }

    /// <summary>Privately owned unchanged Float32 controls; empty for compact encoding.</summary>
    public IReadOnlyList<float> ControlPoints { get; }

    /// <summary>Privately owned unchanged signed Int16 controls; empty for Float32 encoding.</summary>
    public IReadOnlyList<short> QuantizedControlPoints { get; }

    /// <summary>Whether controls use compact Int16 encoding.</summary>
    public bool IsQuantized { get; }

    /// <summary>The exact compact channel offset, or null for Float32 controls.</summary>
    public float? Bias { get; }

    /// <summary>The exact compact channel multiplier, or null for Float32 controls.</summary>
    public float? Multiplier { get; }

    /// <summary>Evaluates component values at one signed time using bounded stack scratch and no per-sample allocation.</summary>
    /// <param name="seconds">Finite source time; outside the interval the nearest endpoint control is held.</param>
    /// <param name="destination">At least ComponentCount elements; any trailing elements remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and before publishing the completed component vector.</param>
    /// <exception cref="ArgumentOutOfRangeException">The time is nonfinite.</exception>
    /// <exception cref="ArgumentException">The destination is shorter than the component domain.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled; the destination remains unchanged.</exception>
    /// <exception cref="ArithmeticException">A sampled component cannot be represented as a finite Float32 value.</exception>
    /// <remarks>
    ///     The basis has at most four active controls. Evaluation costs O(degree² + components × degree)
    ///     time and O(1) auxiliary space regardless of control count. No playback clock, looping, quaternion
    ///     normalization or sign correction is implicit. Input controls and earlier samples never change.
    /// </remarks>
    public void Sample(float seconds, Span<float> destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (destination.Length < ComponentCount)
        {
            throw new ArgumentException("The destination is shorter than the spline component domain.",
                nameof(destination));
        }

        Span<float> result = stackalloc float[4];
        if (seconds <= StartSeconds || seconds >= StopSeconds)
        {
            var first = seconds <= StartSeconds ? 0 : (ControlPointCount - 1) * ComponentCount;
            for (var component = 0; component < ComponentCount; component++)
            {
                result[component] = ReadControl(first + component);
            }
        }
        else
        {
            Span<double> basis = stackalloc double[4];
            var first = ComputeBasis(seconds, basis);
            for (var component = 0; component < ComponentCount; component++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var value = 0d;
                for (var slot = 0; slot <= Degree; slot++)
                {
                    value += ReadControl((first + slot) * ComponentCount + component) * basis[slot];
                }

                result[component] = (float)value;
                if (!float.IsFinite(result[component]))
                {
                    throw new ArithmeticException("Spline sampling produced a nonfinite component.");
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        result[..ComponentCount].CopyTo(destination);
    }

    /// <summary>Computes active Cox-de Boor weights for the implicit clamped integer knot vector.</summary>
    /// <param name="seconds">A finite time strictly between the source endpoints.</param>
    /// <param name="values">Four private weight slots, of which degree + 1 are populated.</param>
    /// <returns>The index of the first active control.</returns>
    private int ComputeBasis(float seconds, Span<double> values)
    {
        var parameter = ((double)seconds - StartSeconds) / ((double)StopSeconds - StartSeconds) *
                        (ControlPointCount - Degree);
        var span = Math.Min(ControlPointCount - 1, Degree + (int)Math.Floor(parameter));
        Span<double> left = stackalloc double[4];
        Span<double> right = stackalloc double[4];
        values[0] = 1;
        for (var order = 1; order <= Degree; order++)
        {
            left[order] = parameter - Knot(span + 1 - order);
            right[order] = Knot(span + order) - parameter;
            var saved = 0d;
            for (var slot = 0; slot < order; slot++)
            {
                var term = values[slot] / (right[slot + 1] + left[order - slot]);
                values[slot] = saved + right[slot + 1] * term;
                saved = left[order - slot] * term;
            }

            values[order] = saved;
        }

        return span - Degree;
    }

    /// <summary>Returns one implicit endpoint-repeated or interior integer knot without retaining a knot array.</summary>
    /// <param name="index">The bounded knot index needed by the active basis.</param>
    /// <returns>Zero through ControlPointCount - Degree in the parameter domain.</returns>
    private double Knot(int index)
    {
        if (index <= Degree)
        {
            return 0;
        }

        return index >= ControlPointCount ? ControlPointCount - Degree : index - Degree;
    }

    /// <summary>Reads one original scalar, decoding only the requested compact value when necessary.</summary>
    /// <param name="index">The validated flattened control index.</param>
    /// <returns>The exact stored Float32 value or specified Float32 compact decode.</returns>
    internal float ReadControl(int index)
    {
        return IsQuantized
            ? Decode(_quantizedControlPoints[index], Bias!.Value, Multiplier!.Value)
            : _controlPoints[index];
    }

    /// <summary>Applies the original signed-short decoder order without saturating its negative endpoint.</summary>
    /// <param name="value">The original signed compact scalar.</param>
    /// <param name="bias">The original channel offset.</param>
    /// <param name="multiplier">The original channel multiplier.</param>
    /// <returns>The Float32 decoded scalar.</returns>
    private static float Decode(short value, float bias, float multiplier)
    {
        return bias + value / 32767f * multiplier;
    }

    /// <summary>Rejects unsupported degree, dimension and interval before allocating any owned controls.</summary>
    /// <param name="degree">The supplied polynomial degree.</param>
    /// <param name="componentCount">The supplied complete control dimension.</param>
    /// <param name="startSeconds">The supplied signed source start.</param>
    /// <param name="stopSeconds">The supplied signed source stop.</param>
    private static void ValidateDomain(int degree, int componentCount, float startSeconds, float stopSeconds)
    {
        if (degree is < 0 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(degree));
        }

        if (componentCount is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(componentCount));
        }

        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds <= startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }
    }

    /// <summary>Checks complete control tuples and the minimum basis support after bounded materialization.</summary>
    /// <param name="count">The owned scalar count.</param>
    /// <param name="degree">The validated polynomial degree.</param>
    /// <param name="components">The validated component count.</param>
    /// <param name="name">The caller-visible control argument name.</param>
    private static void ValidateCount(int count, int degree, int components, string name)
    {
        if (count % components != 0)
        {
            throw new ArgumentException("Spline controls must contain complete component tuples.", name);
        }

        if (count / components < degree + 1)
        {
            throw new ArgumentOutOfRangeException(name, "The spline has insufficient controls for its degree.");
        }
    }

    /// <summary>
    ///     Copies one source buffer, rejecting oversized collections before allocation and bounding unknown-length
    ///     producers.
    /// </summary>
    /// <typeparam name="T">The Float32 or signed Int16 source encoding.</typeparam>
    /// <param name="source">The borrowed source sequence.</param>
    /// <param name="components">The validated dimension used to derive the scalar budget.</param>
    /// <param name="name">The caller-visible control argument name.</param>
    /// <returns>The sole owned encoded control array.</returns>
    private static T[] CopyControls<T>(IEnumerable<T> source, int components, string name)
    {
        ArgumentNullException.ThrowIfNull(source, name);
        var maximum = MaximumControlPointCount * components;
        if (source is ICollection<T> collection)
        {
            if (collection.Count > maximum)
            {
                throw new ArgumentOutOfRangeException(name, "The spline exceeds its control-point budget.");
            }

            var result = new T[collection.Count];
            collection.CopyTo(result, 0);
            return result;
        }

        var values = new List<T>();
        foreach (var value in source)
        {
            if (values.Count == maximum)
            {
                throw new ArgumentOutOfRangeException(name, "The spline exceeds its control-point budget.");
            }

            values.Add(value);
        }

        return values.ToArray();
    }
}
