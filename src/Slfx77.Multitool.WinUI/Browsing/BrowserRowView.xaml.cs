// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presents a retained native browser row with a title, optional summary, chevron and rounded badge.</summary>
/// <remarks>
///     Adapts the owned AWE row layouts in src/AweMultitool/App/Tabs/ScriptsTab.xaml,
///     TexturesTab.xaml and ModelsTab.xaml at commit 0d7ae799576e872f588ea9acc6f8052835fb9fab.
///     This bounded owned layout adaptation and its newly authored dependency properties use the root 0BSD license;
///     existing gallery, imported source and dependency obligations are unchanged. The caller owns row identity,
///     selection, filtering, expansion commands, native slot content, localization, automation metadata and tooltips.
///     Assign display properties on the owning UI thread; updates never acquire or replace a browser source.
/// </remarks>
public sealed partial class BrowserRowView : UserControl
{
    /// <summary>Identifies the ordinary title text shown when no native title content is supplied.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(BrowserRowView), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the optional caption text; an empty caption has no row unless native content is supplied.</summary>
    public static readonly DependencyProperty SummaryProperty = DependencyProperty.Register(
        nameof(Summary), typeof(string), typeof(BrowserRowView),
        new PropertyMetadata(string.Empty, OnOptionalContentChanged));

    /// <summary>Identifies the optional badge text; an empty value removes its entire layout space.</summary>
    public static readonly DependencyProperty BadgeProperty = DependencyProperty.Register(
        nameof(Badge), typeof(string), typeof(BrowserRowView),
        new PropertyMetadata(string.Empty, OnOptionalContentChanged));

    /// <summary>Identifies the caller's chevron glyph without interpreting or changing expansion state.</summary>
    public static readonly DependencyProperty ChevronGlyphProperty = DependencyProperty.Register(
        nameof(ChevronGlyph), typeof(string), typeof(BrowserRowView), new PropertyMetadata(string.Empty));

    /// <summary>Identifies whether this occurrence displays the optional chevron and its adjacent gap.</summary>
    public static readonly DependencyProperty ChevronVisibilityProperty = DependencyProperty.Register(
        nameof(ChevronVisibility), typeof(Visibility), typeof(BrowserRowView),
        new PropertyMetadata(Visibility.Collapsed));

    /// <summary>Identifies the default title's overflow policy, initially character ellipsis.</summary>
    public static readonly DependencyProperty TitleTrimmingProperty = DependencyProperty.Register(
        nameof(TitleTrimming), typeof(TextTrimming), typeof(BrowserRowView),
        new PropertyMetadata(TextTrimming.CharacterEllipsis));

    /// <summary>Identifies the default caption's overflow policy, initially the untrimmed AWE caption layout.</summary>
    public static readonly DependencyProperty SummaryTrimmingProperty = DependencyProperty.Register(
        nameof(SummaryTrimming), typeof(TextTrimming), typeof(BrowserRowView), new PropertyMetadata(TextTrimming.None));

    /// <summary>Identifies native row padding, initially six effective pixels above and below the title/caption.</summary>
    public static readonly DependencyProperty RowPaddingProperty = DependencyProperty.Register(
        nameof(RowPadding), typeof(Thickness), typeof(BrowserRowView), new PropertyMetadata(new Thickness(0, 6, 0, 6)));

    /// <summary>Identifies optional caller-owned native content replacing the default title text.</summary>
    public static readonly DependencyProperty TitleContentProperty = DependencyProperty.Register(
        nameof(TitleContent), typeof(object), typeof(BrowserRowView),
        new PropertyMetadata(null, OnOptionalContentChanged));

    /// <summary>Identifies optional caller-owned native content replacing the default caption text.</summary>
    public static readonly DependencyProperty SummaryContentProperty = DependencyProperty.Register(
        nameof(SummaryContent), typeof(object), typeof(BrowserRowView),
        new PropertyMetadata(null, OnOptionalContentChanged));

    /// <summary>Creates the native row without subscribing to or acquiring any application workflow owner.</summary>
    public BrowserRowView()
    {
        InitializeComponent();
        UpdateOptionalContent();
    }

