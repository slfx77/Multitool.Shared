// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>
///     The asset browser's three-column layout as it is persisted across sessions: the tree and preview column widths
///     and whether each side pane is collapsed. Kept free of WinUI types so the clamping and the settings round trip are
///     unit-testable without a GUI; the WinUI asset browser layout applies it to its columns.
///     <para>
///         Widths are clamped to <c>[minimum, <see cref="MaxWidth" />]</c> on every route in, so a settings file that was
///         edited by hand or written by a wider display can never restore a column narrower than its splitter allows. A
///         non-finite width is a programming error and throws; a non-numeric or non-positive stored value is ignored in
///         favor of the default.
///     </para>
///     <para>
///         The preview column follows the window at <see cref="DefaultPreviewWidth" /> until the user drags it
///         (<see cref="PreviewWidthChosen" />); only a dragged width is restored. A file written before the flag existed
///         stored the fixed first-launch width whether or not anyone dragged, so its exact <c>420</c> reads as not chosen.
///     </para>
///     <para>
///         Each setting is named <c>Browser.&lt;layout id&gt;.&lt;name&gt;</c> (<see cref="SettingKey" />); BMT's id
///         <c>Assets</c> gives the five keys BMT already stores.
///     </para>
/// </summary>
/// <param name="TreeWidth">The asset tree column's expanded width in DIPs.</param>
/// <param name="PreviewWidth">The preview column's expanded width in DIPs.</param>
/// <param name="TreeCollapsed">Whether the asset tree pane is collapsed to its strip.</param>
/// <param name="PreviewCollapsed">Whether the preview pane is collapsed to its strip.</param>
public sealed record AssetPaneLayout(double TreeWidth, double PreviewWidth, bool TreeCollapsed, bool PreviewCollapsed)
{
    /// <summary>The narrowest the asset tree column can be dragged, in DIPs.</summary>
    public const double TreeMinWidth = 180;

    /// <summary>The narrowest the gallery column can be squeezed, in DIPs; recorded here beside its siblings.</summary>
    public const double GalleryMinWidth = 240;

    /// <summary>The narrowest the preview column can be dragged, in DIPs.</summary>
    public const double PreviewMinWidth = 320;

    /// <summary>The widest either side column is ever restored to, in DIPs.</summary>
    public const double MaxWidth = 4096;

    /// <summary>The width of the strip a collapsed pane leaves behind, in DIPs.</summary>
    public const double StripWidth = 36;

    /// <summary>The asset tree column's width on first launch, in DIPs.</summary>
    public const double DefaultTreeWidth = 280;

    /// <summary>
    ///     The preview column's width before the first layout (the XAML width) and the width every save stored before
    ///     the <see cref="PreviewWidthChosenName" /> setting existed, in DIPs; once laid out, an undragged column takes
    ///     <see cref="DefaultPreviewWidth" />.
    /// </summary>
    public const double InitialPreviewWidth = 420;

    /// <summary>The gap between two neighboring columns, in DIPs; the three columns have two.</summary>
    public const double ColumnGap = 8;

    /// <summary>The setting name of <see cref="TreeWidth" />.</summary>
    public const string TreeWidthName = "TreeWidth";

    /// <summary>The setting name of <see cref="PreviewWidth" />.</summary>
    public const string PreviewWidthName = "PreviewWidth";

    /// <summary>The setting name of <see cref="TreeCollapsed" />.</summary>
    public const string TreeCollapsedName = "TreeCollapsed";

    /// <summary>The setting name of <see cref="PreviewCollapsed" />.</summary>
    public const string PreviewCollapsedName = "PreviewCollapsed";

    /// <summary>The setting name of <see cref="PreviewWidthChosen" />.</summary>
    public const string PreviewWidthChosenName = "PreviewWidthChosen";

    /// <summary>The layout on first launch: 280 and 420 DIPs, both panes expanded, the preview width not chosen.</summary>
    public static AssetPaneLayout Default { get; } = new(DefaultTreeWidth, InitialPreviewWidth, false, false);

    /// <summary>The asset tree column's expanded width in DIPs, clamped to its allowed range, also when set by <c>with</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A width set is NaN or infinite.</exception>
    public double TreeWidth
    {
        get;
        init => field = ClampWidth(value, TreeMinWidth, nameof(value));
    } = ClampWidth(TreeWidth, TreeMinWidth, nameof(TreeWidth));

    /// <summary>The preview column's expanded width in DIPs, clamped to its allowed range, also when set by <c>with</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A width set is NaN or infinite.</exception>
    public double PreviewWidth
    {
        get;
        init => field = ClampWidth(value, PreviewMinWidth, nameof(value));
    } = ClampWidth(PreviewWidth, PreviewMinWidth, nameof(PreviewWidth));

