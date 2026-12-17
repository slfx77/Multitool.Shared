// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>An optional haze or fog stage applied to the row table's result, in that table's own code domain.</summary>
/// <remarks>
///     The table id is mapped through the frame's state, so a state can switch the haze. Pixel posts evaluate at every
///     pixel's view depth; Instance posts once per drawn instance at the evaluation point's view depth.
/// </remarks>
public sealed class ScenePaletteLightPost
{
    /// <summary>Retains a post stage.</summary>
    /// <param name="table">The nonblank environment table id.</param>
    /// <param name="level">The level rule; its kind is the post's kind.</param>
    /// <param name="evaluation">Pixel or Instance.</param>
    /// <exception cref="ArgumentException">The table id is blank.</exception>
    /// <exception cref="ArgumentNullException">The level is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The evaluation is neither Pixel nor Instance.</exception>
    public ScenePaletteLightPost(string table, ScenePaletteLightLevel level,
        ScenePaletteLightEvaluation evaluation = ScenePaletteLightEvaluation.Pixel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        ArgumentNullException.ThrowIfNull(level);
        if (evaluation is not (ScenePaletteLightEvaluation.Pixel or ScenePaletteLightEvaluation.Instance))
        {
            throw new ArgumentOutOfRangeException(nameof(evaluation), "A post evaluates per Pixel or per Instance.");
        }

        Table = table;
        Level = level;
        Evaluation = evaluation;
    }

    /// <summary>The post's arithmetic, the level's kind.</summary>
    public ScenePaletteLightPostKind Kind => Level.Kind;

    /// <summary>The environment table id, mapped through the frame's state.</summary>
    public string Table { get; }

    /// <summary>The level rule.</summary>
    public ScenePaletteLightLevel Level { get; }

    /// <summary>Pixel or Instance.</summary>
    public ScenePaletteLightEvaluation Evaluation { get; }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("post");
        writer.WriteString(Table);
        writer.WriteInt32((int)Evaluation);
        Level.Write(writer);
    }
}
