namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Allocations for one source identity's color, data and optional original-component views.</summary>
/// <param name="Primary">The resource using the requested color chain or sole requested data chain.</param>
/// <param name="Data">A separate linear-data chain when its prepared levels differ.</param>
/// <param name="Components">One original level-zero resource only when neither existing resource retains that level.</param>
/// <param name="ComponentsUseData">Whether the component view borrows the data resource instead of the primary.</param>
/// <remarks>Views may share a resource only when they retain the same immutable prepared level object.</remarks>
internal readonly record struct SceneTexturePlan(
    SceneTextureAllocation Primary,
    SceneTextureAllocation? Data,
    SceneTextureAllocation? Components = null,
    bool ComponentsUseData = false)
{
    /// <summary>Gets the separate color/data aliases needed to expose only level zero from this plan's resources.</summary>
    /// <remarks>One-level views reuse their original descriptors; sharing one resource still needs two role descriptors.</remarks>
    internal int LevelZeroViewCount =>
        (Primary.Mips.Count > 1 ? 1 : 0) + ((Data ?? Primary).Mips.Count > 1 ? 1 : 0);

    /// <summary>Enumerates each actual resource once, in its native creation and upload order.</summary>
    internal IEnumerable<SceneTextureAllocation> Allocations
    {
        get
        {
            yield return Primary;
            if (Data is { } data)
            {
                yield return data;
            }

            if (Components is { } components)
            {
                yield return components;
            }
        }
    }

    /// <summary>Retains original prepared components independently of display-chain level-zero rewrites.</summary>
    /// <param name="original">The primary level zero from the declared graph for this exact image identity.</param>
    /// <param name="preflight">Queries one original-level allocation only if neither existing resource can be shared.</param>
    /// <returns>The same color/data plans with a shared or separately charged component source.</returns>
    /// <exception cref="ArgumentNullException">An original level or preflight callback is null.</exception>
    /// <exception cref="InvalidOperationException">The original dimensions/format or returned allocation identity differs.</exception>
    internal SceneTexturePlan WithComponentLevelZero(SceneTextureLevel original,
        Func<SceneTextureLevel, SceneTextureAllocation> preflight)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(preflight);
        var first = Primary.Levels[0];
        if (first.Width != original.Width || first.Height != original.Height ||
            first.IsLinearFloat != original.IsLinearFloat)
        {
            throw new InvalidOperationException("The component level differs from its image dimensions or format.");
        }

        if (ReferenceEquals(first, original))
        {
            return new SceneTexturePlan(Primary, Data);
        }

        if (Data is { } data && ReferenceEquals(data.Levels[0], original))
        {
            return new SceneTexturePlan(Primary, Data, ComponentsUseData: true);
        }

        var components = preflight(original);
        if (components.ImageIndex != Primary.ImageIndex || components.Levels.Count != 1 ||
            !ReferenceEquals(components.Levels[0], original))
        {
            throw new InvalidOperationException("The component allocation differs from its original prepared level.");
        }

        return new SceneTexturePlan(Primary, Data, components);
    }
}
