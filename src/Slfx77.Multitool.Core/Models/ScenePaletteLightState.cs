// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One lighting state of an environment: scalar overrides, table and palette substitutions, disabled sets.</summary>
/// <remarks>
///     The environment's first state is its default. A frame draws in one state, chosen by the environment's selector at
///     the uncorrected eye, so every draw of the frame agrees; a state switch re-lights without new geometry.
/// </remarks>
public sealed class ScenePaletteLightState
{
    /// <summary>Retains a state.</summary>
    /// <param name="id">The nonblank state id.</param>
    /// <param name="scalars">Scalar overrides by id, or null.</param>
    /// <param name="tables">Table substitutions (program table id to drawn table id), or null.</param>
    /// <param name="paletteOverrides">Per palette id, overrides replacing that palette's own, or null.</param>
    /// <param name="disabledLightSets">Light set ids that contribute no light, or null.</param>
    /// <exception cref="ArgumentException">An id is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An override index is outside 0 to 255.</exception>
    public ScenePaletteLightState(string id, IReadOnlyDictionary<string, long>? scalars = null,
        IReadOnlyDictionary<string, string>? tables = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, ScenePaletteEntry>>? paletteOverrides = null,
        IEnumerable<string>? disabledLightSets = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var scalarCopy = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var (key, value) in scalars ?? new Dictionary<string, long>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key, nameof(scalars));
            scalarCopy.Add(key, value);
        }

        var tableCopy = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in tables ?? new Dictionary<string, string>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key, nameof(tables));
            ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(tables));
            tableCopy.Add(key, value);
        }

        var paletteCopy = new SortedDictionary<string, IReadOnlyDictionary<int, ScenePaletteEntry>>(
            StringComparer.Ordinal);
        foreach (var (key, value) in paletteOverrides ??
                                     new Dictionary<string, IReadOnlyDictionary<int, ScenePaletteEntry>>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key, nameof(paletteOverrides));
            paletteCopy.Add(key, ScenePaletteLightPalette.CopyOverrides(value, nameof(paletteOverrides)));
        }

        var disabled = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var set in disabledLightSets ?? [])
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(set, nameof(disabledLightSets));
            disabled.Add(set);
        }

        Id = id;
        Scalars = new ReadOnlyDictionary<string, long>(scalarCopy);
        Tables = new ReadOnlyDictionary<string, string>(tableCopy);
        PaletteOverrides = new ReadOnlyDictionary<string, IReadOnlyDictionary<int, ScenePaletteEntry>>(paletteCopy);
        DisabledLightSets = disabled;
    }

    /// <summary>The state id.</summary>
    public string Id { get; }

    /// <summary>Scalar overrides by id.</summary>
    public IReadOnlyDictionary<string, long> Scalars { get; }

    /// <summary>Table substitutions.</summary>
    public IReadOnlyDictionary<string, string> Tables { get; }

    /// <summary>Per palette id, the overrides replacing that palette's own.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<int, ScenePaletteEntry>> PaletteOverrides { get; }

    /// <summary>Light set ids that contribute no light.</summary>
    public IReadOnlySet<string> DisabledLightSets { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("state");
        writer.WriteString(Id);
        writer.WriteInt32(Scalars.Count);
        foreach (var (key, value) in Scalars)
        {
            writer.WriteString(key);
            writer.WriteInt64(value);
        }

        writer.WriteInt32(Tables.Count);
        foreach (var (key, value) in Tables)
        {
            writer.WriteString(key);
            writer.WriteString(value);
        }

        writer.WriteInt32(PaletteOverrides.Count);
        foreach (var (key, value) in PaletteOverrides)
        {
            writer.WriteString(key);
            ScenePaletteLightPalette.WriteOverrides(writer, value);
        }

        writer.WriteInt32(DisabledLightSets.Count);
        foreach (var set in DisabledLightSets)
        {
            writer.WriteString(set);
        }
    }
}
