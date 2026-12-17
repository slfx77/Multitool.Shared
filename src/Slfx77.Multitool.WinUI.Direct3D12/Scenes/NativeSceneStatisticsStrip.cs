// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The content of the Statistics strip over the top of a scene preview's viewport: the document name and what its
///     scene draws.
/// </summary>
/// <remarks>
///     The caption is the document name as the source spells it, its line breaks shown as spaces so the strip's text is
///     one paragraph; the counts are <c>SceneStatistics.Values</c> in the display language, a polite live region. Both
///     lie on <see cref="Strip" />, which trims the caption first and the counts only when they alone are too wide, and
///     offers a chevron while they do not fit on one line. Use on the owning UI thread.
/// </remarks>
internal sealed class NativeSceneStatisticsStrip
{
    private string _caption = "";
    private SceneDrawStatistics? _statistics;

    /// <summary>Creates the empty strip.</summary>
    /// <param name="scrimStyle">The shared overlay strip style for its background.</param>
    /// <exception cref="ArgumentNullException">The style is null.</exception>
    internal NativeSceneStatisticsStrip(Style scrimStyle)
    {
        ArgumentNullException.ThrowIfNull(scrimStyle);
        AutomationProperties.SetLiveSetting(Values, AutomationLiveSetting.Polite);
        Strip = new NativeSceneOverlayStrip(scrimStyle, false, Caption, Values, "SceneOverlay.Statistics",
            "SceneOverlay.ExpandStatistics", "SceneOverlay.CollapseStatistics");
    }

    /// <summary>Gets the strip the caption and the counts lie on, along the viewport's top edge.</summary>
    internal NativeSceneOverlayStrip Strip { get; }

    /// <summary>Gets the document name, which trims first.</summary>
    internal TextBlock Caption { get; } = new();

    /// <summary>Gets the counts: nodes, triangles and textures (<c>SceneStatistics.Values</c>).</summary>
    internal TextBlock Values { get; } = new();

    /// <summary>Gets whether the strip shows a scene's statistics.</summary>
    internal bool HasStatistics => _statistics is not null;

    /// <summary>Shows a scene's statistics beside the document name.</summary>
    /// <param name="caption">The document name, shown as the source spells it with each line break as a space.</param>
    /// <param name="statistics">The scene's counts.</param>
    /// <param name="localization">The window's language owner, or null for the shared English text.</param>
    /// <exception cref="ArgumentNullException">The caption or the statistics are null.</exception>
    internal void Show(string caption, SceneDrawStatistics statistics, LocalizationController? localization)
    {
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(statistics);
        _caption = caption.ReplaceLineEndings(" ");
        _statistics = statistics;
        Render(statistics, localization);
    }

    /// <summary>
    ///     Binds the strip's names and the shown statistics again through another language owner, as after a new
    ///     presenter binds.
    /// </summary>
    /// <param name="localization">The window's language owner, or null for the shared English text.</param>
    internal void Relocalize(LocalizationController? localization)
    {
        Strip.Localize(localization);
        if (_statistics is { } statistics)
        {
            Render(statistics, localization);
        }
    }

    /// <summary>Removes the statistics, leaving both lines empty.</summary>
    /// <param name="localization">The language owner the counts were bound through, or null.</param>
    internal void Clear(LocalizationController? localization)
    {
        _caption = "";
        _statistics = null;
        if (localization is null)
        {
            Caption.Text = "";
            Values.Text = "";
            return;
        }

        localization.SetRaw(Caption, TextBlock.TextProperty, "");
        localization.SetRaw(Values, TextBlock.TextProperty, "");
    }

    /// <summary>Writes the caption as raw text and binds the counts to the display language.</summary>
    /// <param name="statistics">The counts.</param>
    /// <param name="localization">The language owner, or null for the shared English text.</param>
    private void Render(SceneDrawStatistics statistics, LocalizationController? localization)
    {
        if (localization is null)
        {
            Caption.Text = _caption;
            Values.Text = Format(NativeSceneOverlayStage.Strings(null), statistics);
            return;
        }

        localization.SetRaw(Caption, TextBlock.TextProperty, _caption);
        localization.Bind(Values, TextBlock.TextProperty,
            _ => Format(NativeSceneOverlayStage.Strings(localization), statistics));
    }

    /// <summary>Formats the counts.</summary>
    /// <param name="strings">The shared catalog of the display language.</param>
    /// <param name="statistics">The counts.</param>
    /// <returns>The counts' text.</returns>
    private static string Format(IStringCatalog strings, SceneDrawStatistics statistics)
    {
        return strings.Format("SceneStatistics.Values", statistics.Nodes, statistics.Triangles, statistics.Textures);
    }
}