    /// <summary>The caller's title text; supplying <see cref="TitleContent" /> replaces only its presentation.</summary>
    public string Title
    {
        get => (string?)GetValue(TitleProperty) ?? string.Empty;
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The optional secondary caption; null or empty text removes the default caption line.</summary>
    public string Summary
    {
        get => (string?)GetValue(SummaryProperty) ?? string.Empty;
        set => SetValue(SummaryProperty, value);
    }

    /// <summary>The optional badge text; null or empty text removes its background and adjacent gap.</summary>
    public string Badge
    {
        get => (string?)GetValue(BadgeProperty) ?? string.Empty;
        set => SetValue(BadgeProperty, value);
    }

    /// <summary>The caller-selected expand/collapse glyph, displayed only when <see cref="ChevronVisibility" /> permits it.</summary>
    public string ChevronGlyph
    {
        get => (string?)GetValue(ChevronGlyphProperty) ?? string.Empty;
        set => SetValue(ChevronGlyphProperty, value);
    }

    /// <summary>The caller's chevron visibility; this control owns no expansion commands or child occurrences.</summary>
    public Visibility ChevronVisibility
    {
        get => (Visibility)GetValue(ChevronVisibilityProperty);
        set => SetValue(ChevronVisibilityProperty, value);
    }

    /// <summary>The default title's trimming policy; native <see cref="TitleContent" /> controls its own text behavior.</summary>
    public TextTrimming TitleTrimming
    {
        get => (TextTrimming)GetValue(TitleTrimmingProperty);
        set => SetValue(TitleTrimmingProperty, value);
    }

    /// <summary>The default caption's trimming policy; native <see cref="SummaryContent" /> controls its own text behavior.</summary>
    public TextTrimming SummaryTrimming
    {
        get => (TextTrimming)GetValue(SummaryTrimmingProperty);
        set => SetValue(SummaryTrimmingProperty, value);
    }

    /// <summary>The padding of the whole row, including caller-selected indentation for child occurrences.</summary>
    public Thickness RowPadding
    {
        get => (Thickness)GetValue(RowPaddingProperty);
        set => SetValue(RowPaddingProperty, value);
    }

    /// <summary>Optional native content replacing the title line without being disposed or localized by this control.</summary>
    public object? TitleContent
    {
        get => GetValue(TitleContentProperty);
        set => SetValue(TitleContentProperty, value);
    }

    /// <summary>Optional native content replacing and retaining the caption line even when <see cref="Summary" /> is empty.</summary>
    public object? SummaryContent
    {
        get => GetValue(SummaryContentProperty);
        set => SetValue(SummaryContentProperty, value);
    }

    /// <summary>Exposes the caller's row metadata as a group while retaining native text and slot-content peers.</summary>
    /// <returns>The shared row's accessible group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new BrowserRowViewAutomationPeer(this);
    }

    /// <summary>Updates only the native visibility of optional lines and adornments after a dependency-property change.</summary>
    /// <param name="target">The retained row receiving the new display value.</param>
    /// <param name="args">The completed property transition; neither value transfers ownership.</param>
    private static void OnOptionalContentChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        ((BrowserRowView)target).UpdateOptionalContent();
    }

    /// <summary>Shows native slot replacements and removes empty optional text without changing any browser state.</summary>
    private void UpdateOptionalContent()
    {
        if (TitleText is null || TitleHost is null || SummaryLine is null ||
            SummaryText is null || SummaryHost is null || BadgeBorder is null)
        {
            return;
        }

        TitleText.Visibility = TitleContent is null ? Visibility.Visible : Visibility.Collapsed;
        TitleHost.Visibility = TitleContent is null ? Visibility.Collapsed : Visibility.Visible;
        SummaryLine.Visibility = SummaryContent is not null || !string.IsNullOrEmpty(Summary)
            ? Visibility.Visible
            : Visibility.Collapsed;
        SummaryText.Visibility = SummaryContent is null ? Visibility.Visible : Visibility.Collapsed;
        SummaryHost.Visibility = SummaryContent is null ? Visibility.Collapsed : Visibility.Visible;
        BadgeBorder.Visibility = string.IsNullOrEmpty(Badge) ? Visibility.Collapsed : Visibility.Visible;
    }
}
