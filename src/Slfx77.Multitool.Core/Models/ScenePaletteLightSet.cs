// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>A list of lights palette light terms read by id, with an optional strict range from the eye.</summary>
public sealed class ScenePaletteLightSet
{
    /// <summary>The most lights one set holds.</summary>
    public const int MaximumLights = 4096;

    /// <summary>Retains a light set.</summary>
    /// <param name="id">The nonblank set id.</param>
    /// <param name="lights">At most 4,096 lights, in visiting order.</param>
    /// <param name="eyeRange">
    ///     Optional strict range: a light is visited only when its octagonal distance from the uncorrected eye on the
    ///     engine X and Z axes, max(|dx|, |dz|) + floor(min(|dx|, |dz|) / 4) over floored coordinates, is below it.
    /// </param>
    /// <exception cref="ArgumentException">The id is blank, a light is null or there are too many lights.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The eye range is negative.</exception>
    public ScenePaletteLightSet(string id, IEnumerable<ScenePaletteLight> lights, long? eyeRange = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(lights);
        var copy = lights.Take(MaximumLights + 1).ToArray();
        if (copy.Length > MaximumLights || copy.Any(static light => light is null))
        {
            throw new ArgumentException("A light set holds at most 4,096 non-null lights.", nameof(lights));
        }

        if (eyeRange is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eyeRange));
        }

        Id = id;
        Lights = Array.AsReadOnly(copy);
        EyeRange = eyeRange;
    }

    /// <summary>The set id.</summary>
    public string Id { get; }

    /// <summary>The lights, in visiting order.</summary>
    public IReadOnlyList<ScenePaletteLight> Lights { get; }

    /// <summary>The strict octagonal range from the eye, or null for every light.</summary>
    public long? EyeRange { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("set");
        writer.WriteString(Id);
        writer.WriteNullableInt64(EyeRange);
        writer.WriteInt32(Lights.Count);
        foreach (var light in Lights)
        {
            light.Write(writer);
        }
    }
}
