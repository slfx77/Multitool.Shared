// SPDX-License-Identifier: 0BSD

using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     One overlay strip of a scene preview: one line of text on the darkened scrim, with a chevron that shows every
///     line while the text would need more than one.
/// </summary>
/// <remarks>
///     <para>
///         The strip lays out a lead segment (the document name or the controls help) and an optional trail (the
///         counts) by the one-line rule of <see cref="SceneOverlayStripLayout" />, decided in each measure from the
///         width and height it is offered: its width less the padding, against the segments' natural one-line width.
///         While the text fits, the lead starts at the padding and the trail ends there, no chevron shows, and each
///         segment is laid out with the line's spare width beside it, never at exactly its own rounded width, so text
///         the rule calls fitting cannot show an ellipsis. While it overflows, the text makes room for a chevron at its
///         trailing end and is cut: the lead trims first, and a lead narrower than the chevron is left out; counts that
///         still fit stay whole. So the chevron shows exactly when the text is cut. The chevron expands the strip to
///         every line, at most the height it is offered and never less than one line, and collapses it again; where
///         only one line fits, a press only records the state for when the strip has room. A strip along the bottom
///         edge grows upward and keeps its chevron on its last line; a strip along the top keeps it on its first. The
///         glyph points where the strip will move, and the chevron's tooltip names its action and repeats the strip's
///         whole text, which a line or the height limit may cut. The trail's lines end at the text's trailing end.
///     </para>
///     <para>
///         Only the chevron takes input: the scrim and the text are not hit-testable and the strip has no background,
///         so a press on the text reaches whatever lies beneath. Each segment's text change measures the strip again.
///         The measure is the only writer of the segments' wrapping and line limits and of the chevron's visibility,
///         each set only when it differs, so a second pass sets nothing. A chevron that holds keyboard focus when the
///         text starts to fit stays for one more pass, while a dispatcher callback gives focus to
///         <see cref="FocusFallback" /> programmatically, unless the text overflows again first. Dark-theme text and
///         chevron on the shared scrim (<c>MultitoolSceneOverlayStripStyle</c>); the high-contrast theme uses the
///         system colors. After <see cref="Release" /> the strip rewrites no name or tooltip until it is localized
///         again. Owns no native resource; use on the owning UI thread.
///     </para>
/// </remarks>
internal sealed class NativeSceneOverlayStrip : Panel
{
    /// <summary>The Segoe Fluent Icons chevron pointing down.</summary>
    private const string ChevronDownGlyph = "";

    /// <summary>The Segoe Fluent Icons chevron pointing up.</summary>
    private const string ChevronUpGlyph = "";

    /// <summary>The chevron glyph's font size, compact like the map legend's chevron.</summary>
    private const double ChevronGlyphSize = 12;

    /// <summary>Separates the lines of the chevron's tooltip: its action, then each non-empty segment.</summary>
    private const char ToolTipLineBreak = '\n';

    private readonly bool _bottomEdge;
    private readonly string _collapseKey;
    private readonly string _expandKey;
    private readonly FontIcon _glyph = new() { FontSize = ChevronGlyphSize };
    private readonly TextBlock _lead;
    private readonly Border _scrim;
    private readonly string _titleKey;
    private readonly TextBlock? _trail;
    private double _chevronSize;
    private bool _expanded;
    private bool _focusHandOffQueued;
    private bool _focusReleased;
    private bool _handOffPending;
    private StripLayout _layout;
    private double _leadWidth;
    private LocalizationController? _localization;
    private bool _released;

