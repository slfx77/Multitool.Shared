// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Selects an environment state per frame from the uncorrected eye's engine coordinate.</summary>
/// <remarks>
///     The state applies when the eye's engine coordinate on the axis is strictly greater than the height; otherwise the
///     default state applies (an eye exactly at the height draws the default). Evaluated once per frame.
/// </remarks>
public sealed class ScenePaletteLightStateSelector
{
    /// <summary>Retains a selector.</summary>
    /// <param name="axis">The engine axis.</param>
    /// <param name="height">The height in engine units.</param>
    /// <param name="state">The nonblank id of the state chosen above the height.</param>
    /// <exception cref="ArgumentOutOfRangeException">The axis is undefined.</exception>
    /// <exception cref="ArgumentException">The state id is blank.</exception>
    public ScenePaletteLightStateSelector(ScenePaletteLightAxis axis, long height, string state)
    {
        if (!Enum.IsDefined(axis))
        {
            throw new ArgumentOutOfRangeException(nameof(axis));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        Axis = axis;
        Height = height;
        State = state;
    }

    /// <summary>The engine axis.</summary>
    public ScenePaletteLightAxis Axis { get; }

    /// <summary>The height in engine units.</summary>
    public long Height { get; }

    /// <summary>The state chosen strictly above the height.</summary>
    public string State { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("selector");
        writer.WriteInt32((int)Axis);
        writer.WriteInt64(Height);
        writer.WriteString(State);
    }
}
