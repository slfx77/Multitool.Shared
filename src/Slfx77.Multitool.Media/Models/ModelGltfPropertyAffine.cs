// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Applies certified source-layer factor algebra to numeric keys without sampling or losing derivatives.</summary>
internal static class ModelGltfPropertyAffine
{
    /// <summary>Transforms values and derivatives through each independently proved affine component.</summary>
    /// <param name="source">Standard numeric keys after source clocks.</param>
    /// <param name="proof">Exact layer coefficients, including replacement components with no source participation.</param>
    /// <param name="sourceError">Continuous absolute source conversion and clock error before factor projection.</param>
    /// <param name="token">Cancels component, key and interval traversal.</param>
    /// <param name="maximumError">Complete output-domain error, including amplified prior error and Float32 affine storage.</param>
    /// <returns>Borrowed identity keys or new complete projected keys.</returns>
    /// <exception cref="NotSupportedException">Finite Float32 output or the reserved component error cannot be preserved.</exception>
    internal static ModelGltfNumericCurve Apply(ModelGltfNumericCurve source, ModelGltfPropertyMaterialProof proof,
        double sourceError, CancellationToken token, out double maximumError)
    {
        return Apply(source, proof, sourceError, token, out maximumError, out _, out _);
    }

    /// <summary>Transforms values and derivatives and also returns the projection's amplification and storage error.</summary>
    /// <param name="source">Standard numeric keys after source clocks.</param>
    /// <param name="proof">Exact layer coefficients, including replacement components with no source participation.</param>
    /// <param name="sourceError">Continuous absolute source conversion and clock error before factor projection.</param>
    /// <param name="token">Cancels component, key and interval traversal.</param>
    /// <param name="maximumError">Complete output-domain error, including amplified prior error and Float32 affine storage.</param>
    /// <param name="amplification">The largest absolute source multiplier over the components.</param>
    /// <param name="storageError">The Float32 affine storage error alone, zero for identity keys.</param>
    /// <returns>Borrowed identity keys or new complete projected keys.</returns>
    /// <remarks>
    ///     A caller that carries another source error beside <paramref name="sourceError" />, such as the error a
    ///     clock's time tier admits outside the shared allowance, projects it with <see cref="Project" /> and these two
    ///     values; only <paramref name="sourceError" /> is held to the allowance here.
    /// </remarks>
    /// <exception cref="NotSupportedException">Finite Float32 output or the reserved component error cannot be preserved.</exception>
    internal static ModelGltfNumericCurve Apply(ModelGltfNumericCurve source, ModelGltfPropertyMaterialProof proof,
        double sourceError, CancellationToken token, out double maximumError, out double amplification,
        out double storageError)
    {
        token.ThrowIfCancellationRequested();
        if (source.Width != proof.Width || !double.IsFinite(sourceError) || sourceError < 0)
        {
            throw new InvalidDataException(
                "Property projection requires matching component widths and a finite nonnegative source error.");
        }

        var identity = true;
        amplification = 0;
        storageError = 0;
        for (var component = 0; component < source.Width; component++)
        {
            var map = proof.GetComponent(component);
            identity &= map.SourceMultiplier == 1 && map.Constant == 0;
            amplification = Math.Max(amplification, Math.Abs(map.SourceMultiplier));
        }

        maximumError = Project(sourceError, amplification, 0);
        if (!double.IsFinite(maximumError) || maximumError > ModelGltfPropertyCurves.StageAllowance)
        {
            throw new NotSupportedException(
                "Projected source error exceeds the shared curve/clock/affine component allowance.");
        }

        if (identity)
        {
            return source;
        }

        var cubic = source.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 3 : 1;
        var output = new float[source.Values.Count];
        double rounding = 0;
        for (var key = 0; key < source.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < source.Width; component++)
            {
                var map = proof.GetComponent(component);
                for (var part = 0; part < stride; part++)
                {
                    var offset = (key * stride + part) * source.Width + component;
                    var constant = !cubic || part == 1 ? map.Constant : 0;
                    var value = Map(Interval.Exact(source.Values[offset]), map.SourceMultiplier, constant);
                    var rounded = (float)value.Center();
                    if (!float.IsFinite(rounded))
                    {
                        throw new NotSupportedException(
                            "A projected material value or derivative exceeds finite Float32 storage.");
                    }

                    output[offset] = rounded;
                    if (!cubic || part == 1)
                    {
                        rounding = Math.Max(rounding, Difference(value, rounded));
                    }
                }
            }
        }

        if (cubic)
        {
            for (var key = 0; key + 1 < source.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                var third = (Interval.Exact(source.Times[key + 1]) - Interval.Exact(source.Times[key])) /
                            Interval.Exact(3);
                for (var component = 0; component < source.Width; component++)
                {
                    var offset = (key * 3 + 1) * source.Width + component;
                    var next = offset + 3 * source.Width;
                    var map = proof.GetComponent(component);
                    var first = Interval.Exact(source.Values[offset]) +
                                third * Interval.Exact(source.Values[offset + source.Width]);
                    var second = Interval.Exact(source.Values[next]) -
                                 third * Interval.Exact(source.Values[next - source.Width]);
                    var actualFirst = Interval.Exact(output[offset]) +
                                      third * Interval.Exact(output[offset + source.Width]);
                    var actualSecond = Interval.Exact(output[next]) -
                                       third * Interval.Exact(output[next - source.Width]);
                    rounding = Math.Max(rounding,
                        (Map(first, map.SourceMultiplier, map.Constant) - actualFirst).Magnitude());
                    rounding = Math.Max(rounding,
                        (Map(second, map.SourceMultiplier, map.Constant) - actualSecond).Magnitude());
                }
            }
        }

        storageError = rounding;
        maximumError = Project(sourceError, amplification, rounding);
        if (!double.IsFinite(maximumError) || maximumError > ModelGltfPropertyCurves.StageAllowance)
        {
            throw new NotSupportedException(
                "Projected property curves exceed their shared curve/clock/affine component allowance.");
        }

        return new ModelGltfNumericCurve(source.Times, output, source.Width, source.Interpolation);
    }

    /// <summary>Projects a source-domain error through the affine factors and adds the Float32 storage error.</summary>
    /// <param name="sourceError">A nonnegative source-domain component error.</param>
    /// <param name="amplification">The largest absolute source multiplier.</param>
    /// <param name="storageError">The Float32 affine storage error.</param>
    /// <returns>The outward-rounded output-domain error; exact zero stays zero.</returns>
    internal static double Project(double sourceError, double amplification, double storageError)
    {
        var amplified = sourceError == 0 || amplification == 0 ? 0 : Math.BitIncrement(sourceError * amplification);
        return amplified == 0 ? storageError :
            storageError == 0 ? amplified : Math.BitIncrement(amplified + storageError);
    }

    /// <summary>Encloses the exact affine expression, retaining exact identity and replacement cases.</summary>
    private static Interval Map(Interval source, double multiplier, double constant)
    {
        if (multiplier == 0)
        {
            return Interval.Exact(constant);
        }

        var product = multiplier == 1 ? source : source * Interval.Exact(multiplier);
        return constant == 0 ? product : product + Interval.Exact(constant);
    }

    /// <summary>Bounds Float32 value storage without assigning error to a retained exact scalar.</summary>
    private static double Difference(Interval value, float rounded)
    {
        return value.Low.Equals(rounded) && value.High.Equals(rounded)
            ? 0
            : (value - Interval.Exact(rounded)).Magnitude();
    }
}
