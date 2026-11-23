// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One light a palette light term reads, in engine units of its frame.</summary>
/// <remarks>
///     Values are float64 holding the consumer's exact values. Integer kinds floor the position and the radius;
///     QuadraticFalloff converts each value to float32 once (the evaluator and the shader share that model, round to
///     nearest per operation and truncation toward zero for every conversion to an integer).
/// </remarks>
public sealed class ScenePaletteLight
{
    /// <summary>Retains one light.</summary>
    /// <param name="position">The engine-frame position (Fixed) or offset from the uncorrected eye (Eye).</param>
    /// <param name="radius">The nonnegative radius r.</param>
    /// <param name="radiusSquared">The squared radius QuadraticFalloff tests; null computes r^2 in float64.</param>
    /// <param name="intensity">QuadraticFalloff's intensity I'.</param>
    /// <param name="slope">QuadraticFalloff's slope.</param>
    /// <param name="attachment">Fixed or Eye.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite or the radius is negative.</exception>
    public ScenePaletteLight(Vector3 position, double radius, double? radiusSquared = null, double intensity = 0,
        double slope = 0, ScenePaletteLightAttachment attachment = ScenePaletteLightAttachment.Fixed)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        if (!double.IsFinite(radius) || radius < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius));
        }

        var squared = radiusSquared ?? radius * radius;
        if (!double.IsFinite(squared) || squared < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radiusSquared));
        }

        if (!double.IsFinite(intensity))
        {
            throw new ArgumentOutOfRangeException(nameof(intensity));
        }

        if (!double.IsFinite(slope))
        {
            throw new ArgumentOutOfRangeException(nameof(slope));
        }

        if (!Enum.IsDefined(attachment))
        {
            throw new ArgumentOutOfRangeException(nameof(attachment));
        }

        Position = position;
        Radius = radius;
        RadiusSquared = squared;
        Intensity = intensity;
        Slope = slope;
        Attachment = attachment;
    }

    /// <summary>The engine-frame position, or the offset from the eye.</summary>
    public Vector3 Position { get; }

    /// <summary>The radius r.</summary>
    public double Radius { get; }

    /// <summary>The squared radius QuadraticFalloff tests.</summary>
    public double RadiusSquared { get; }

    /// <summary>QuadraticFalloff's intensity.</summary>
    public double Intensity { get; }

    /// <summary>QuadraticFalloff's slope.</summary>
    public double Slope { get; }

    /// <summary>Fixed or Eye.</summary>
    public ScenePaletteLightAttachment Attachment { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("light");
        writer.WriteVector3(Position);
        writer.WriteInt64(BitConverter.DoubleToInt64Bits(Radius));
        writer.WriteInt64(BitConverter.DoubleToInt64Bits(RadiusSquared));
        writer.WriteInt64(BitConverter.DoubleToInt64Bits(Intensity));
        writer.WriteInt64(BitConverter.DoubleToInt64Bits(Slope));
        writer.WriteInt32((int)Attachment);
    }
}