    /// <summary>Creates a collapsed strip around existing segments; no source or device is opened.</summary>
    /// <param name="scrimStyle">The shared overlay strip style for the darkened background.</param>
    /// <param name="bottomEdge">Whether the strip lies along the viewport's bottom edge and grows upward.</param>
    /// <param name="lead">The segment at the start of the line, which trims first.</param>
    /// <param name="trail">The segment at the end of the line, or null for a strip with one segment.</param>
    /// <param name="titleKey">The shared key of the strip's accessible name.</param>
    /// <param name="expandKey">The shared key of the chevron's name and tooltip while the strip is collapsed.</param>
    /// <param name="collapseKey">The shared key of the chevron's name and tooltip while the strip is expanded.</param>
    /// <exception cref="ArgumentNullException">The style, the lead or a key is null.</exception>
    /// <remarks>The segments' automation identities and live settings are the caller's.</remarks>
    internal NativeSceneOverlayStrip(Style scrimStyle, bool bottomEdge, TextBlock lead, TextBlock? trail,
        string titleKey, string expandKey, string collapseKey)
    {
        ArgumentNullException.ThrowIfNull(scrimStyle);
        ArgumentNullException.ThrowIfNull(lead);
        ArgumentNullException.ThrowIfNull(titleKey);
        ArgumentNullException.ThrowIfNull(expandKey);
        ArgumentNullException.ThrowIfNull(collapseKey);
        _bottomEdge = bottomEdge;
        _lead = lead;
        _trail = trail;
        _titleKey = titleKey;
        _expandKey = expandKey;
        _collapseKey = collapseKey;
        _scrim = new Border { Style = scrimStyle, IsHitTestVisible = false };
        Chevron = new Button
        {
            MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch, Content = _glyph, Visibility = Visibility.Collapsed
        };
        RequestedTheme = ElementTheme.Dark;
        Children.Add(_scrim);
        Adopt(lead);
        if (trail is not null)
        {
            Adopt(trail);
            trail.TextAlignment = TextAlignment.End;
        }

        Children.Add(Chevron);
        Chevron.Click += OnChevronClick;
        Localize(null);
    }

    /// <summary>How the last measure laid out the text.</summary>
    private enum StripLayout
    {
        /// <summary>The text fits on one line at its natural width; no chevron.</summary>
        Fitting,

        /// <summary>The text overflows and is cut to one line beside the chevron.</summary>
        Trimmed,

        /// <summary>The text overflows and wraps over every line it may take beside the chevron.</summary>
        Expanded
    }

    /// <summary>Gets the chevron that expands and collapses the strip; collapsed while the text fits.</summary>
    internal Button Chevron { get; }

