// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A display palette a PaletteEntries output reads, with the entries its default state overrides.</summary>
/// <remarks>
///     Entries are display RGBA8 bytes, used as stored (no gamma or bit-depth conversion). Overrides apply after the row
///     table and the post, as global hardware palette entries do; a state's <see cref="ScenePaletteLightState" /> replaces
///     this palette's overrides as a whole.
/// </remarks>
public sealed class ScenePaletteLightPalette
{
    /// <summary>Retains a palette.</summary>
    /// <param name="id">The nonblank palette id.</param>
    /// <param name="basePalette">The palette; at least one and at most 256 of its entries are read.</param>
    /// <param name="overrides">The default state's overriding entries by index, 0 to 255, or null.</param>
    /// <exception cref="ArgumentException">The id is blank, or the palette has no entries.</exception>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An override index is outside 0 to 255.</exception>
    public ScenePaletteLightPalette(string id, ScenePalette basePalette,
        IReadOnlyDictionary<int, ScenePaletteEntry>? overrides = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(basePalette);
        if (basePalette.Entries.Count == 0)
        {
            throw new ArgumentException("A palette light palette needs entries.", nameof(basePalette));
        }

        Id = id;
        Base = basePalette;
        Overrides = CopyOverrides(overrides, nameof(overrides));
    }

    /// <summary>The palette id.</summary>
    public string Id { get; }

    /// <summary>The palette.</summary>
    public ScenePalette Base { get; }

    /// <summary>The default state's overriding entries by index.</summary>
    public IReadOnlyDictionary<int, ScenePaletteEntry> Overrides { get; }

    /// <summary>Reads one entry under a set of overrides; an index past the palette shows opaque black.</summary>
    /// <param name="index">The index, 0 to 255.</param>
    /// <param name="overrides">The frame state's overrides of this palette.</param>
    /// <returns>The display entry, alpha forced to 255.</returns>
    public ScenePaletteEntry Entry(int index, IReadOnlyDictionary<int, ScenePaletteEntry> overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        if (overrides.TryGetValue(index, out var replaced))
        {
            return replaced with { A = 255 };
        }

        return index < Base.Entries.Count ? Base.Entries[index] with { A = 255 } : new ScenePaletteEntry(0, 0, 0, 255);
    }

    /// <summary>Copies and checks overrides.</summary>
    /// <param name="overrides">The overrides, or null.</param>
    /// <param name="parameterName">The parameter named by a failure.</param>
    /// <returns>The owned copy.</returns>
    internal static IReadOnlyDictionary<int, ScenePaletteEntry> CopyOverrides(
        IReadOnlyDictionary<int, ScenePaletteEntry>? overrides, string parameterName)
    {
        var copy = new SortedDictionary<int, ScenePaletteEntry>();
        foreach (var (index, entry) in overrides ?? new Dictionary<int, ScenePaletteEntry>())
        {
            if (index is < 0 or > 255)
            {
                throw new ArgumentOutOfRangeException(parameterName, "An override index is 0 to 255.");
            }

            copy.Add(index, entry);
        }

        return new ReadOnlyDictionary<int, ScenePaletteEntry>(copy);
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("palette");
        writer.WriteString(Id);
        var count = Math.Min(256, Base.Entries.Count);
        writer.WriteInt32(count);
        for (var index = 0; index < count; index++)
        {
            var entry = Base.Entries[index];
            writer.WriteInt32(entry.R | (entry.G << 8) | (entry.B << 16) | (entry.A << 24));
        }

        WriteOverrides(writer, Overrides);
    }

    /// <summary>Writes overrides in index order.</summary>
    /// <param name="writer">The digest writer.</param>
    /// <param name="overrides">The ordered overrides.</param>
    internal static void WriteOverrides(ScenePaletteLightCanonicalWriter writer,
        IReadOnlyDictionary<int, ScenePaletteEntry> overrides)
    {
        writer.WriteInt32(overrides.Count);
        foreach (var (index, entry) in overrides.OrderBy(static pair => pair.Key))
        {
            writer.WriteInt32(index);
            writer.WriteInt32(entry.R | (entry.G << 8) | (entry.B << 16) | (entry.A << 24));
        }
    }
}
