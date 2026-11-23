namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one declared mip level's source dimensions and aggregate presence without creating pixels.</summary>
/// <remarks>
///     Dimensions may remain unknown even for authored levels. Missing levels may retain expected dimensions.
///     Array-slice and cube-face completeness is not represented by this aggregate declaration.
/// </remarks>
public sealed class SceneTextureMip
{
    /// <summary>Creates immutable mip metadata without deriving dimensions from the level number.</summary>
    /// <param name="level">The nonnegative global source mip index; gaps are preserved by the descriptor.</param>
    /// <param name="presence">The reader's aggregate classification of the level.</param>
    /// <param name="width">The exact positive width if known.</param>
    /// <param name="height">The exact positive height if known.</param>
    /// <param name="depth">The exact positive depth if known.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The level is negative, presence is undefined, or a supplied dimension is
    ///     nonpositive.
    /// </exception>
    public SceneTextureMip(int level, SceneTextureMipPresence presence, int? width = null,
        int? height = null, int? depth = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        if (!Enum.IsDefined(presence))
        {
            throw new ArgumentOutOfRangeException(nameof(presence));
        }

        if (width is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        if (depth is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depth));
        }

        Level = level;
        Presence = presence;
        Width = width;
        Height = height;
        Depth = depth;
    }

    /// <summary>The exact global source mip index, never renumbered to fill gaps.</summary>
    public int Level { get; }

    /// <summary>The aggregate presence declaration; it does not assert completeness of every face or array slice.</summary>
    public SceneTextureMipPresence Presence { get; }

    /// <summary>The declared width, or null when unknown.</summary>
    public int? Width { get; }

    /// <summary>The declared height, or null when unknown.</summary>
    public int? Height { get; }

    /// <summary>The declared depth, or null when unknown.</summary>
    public int? Depth { get; }
}
