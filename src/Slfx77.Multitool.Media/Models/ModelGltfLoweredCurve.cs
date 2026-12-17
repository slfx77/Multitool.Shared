// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the glTF lowered-curve API while sharing its evaluation with the destination-neutral clock kernel.</summary>
internal sealed class ModelGltfLoweredCurve
{
    /// <summary>Borrows lowered keys and selects glTF spherical interpolation for LINEAR rotations.</summary>
    internal ModelGltfLoweredCurve(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool rotation)
    {
        Core = new SceneLoweredCurve(times, values, width, interpolation, rotation);
    }

    /// <summary>The shared evaluator, preserving the borrowed source buffers.</summary>
    internal SceneLoweredCurve Core { get; }

    /// <summary>The complete component width.</summary>
    internal int Width => Core.Width;

    /// <summary>The lowered interpolation policy.</summary>
    internal SceneInterpolation Interpolation => Core.Interpolation;

    /// <summary>The original number of keys.</summary>
    internal int Count => Core.Count;

    /// <summary>Returns the exact stored key time.</summary>
    internal double Time(int key)
    {
        return Core.Time(key);
    }

    /// <summary>Returns the exact stored value component.</summary>
    internal double Component(int key, int component)
    {
        return Core.Component(key, component);
    }

    /// <summary>Returns the original per-second cubic tangent, or zero for other policies.</summary>
    internal double TangentComponent(int key, int component, bool outgoing)
    {
        return Core.TangentComponent(key, component, outgoing);
    }

    /// <summary>Finds the first key strictly after the source time.</summary>
    internal int UpperBound(double seconds)
    {
        return Core.UpperBound(seconds);
    }

    /// <summary>Copies one original key value.</summary>
    internal void KeyValue(int key, Span<double> destination)
    {
        Core.KeyValue(key, destination);
    }

    /// <summary>Copies one original cubic tangent, or zeros for other policies.</summary>
    internal void KeyTangent(int key, bool outgoing, Span<double> destination)
    {
        Core.KeyTangent(key, outgoing, destination);
    }

    /// <summary>Evaluates the approached one-sided value with the shared unchanged arithmetic.</summary>
    internal void Value(double seconds, bool fromBelow, Span<double> destination)
    {
        Core.Value(seconds, fromBelow, destination);
    }

    /// <summary>Evaluates the approached one-sided derivative per source second.</summary>
    internal void Derivative(double seconds, bool fromBelow, Span<double> destination)
    {
        Core.Derivative(seconds, fromBelow, destination);
    }
}