    /// <summary>
    ///     Whether the user dragged the preview column to <see cref="PreviewWidth" />; while false the column follows the
    ///     window at <see cref="DefaultPreviewWidth" /> and the stored width is not restored.
    /// </summary>
    public bool PreviewWidthChosen { get; init; }

    /// <summary>
    ///     Whether a layout identifier can name settings: 1 to 128 ASCII letters, digits, dots, hyphens or underscores,
    ///     the rule <see cref="BrowserViewSettings" /> applies to its browser identifiers.
    /// </summary>
    /// <param name="layoutId">The invariant identifier, such as <c>Assets</c>; display labels must not be used.</param>
    /// <returns>True when the identifier is accepted.</returns>
    public static bool IsValidLayoutId(string? layoutId)
    {
        if (string.IsNullOrWhiteSpace(layoutId) || layoutId.Length > 128)
        {
            return false;
        }

        foreach (var character in layoutId)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('.' or '-' or '_'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The stored name of one layout setting: <c>Browser.&lt;layout id&gt;.&lt;name&gt;</c>.</summary>
    /// <param name="layoutId">The layout's invariant identifier (<see cref="IsValidLayoutId" />).</param>
    /// <param name="name">One of the <c>*Name</c> constants.</param>
    /// <returns>The workflow-settings key, for example <c>Browser.Assets.TreeWidth</c>.</returns>
    /// <exception cref="ArgumentException">The identifier is not valid or the name is blank.</exception>
    public static string SettingKey(string layoutId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!IsValidLayoutId(layoutId))
        {
            throw new ArgumentException("Invalid layout setting identifier.", nameof(layoutId));
        }

        return "Browser." + layoutId + "." + name;
    }

    /// <summary>
    ///     Reads a layout out of stored settings. Each missing, unparseable, non-finite or non-positive value falls back
    ///     to <see cref="Default" />'s; a numeric width outside its range is clamped. Numbers are read in the invariant
    ///     culture only, so a locale-formatted <c>"1,5"</c> is garbage.
    /// </summary>
    /// <param name="values">The settings as stored; keys of other layouts and unknown keys are ignored.</param>
    /// <param name="layoutId">The layout's invariant identifier (<see cref="IsValidLayoutId" />).</param>
    /// <returns>The parsed, clamped layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values" /> is null.</exception>
    /// <exception cref="ArgumentException">The identifier is not valid.</exception>
    public static AssetPaneLayout Parse(IReadOnlyDictionary<string, string> values, string layoutId)
    {
        ArgumentNullException.ThrowIfNull(values);
        var previewWidthKey = SettingKey(layoutId, PreviewWidthName);
        return new AssetPaneLayout(
            ParseWidth(values, SettingKey(layoutId, TreeWidthName), TreeMinWidth, DefaultTreeWidth),
            ParseWidth(values, previewWidthKey, PreviewMinWidth, InitialPreviewWidth),
            ParseFlag(values, SettingKey(layoutId, TreeCollapsedName), Default.TreeCollapsed),
            ParseFlag(values, SettingKey(layoutId, PreviewCollapsedName), Default.PreviewCollapsed))
        {
            PreviewWidthChosen =
                ParsePreviewWidthChosen(values, SettingKey(layoutId, PreviewWidthChosenName), previewWidthKey)
        };
    }

    /// <summary>The five settings this layout persists, formatted in the invariant culture.</summary>
    /// <param name="layoutId">The layout's invariant identifier (<see cref="IsValidLayoutId" />).</param>
    /// <returns>A new dictionary of the five keys and their values.</returns>
    /// <exception cref="ArgumentException">The identifier is not valid.</exception>
    public IReadOnlyDictionary<string, string> ToSettings(string layoutId)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SettingKey(layoutId, TreeWidthName)] = TreeWidth.ToString(CultureInfo.InvariantCulture),
            [SettingKey(layoutId, PreviewWidthName)] = PreviewWidth.ToString(CultureInfo.InvariantCulture),
            [SettingKey(layoutId, TreeCollapsedName)] = TreeCollapsed ? "true" : "false",
            [SettingKey(layoutId, PreviewCollapsedName)] = PreviewCollapsed ? "true" : "false",
            [SettingKey(layoutId, PreviewWidthChosenName)] = PreviewWidthChosen ? "true" : "false"
        };
    }

    /// <summary>
    ///     The preview column's width while the user has not chosen one: half of the three columns, rounded down, at least
    ///     <see cref="PreviewMinWidth" /> and at most what leaves the gallery <see cref="GalleryMinWidth" /> beside the tree
    ///     and the two gaps (the preview minimum wins on a window too narrow for both).
    /// </summary>
    /// <param name="columnsWidth">The three-column grid's width in DIPs, gaps included.</param>
    /// <param name="treeWidth">The tree column's width in DIPs (its strip width while collapsed).</param>
    /// <returns>The width in DIPs, for example 600 for (1200, 280) and 364 for (900, 280).</returns>
    /// <exception cref="ArgumentOutOfRangeException">A width is NaN or infinite.</exception>
    public static double DefaultPreviewWidth(double columnsWidth, double treeWidth)
    {
        if (!double.IsFinite(columnsWidth))
        {
            throw new ArgumentOutOfRangeException(nameof(columnsWidth), columnsWidth,
                "The columns' width must be a finite number of DIPs.");
        }

        if (!double.IsFinite(treeWidth))
        {
            throw new ArgumentOutOfRangeException(nameof(treeWidth), treeWidth,
                "The tree column's width must be a finite number of DIPs.");
        }

        var half = Math.Floor(columnsWidth / 2);
        var galleryLimit = columnsWidth - treeWidth - 2 * ColumnGap - GalleryMinWidth;
        return Math.Max(PreviewMinWidth, Math.Min(half, galleryLimit));
    }

    /// <summary>
    ///     Whether a preview column's new width is the user's (a splitter drag) rather than the width the pane applied
    ///     itself: more than half a DIP from it, so layout rounding never reads as a choice.
    /// </summary>
    /// <param name="newWidth">The column's new width in DIPs.</param>
    /// <param name="appliedWidth">The width the pane last applied in DIPs.</param>
    /// <returns>True for a width the user chose.</returns>
    public static bool IsUserWidth(double newWidth, double appliedWidth)
    {
        return Math.Abs(newWidth - appliedWidth) > 0.5;
    }

    /// <summary>
    ///     The layout to keep after the tree pane took a new width: the width, clamped, when it is the user's drag; this
    ///     layout otherwise. A collapsed pane's strip, a non-finite or non-positive width, and a width the narrow-window
    ///     clamp forced are not the user's: the clamp only acts once the gallery sits at its minimum (within half a DIP),
    ///     so a wider gallery means the user dragged.
    /// </summary>
    /// <param name="width">The tree pane's new width in DIPs.</param>
    /// <param name="collapsed">Whether the tree pane is collapsed to its strip.</param>
    /// <param name="galleryWidth">The gallery column's current width in DIPs.</param>
    /// <returns>The layout with the dragged width, or this layout.</returns>
    public AssetPaneLayout AfterTreeResize(double width, bool collapsed, double galleryWidth)
    {
        return IsDraggedSize(width, collapsed, galleryWidth) ? WithTreeWidth(width) : this;
    }

    /// <summary>
    ///     The layout to keep after the preview pane took a new width: the width, clamped and chosen from now on, when it
    ///     is the user's drag; this layout otherwise. Besides the tree's exclusions, an unchosen preview's width within half
    ///     a DIP of the width the layout applied itself is not the user's, so the column keeps following the window.
    /// </summary>
    /// <param name="width">The preview pane's new width in DIPs.</param>
    /// <param name="collapsed">Whether the preview pane is collapsed to its strip.</param>
    /// <param name="galleryWidth">The gallery column's current width in DIPs.</param>
    /// <param name="appliedWidth">The preview width the layout last applied itself, in DIPs.</param>
    /// <returns>The layout with the dragged, chosen width, or this layout.</returns>
    public AssetPaneLayout AfterPreviewResize(double width, bool collapsed, double galleryWidth, double appliedWidth)
    {
        if (!IsDraggedSize(width, collapsed, galleryWidth) || (!PreviewWidthChosen && !IsUserWidth(width, appliedWidth)))
        {
            return this;
        }

        return WithChosenPreviewWidth(width);
    }

    /// <summary>A copy with the tree column at <paramref name="width" />, clamped to its range.</summary>
    /// <param name="width">The dragged width in DIPs.</param>
    /// <returns>The changed copy.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width" /> is NaN or infinite.</exception>
    public AssetPaneLayout WithTreeWidth(double width)
    {
        return this with { TreeWidth = ClampWidth(width, TreeMinWidth, nameof(width)) };
    }

    /// <summary>A copy with the preview column at <paramref name="width" />, clamped to its range.</summary>
    /// <param name="width">The width in DIPs.</param>
    /// <returns>The changed copy; whether the width is chosen is unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width" /> is NaN or infinite.</exception>
    public AssetPaneLayout WithPreviewWidth(double width)
    {
        return this with { PreviewWidth = ClampWidth(width, PreviewMinWidth, nameof(width)) };
    }

    /// <summary>A copy with the preview column at a width the user dragged it to, clamped, and kept from now on.</summary>
    /// <param name="width">The dragged width in DIPs.</param>
    /// <returns>The changed copy, with <see cref="PreviewWidthChosen" /> set.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width" /> is NaN or infinite.</exception>
    public AssetPaneLayout WithChosenPreviewWidth(double width)
    {
        return WithPreviewWidth(width) with { PreviewWidthChosen = true };
    }

    /// <summary>A copy with the tree pane collapsed or expanded.</summary>
    /// <param name="collapsed">True for the strip, false for the expanded pane.</param>
    /// <returns>The changed copy.</returns>
    public AssetPaneLayout WithTreeCollapsed(bool collapsed)
    {
        return this with { TreeCollapsed = collapsed };
    }

    /// <summary>A copy with the preview pane collapsed or expanded.</summary>
    /// <param name="collapsed">True for the strip, false for the expanded pane.</param>
    /// <returns>The changed copy.</returns>
    public AssetPaneLayout WithPreviewCollapsed(bool collapsed)
    {
        return this with { PreviewCollapsed = collapsed };
    }

    /// <summary>Clamps a finite width into its column's range.</summary>
    /// <param name="width">The width in DIPs.</param>
    /// <param name="minimum">The column's minimum.</param>
    /// <param name="paramName">The caller's parameter, named in the exception.</param>
    /// <returns>The width within <c>[minimum, <see cref="MaxWidth" />]</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is NaN or infinite.</exception>
    private static double ClampWidth(double width, double minimum, string paramName)
    {
        if (!double.IsFinite(width))
        {
            throw new ArgumentOutOfRangeException(paramName, width, "A pane width must be a finite number of DIPs.");
        }

        return Math.Clamp(width, minimum, MaxWidth);
    }

    /// <summary>Whether a side pane's new size can be a drag: expanded, a usable width, and the gallery above its minimum.</summary>
    /// <param name="width">The pane's new width in DIPs.</param>
    /// <param name="collapsed">Whether the pane is collapsed to its strip.</param>
    /// <param name="galleryWidth">The gallery column's current width in DIPs.</param>
    /// <returns>False for a strip, an unusable width or a clamp-forced width.</returns>
    private static bool IsDraggedSize(double width, bool collapsed, double galleryWidth)
    {
        if (collapsed || !double.IsFinite(width) || width <= 0 || galleryWidth <= GalleryMinWidth + 0.5)
        {
            return false;
        }

        return true;
    }

    /// <summary>Reads one stored width, clamped, or the fallback for a missing or unusable value.</summary>
    /// <param name="values">The settings as stored.</param>
    /// <param name="key">The width's key.</param>
    /// <param name="minimum">The column's minimum.</param>
    /// <param name="fallback">The value for a missing, unparseable, non-finite or non-positive width.</param>
    /// <returns>The width in DIPs.</returns>
    private static double ParseWidth(IReadOnlyDictionary<string, string> values, string key, double minimum,
        double fallback)
    {
        if (!values.TryGetValue(key, out var text) ||
            !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var width) ||
            !double.IsFinite(width) || width <= 0)
        {
            return fallback;
        }

        return Math.Clamp(width, minimum, MaxWidth);
    }

    /// <summary>Reads one stored flag, case-insensitively, or the fallback for a missing or unparseable value.</summary>
    /// <param name="values">The settings as stored.</param>
    /// <param name="key">The flag's key.</param>
    /// <param name="fallback">The value for a missing or unparseable flag.</param>
    /// <returns>The flag.</returns>
    private static bool ParseFlag(IReadOnlyDictionary<string, string> values, string key, bool fallback)
    {
        return values.TryGetValue(key, out var text) && bool.TryParse(text, out var flag) ? flag : fallback;
    }

    /// <summary>
    ///     The stored choice flag; without it (a file from before the flag), a stored preview width other than exactly the
    ///     old first-launch text <c>420</c> was a drag, since every save wrote the width, dragged or not.
    /// </summary>
    /// <param name="values">The settings as stored.</param>
    /// <param name="flagKey">The choice flag's key.</param>
    /// <param name="widthKey">The preview width's key.</param>
    /// <returns>Whether the stored preview width is the user's.</returns>
    private static bool ParsePreviewWidthChosen(IReadOnlyDictionary<string, string> values, string flagKey,
        string widthKey)
    {
        if (values.TryGetValue(flagKey, out var flagText) && bool.TryParse(flagText, out var chosen))
        {
            return chosen;
        }

        if (!values.TryGetValue(widthKey, out var widthText) ||
            string.Equals(widthText, InitialPreviewWidth.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal))
        {
            return false;
        }

        // A width that never parsed was never restored, so it was never a choice either.
        return double.IsFinite(ParseWidth(values, widthKey, PreviewMinWidth, double.NaN));
    }
}
