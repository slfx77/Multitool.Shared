// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The final decode of a palette light program's code to display color.</summary>
public sealed class ScenePaletteLightOutput
{
    /// <summary>Retains an output stage.</summary>
    /// <param name="kind">The decode.</param>
    /// <param name="palette">The environment palette id for PaletteEntries; null otherwise.</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <exception cref="ArgumentOutOfRangeException">The kind is undefined.</exception>
    /// <exception cref="ArgumentException">A palette id is missing, blank or present for another kind.</exception>
    public ScenePaletteLightOutput(ScenePaletteLightOutputKind kind, string? palette = null,
        SceneMaterialRule? rule = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (kind == ScenePaletteLightOutputKind.PaletteEntries)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(palette);
        }
        else if (palette is not null)
        {
            throw new ArgumentException("Only PaletteEntries reads a palette.", nameof(palette));
        }

        Kind = kind;
        Palette = palette;
        Rule = rule;
    }

    /// <summary>The decode.</summary>
    public ScenePaletteLightOutputKind Kind { get; }

    /// <summary>The environment palette id, or null.</summary>
    public string? Palette { get; }

    /// <summary>The engine rule mapped, or null.</summary>
    public SceneMaterialRule? Rule { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("output");
        writer.WriteInt32((int)Kind);
        writer.WriteString(Palette);
        writer.WriteRule(Rule);
    }
}
