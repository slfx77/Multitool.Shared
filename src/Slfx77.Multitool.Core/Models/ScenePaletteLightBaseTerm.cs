// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One summand of a palette light row's base: a value shifted left.</summary>
/// <remarks>The base is the sum of its terms, capped by the row's BaseMaximum before any term is added.</remarks>
public sealed class ScenePaletteLightBaseTerm
{
    /// <summary>The largest left shift.</summary>
    public const int MaximumShift = 16;

    /// <summary>Retains one shifted value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="shift">The left shift, 0 to 16.</param>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The shift is outside its range.</exception>
    public ScenePaletteLightBaseTerm(ScenePaletteLightValue value, int shift = 0)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(shift);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(shift, MaximumShift);
        Value = value;
        Shift = shift;
    }

    /// <summary>The value.</summary>
    public ScenePaletteLightValue Value { get; }

    /// <summary>The left shift.</summary>
    public int Shift { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("base");
        Value.Write(writer);
        writer.WriteInt32(Shift);
    }
}