    /// <summary>Gets or sets whether the strip shows every line of overflowing text; false at first.</summary>
    /// <remarks>
    ///     Kept while the text fits, so the strip expands again once its text overflows again. Setting it changes the
    ///     chevron's glyph, name and tooltip and measures the strip again; the measure applies it.
    /// </remarks>
    internal bool IsExpanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value)
            {
                return;
            }

            _expanded = value;
            UpdateChevron();
            InvalidateMeasure();
        }
    }

    /// <summary>
    ///     Gets whether the chevron was shown at the last measure: the text overflowed, or a focused chevron stayed.
    /// </summary>
    internal bool Overflows { get; private set; }

    /// <summary>Gets the segments' natural one-line width at the last measure, with the spacing between them.</summary>
    internal double NaturalWidth { get; private set; }

    /// <summary>
    ///     Gets the width the text took at the last measure: the free width while fitting, else the trimmed width.
    /// </summary>
    internal double TextWidth { get; private set; }

    /// <summary>Gets the strip's one-line height at the last measure, the same with or without the chevron.</summary>
    internal double OneLineHeight { get; private set; }

    /// <summary>
    ///     Gets the height the strip laid out at the last measure: one line, or every line it may show expanded.
    /// </summary>
    internal double LayoutHeight { get; private set; }

    /// <summary>
    ///     Gets the lines an expanded strip could show under the height it was last offered; zero for no limit.
    /// </summary>
    internal int ExpandedLines { get; private set; }

    /// <summary>
    ///     Gets or sets the control that takes keyboard focus when a focused chevron must go: the mounted viewport.
    /// </summary>
    internal Func<Control?>? FocusFallback { get; set; }

    /// <summary>Gets the shared key of the chevron's action for the expansion state.</summary>
    private string ChevronKey => _expanded ? _collapseKey : _expandKey;

    /// <summary>Shows the strip's name and the chevron's name and tooltip in the window's display language.</summary>
    /// <param name="localization">The window's language owner, or null for the shared text.</param>
    /// <remarks>The owner is kept for the rebinding an expansion change needs, until <see cref="Release" />.</remarks>
    internal void Localize(LocalizationController? localization)
    {
        _localization = localization;
        _released = false;
        NativeSceneOverlayStage.Display(localization, this, AutomationProperties.NameProperty, _titleKey);
        UpdateChevron();
    }

    /// <summary>
    ///     Sets the strip's name and the chevron's name and tooltip raw at their current values through the kept
    ///     language owner, then forgets it, as the presenter retires; until the strip is localized again, an expansion
    ///     or text change updates only the glyph.
    /// </summary>
    internal void Release()
    {
        if (_localization is { } owner)
        {
            owner.SetRaw(this, AutomationProperties.NameProperty, AutomationProperties.GetName(this));
            owner.SetRaw(Chevron, AutomationProperties.NameProperty, AutomationProperties.GetName(Chevron));
            owner.SetRaw(Chevron, ToolTipService.ToolTipProperty, ToolTipService.GetToolTip(Chevron));
        }

        _localization = null;
        _released = true;
    }

    /// <summary>Exposes the strip as a named group around its text and its chevron.</summary>
    /// <returns>The strip's group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NativeSceneOverlayStripAutomationPeer(this);
    }

    /// <summary>Applies the one-line rule to the offered width and height limit.</summary>
    /// <param name="availableSize">The strip's width and, as its height, the limit of an expanded strip.</param>
    /// <returns>The offered width and the height the strip laid out.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        _lead.Measure(unbounded);
        _trail?.Measure(unbounded);
        var lead = _lead.DesiredSize;
        var trail = _trail?.DesiredSize ?? default;
        var lineHeight = Math.Max(lead.Height, trail.Height);
        _chevronSize = SceneOverlayStripLayout.ChevronSize(lineHeight);
        NaturalWidth = SceneOverlayStripLayout.NaturalWidth(lead.Width, trail.Width);
        var width = double.IsFinite(availableSize.Width)
            ? availableSize.Width
            : NaturalWidth + 2 * SceneOverlayStripLayout.HorizontalPadding;
        var overflows = SceneOverlayStripLayout.Overflows(NaturalWidth, width);
        var kept = !overflows && KeepsFocusedChevron();
        if (overflows)
        {
            _focusReleased = false;
            _handOffPending = false;
        }

        Overflows = overflows || kept;
        OneLineHeight = SceneOverlayStripLayout.OneLineHeight(lineHeight, _chevronSize);
        ExpandedLines = SceneOverlayStripLayout.ExpandedLines(availableSize.Height, lineHeight);
        if (!Overflows)
        {
            MeasureFitting(SceneOverlayStripLayout.FreeTextWidth(width));
        }
        else if (kept || !_expanded || ExpandedLines == 1)
        {
            MeasureTrimmed(width, trail.Width);
        }
        else
        {
            MeasureExpanded(width, availableSize.Height, lineHeight, trail.Width > 0);
        }

        var chevron = Overflows ? Visibility.Visible : Visibility.Collapsed;
        if (Chevron.Visibility != chevron)
        {
            Chevron.Visibility = chevron;
        }

        Chevron.Measure(new Size(_chevronSize, _chevronSize));
        _scrim.Measure(new Size(width, LayoutHeight));
        return new Size(width, LayoutHeight);
    }

    /// <summary>
    ///     Places the scrim over the strip, the text inside its padding and the chevron at the text's trailing end.
    /// </summary>
    /// <param name="finalSize">The strip's size.</param>
    /// <returns>The same size.</returns>
    /// <remarks>
    ///     On one line the trail takes the room from the lead's end to the text's end, the spacing included, so its
    ///     end-aligned text ends there with room to spare; expanded, both segments take the whole text width they
    ///     were measured at.
    /// </remarks>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _scrim.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        var padding = SceneOverlayStripLayout.HorizontalPadding;
        var top = SceneOverlayStripLayout.VerticalPadding;
        var chevronColumn = Overflows ? _chevronSize + SceneOverlayStripLayout.ChevronSpacing : 0;
        var textEnd = Math.Max(padding, finalSize.Width - padding - chevronColumn);
        var leadHeight = _lead.DesiredSize.Height;
        if (_layout == StripLayout.Expanded)
        {
            _lead.Arrange(new Rect(padding, top, textEnd - padding, leadHeight));
            ArrangeTrail(padding, textEnd, top + leadHeight);
        }
        else
        {
            var leadWidth = OneLineLeadWidth(textEnd - padding);
            _lead.Arrange(new Rect(padding, top, leadWidth, leadHeight));
            ArrangeTrail(padding + leadWidth, textEnd, top);
        }

        // The chevron stays on the line along the strip's fixed edge, so it stays under the pointer as the strip grows.
        var lineTop = _bottomEdge ? finalSize.Height - OneLineHeight : 0;
        Chevron.Arrange(new Rect(Math.Max(0, finalSize.Width - padding - _chevronSize),
            lineTop + (OneLineHeight - _chevronSize) / 2, _chevronSize, _chevronSize));
        return finalSize;
    }

    /// <summary>Sets a segment's wrapping and line limit, each only when it differs.</summary>
    /// <param name="segment">The segment.</param>
    /// <param name="wrapping">The wrapping.</param>
    /// <param name="maxLines">The line limit; zero for none.</param>
    /// <returns>Whether anything changed, which leaves the segment to be measured again.</returns>
    private static bool SetLines(TextBlock segment, TextWrapping wrapping, int maxLines)
    {
        var changed = false;
        if (segment.TextWrapping != wrapping)
        {
            segment.TextWrapping = wrapping;
            changed = true;
        }

        if (segment.MaxLines != maxLines)
        {
            segment.MaxLines = maxLines;
            changed = true;
        }

        return changed;
    }

    /// <summary>Prepares one segment for the strip and makes its text changes measure the strip again.</summary>
    /// <param name="segment">The lead or the trail.</param>
    /// <remarks>
    ///     A text block whose text changes is measured again at its old constraint and can report the same size; the
    ///     strip's own measure must run, because the rule reads the natural width.
    /// </remarks>
    private void Adopt(TextBlock segment)
    {
        segment.IsHitTestVisible = false;
        segment.IsTextSelectionEnabled = false;
        segment.TextTrimming = TextTrimming.CharacterEllipsis;
        segment.TextWrapping = TextWrapping.NoWrap;
        segment.MaxLines = 1;
        segment.VerticalAlignment = VerticalAlignment.Top;
        segment.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnSegmentTextChanged);
        Children.Add(segment);
    }

    /// <summary>Measures the strip again after a segment's text changed and repeats the text in the tooltip.</summary>
    /// <param name="sender">The segment.</param>
    /// <param name="property">Its text property.</param>
    private void OnSegmentTextChanged(DependencyObject sender, DependencyProperty property)
    {
        InvalidateMeasure();
        UpdateChevronToolTip();
    }

    /// <summary>
    ///     Keeps a focused chevron for one more pass after its text starts to fit and queues the focus hand-off, so no
    ///     focus change happens inside layout.
    /// </summary>
    /// <returns>
    ///     True while the chevron must stay; false once the hand-off ran or when the chevron is not focused.
    /// </returns>
    private bool KeepsFocusedChevron()
    {
        if (Chevron.Visibility == Visibility.Visible && Chevron.FocusState != FocusState.Unfocused && !_focusReleased)
        {
            _handOffPending = true;
            if (!_focusHandOffQueued)
            {
                _focusHandOffQueued = DispatcherQueue.TryEnqueue(HandOffFocus);
            }

            return true;
        }

        _focusReleased = false;
        return false;
    }

    /// <summary>
    ///     Gives keyboard focus to the fallback programmatically, which brings nothing into view, then measures again;
    ///     does nothing when the text overflows again before it runs, so a chevron still needed keeps its focus.
    /// </summary>
    /// <remarks>
    ///     A chevron that lost focus meanwhile hands nothing over and is collapsed by the next measure. Without a
    ///     fallback, or when it refuses focus, the next measure collapses the chevron and WinUI moves focus.
    /// </remarks>
    private void HandOffFocus()
    {
        _focusHandOffQueued = false;
        if (!_handOffPending)
        {
            return;
        }

        _handOffPending = false;
        if (Chevron.Visibility == Visibility.Visible && Chevron.FocusState != FocusState.Unfocused)
        {
            _focusReleased = true;
            FocusFallback?.Invoke()?.Focus(FocusState.Programmatic);
        }

        InvalidateMeasure();
    }

    /// <summary>Lays the text out at its natural one-line width.</summary>
    /// <param name="free">The free text width.</param>
    private void MeasureFitting(double free)
    {
        var leadChanged = SetLines(_lead, TextWrapping.NoWrap, 1);
        var trailChanged = _trail is not null && SetLines(_trail, TextWrapping.NoWrap, 1);
        if (leadChanged || trailChanged)
        {
            var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
            _lead.Measure(unbounded);
            _trail?.Measure(unbounded);
        }

        _layout = StripLayout.Fitting;
        TextWidth = free;
        LayoutHeight = OneLineHeight;
    }

    /// <summary>
    ///     Lays the text out on one line beside the chevron: the lead trims first and is left out when narrower than
    ///     the chevron; counts that fit keep their unconstrained measure, so only counts wider than the line trim.
    /// </summary>
    /// <param name="width">The strip's width.</param>
    /// <param name="trailNatural">The trail's natural width; zero without a trail.</param>
    private void MeasureTrimmed(double width, double trailNatural)
    {
        SetLines(_lead, TextWrapping.NoWrap, 1);
        var text = SceneOverlayStripLayout.TrimmedTextWidth(width, _chevronSize);
        var trailWidth = 0.0;
        if (_trail is not null)
        {
            var reset = SetLines(_trail, TextWrapping.NoWrap, 1);
            trailWidth = SceneOverlayStripLayout.CollapsedTrailWidth(trailNatural, text);
            if (trailNatural > text)
            {
                _trail.Measure(new Size(trailWidth, double.PositiveInfinity));
            }
            else if (reset)
            {
                _trail.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }
        }

        _leadWidth = SceneOverlayStripLayout.CollapsedLeadWidth(text, trailWidth, _chevronSize);
        _lead.Measure(new Size(_leadWidth, double.PositiveInfinity));
        _layout = StripLayout.Trimmed;
        TextWidth = text;
        LayoutHeight = OneLineHeight;
    }

    /// <summary>
    ///     Wraps the text beside the chevron over every line the height limit allows: the trail first, at most all but
    ///     one of them, then the lead above it, each ending its last allowed line in an ellipsis.
    /// </summary>
    /// <param name="width">The strip's width.</param>
    /// <param name="limit">The height limit; positive infinity for none.</param>
    /// <param name="lineHeight">The height of one text line.</param>
    /// <param name="hasTrail">Whether a non-empty trail takes lines.</param>
    private void MeasureExpanded(double width, double limit, double lineHeight, bool hasTrail)
    {
        var text = SceneOverlayStripLayout.TrimmedTextWidth(width, _chevronSize);
        var trailHeight = 0.0;
        if (_trail is not null)
        {
            SetLines(_trail, TextWrapping.Wrap, SceneOverlayStripLayout.ExpandedTrailLines(ExpandedLines));
            _trail.Measure(new Size(text, double.PositiveInfinity));
            if (hasTrail)
            {
                trailHeight = _trail.DesiredSize.Height;
            }
        }

        SetLines(_lead, TextWrapping.Wrap, SceneOverlayStripLayout.ExpandedLeadLines(limit, lineHeight, trailHeight));
        _lead.Measure(new Size(text, double.PositiveInfinity));
        _layout = StripLayout.Expanded;
        TextWidth = text;
        LayoutHeight = Math.Max(OneLineHeight,
            2 * SceneOverlayStripLayout.VerticalPadding + _lead.DesiredSize.Height + trailHeight);
    }

    /// <summary>Gets the width the lead is laid out at on one line.</summary>
    /// <param name="text">The width the text may take.</param>
    /// <returns>
    ///     While the text fits, every DIP the trail and the spacing leave; while it is cut, the lead's share, zero when
    ///     it is left out.
    /// </returns>
    private double OneLineLeadWidth(double text)
    {
        return _layout == StripLayout.Fitting
            ? SceneOverlayStripLayout.FittingLeadWidth(text, _trail?.DesiredSize.Width ?? 0)
            : _leadWidth;
    }

    /// <summary>Places the trail between two edges; end-aligned, its text ends at the right one.</summary>
    /// <param name="left">Where the trail's room begins.</param>
    /// <param name="right">Where the text ends.</param>
    /// <param name="top">The trail's top.</param>
    private void ArrangeTrail(double left, double right, double top)
    {
        if (_trail is not { } trail)
        {
            return;
        }

        trail.Arrange(new Rect(left, top, Math.Max(0, right - left), trail.DesiredSize.Height));
    }

    /// <summary>Sets the chevron's glyph, name and tooltip for the expansion state.</summary>
    /// <remarks>After <see cref="Release" /> only the glyph changes.</remarks>
    private void UpdateChevron()
    {
        _glyph.Glyph = SceneOverlayStripLayout.ChevronPointsDown(_bottomEdge, _expanded)
            ? ChevronDownGlyph
            : ChevronUpGlyph;
        if (_released)
        {
            return;
        }

        NativeSceneOverlayStage.Display(_localization, Chevron, AutomationProperties.NameProperty, ChevronKey);
        UpdateChevronToolTip();
    }

    /// <summary>
    ///     Shows the chevron's action and the strip's whole text in its tooltip, bound to the display language when an
    ///     owner is kept; nothing after <see cref="Release" />.
    /// </summary>
    private void UpdateChevronToolTip()
    {
        if (_released)
        {
            return;
        }

        var key = ChevronKey;
        if (_localization is { } owner)
        {
            owner.Bind(Chevron, ToolTipService.ToolTipProperty,
                _ => ChevronToolTip(NativeSceneOverlayStage.Strings(owner), key));
        }
        else
        {
            ToolTipService.SetToolTip(Chevron, ChevronToolTip(NativeSceneOverlayStage.Strings(null), key));
        }
    }

    /// <summary>Composes the chevron's tooltip: its action, then each non-empty segment on a line of its own.</summary>
    /// <param name="strings">The shared catalog of the display language.</param>
    /// <param name="key">The action's shared key.</param>
    /// <returns>The tooltip's text.</returns>
    private string ChevronToolTip(IStringCatalog strings, string key)
    {
        string[] lines = [strings.GetString(key), _lead.Text, _trail?.Text ?? ""];
        return string.Join(ToolTipLineBreak, lines.Where(static line => line.Length > 0));
    }

    /// <summary>Toggles the expansion from a click, Enter, Space or the automation Invoke pattern.</summary>
    /// <param name="sender">The chevron.</param>
    /// <param name="args">Unused.</param>
    private void OnChevronClick(object sender, RoutedEventArgs args)
    {
        IsExpanded = !IsExpanded;
    }
}
