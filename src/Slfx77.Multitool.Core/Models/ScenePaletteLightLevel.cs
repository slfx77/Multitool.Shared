// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The view-depth rule that selects a post stage's table row or level; its factory names its kind.</summary>
/// <remarks>
///     Parameters are literals or environment scalars (never inputs), so a state switch can change a haze without new
///     geometry. z is the engine view depth: the distance along the uncorrected camera's forward axis, times the
///     environment's engine scale.
/// </remarks>
public sealed class ScenePaletteLightLevel
{
    /// <summary>Starts a level of one kind.</summary>
    /// <param name="kind">The post kind this level serves.</param>
    private ScenePaletteLightLevel(ScenePaletteLightPostKind kind)
    {
        Kind = kind;
    }

    /// <summary>The post kind this level serves.</summary>
    public ScenePaletteLightPostKind Kind { get; }

    /// <summary>IndexRemapByPointer: the byte offset at the start depth.</summary>
    public ScenePaletteLightValue? BaseOffset { get; private init; }

    /// <summary>IndexRemapByPointer: the bytes the pointer moves per engine unit of depth beyond the start.</summary>
    public ScenePaletteLightValue? BytesPerUnit { get; private init; }

    /// <summary>IndexRemapByPointer and ChannelTables: the depth at or below which no post applies; ChannelTables -1 disables.</summary>
    public ScenePaletteLightValue? Start { get; private init; }

    /// <summary>IndexRemapByPointer: how the table is read at the pointer.</summary>
    public ScenePaletteLightPointerAlignment Alignment { get; private init; }

    /// <summary>ChannelTables: the depth at or beyond which level 0 applies.</summary>
    public ScenePaletteLightValue? Far { get; private init; }

    /// <summary>ChannelTables: the bias added to the truncated fog value.</summary>
    public ScenePaletteLightValue? Bias { get; private init; }

    /// <summary>ChannelTables: the mask applied to the fog value.</summary>
    public ScenePaletteLightValue? Mask { get; private init; }

    /// <summary>ChannelTables: the right shift from the masked fog value to the level.</summary>
    public ScenePaletteLightValue? LevelShift { get; private init; }

    /// <summary>PackedCodes: the largest level.</summary>
    public ScenePaletteLightValue? LevelMaximum { get; private init; }

    /// <summary>PackedCodes: the depth multiplier S.</summary>
    public ScenePaletteLightValue? Scale { get; private init; }

    /// <summary>
    ///     A pointer that starts at BaseOffset and moves BytesPerUnit (floor(z) - Start) bytes toward the table's
    ///     start for z beyond Start; an address outside the table is clamped to it.
    /// </summary>
    /// <param name="baseOffset">The byte offset at the start depth.</param>
    /// <param name="bytesPerUnit">The bytes per engine unit.</param>
    /// <param name="start">The start depth.</param>
    /// <param name="alignment">How the table is read at the pointer.</param>
    /// <returns>The level rule.</returns>
    /// <exception cref="ArgumentNullException">A value is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The alignment is undefined.</exception>
    public static ScenePaletteLightLevel DepthPointer(ScenePaletteLightValue baseOffset,
        ScenePaletteLightValue bytesPerUnit, ScenePaletteLightValue start, ScenePaletteLightPointerAlignment alignment)
    {
        ArgumentNullException.ThrowIfNull(baseOffset);
        ArgumentNullException.ThrowIfNull(bytesPerUnit);
        ArgumentNullException.ThrowIfNull(start);
        if (!Enum.IsDefined(alignment))
        {
            throw new ArgumentOutOfRangeException(nameof(alignment));
        }

        return new ScenePaletteLightLevel(ScenePaletteLightPostKind.IndexRemapByPointer)
        {
            BaseOffset = baseOffset, BytesPerUnit = bytesPerUnit, Start = start, Alignment = alignment
        };
    }

    /// <summary>
    ///     A fog level on a constant-depth span: none at z &lt;= Start, level 0 at z &gt;= Far, else
    ///     ((trunc(k (Start - z)) + Bias) &amp; Mask) &gt;&gt; LevelShift with k = 3840 / (Far - Start), in float32; no
    ///     post at all when Start is -1 or not below Far.
    /// </summary>
    /// <param name="start">The start depth.</param>
    /// <param name="far">The far depth.</param>
    /// <param name="bias">The bias.</param>
    /// <param name="mask">The mask.</param>
    /// <param name="levelShift">The right shift.</param>
    /// <returns>The level rule.</returns>
    /// <exception cref="ArgumentNullException">A value is null.</exception>
    public static ScenePaletteLightLevel Fog(ScenePaletteLightValue start, ScenePaletteLightValue far,
        ScenePaletteLightValue bias, ScenePaletteLightValue mask, ScenePaletteLightValue levelShift)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(far);
        ArgumentNullException.ThrowIfNull(bias);
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentNullException.ThrowIfNull(levelShift);
        return new ScenePaletteLightLevel(ScenePaletteLightPostKind.ChannelTables)
        {
            Start = start, Far = far, Bias = bias, Mask = mask, LevelShift = levelShift
        };
    }

    /// <summary>A packed level min(LevelMaximum, (floor(z) S) &gt;&gt; LevelShift), never below zero.</summary>
    /// <param name="levelMaximum">The largest level.</param>
    /// <param name="scale">S.</param>
    /// <param name="levelShift">The right shift.</param>
    /// <returns>The level rule.</returns>
    /// <exception cref="ArgumentNullException">A value is null.</exception>
    public static ScenePaletteLightLevel Packed(ScenePaletteLightValue levelMaximum, ScenePaletteLightValue scale,
        ScenePaletteLightValue levelShift)
    {
        ArgumentNullException.ThrowIfNull(levelMaximum);
        ArgumentNullException.ThrowIfNull(scale);
        ArgumentNullException.ThrowIfNull(levelShift);
        return new ScenePaletteLightLevel(ScenePaletteLightPostKind.PackedCodes)
        {
            LevelMaximum = levelMaximum, Scale = scale, LevelShift = levelShift
        };
    }

    /// <summary>The values this level reads, in a fixed member order.</summary>
    /// <returns>The values, excluding null members.</returns>
    public IEnumerable<ScenePaletteLightValue> Values()
    {
        ScenePaletteLightValue?[] values =
            [BaseOffset, BytesPerUnit, Start, Far, Bias, Mask, LevelShift, LevelMaximum, Scale];
        foreach (var value in values)
        {
            if (value is not null)
            {
                yield return value;
            }
        }
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("level");
        writer.WriteInt32((int)Kind);
        writer.WriteInt32((int)Alignment);
        ScenePaletteLightValue?[] values =
            [BaseOffset, BytesPerUnit, Start, Far, Bias, Mask, LevelShift, LevelMaximum, Scale];
        foreach (var value in values)
        {
            if (value is null)
            {
                writer.WriteString(null);
            }
            else
            {
                value.Write(writer);
            }
        }
    }
}
