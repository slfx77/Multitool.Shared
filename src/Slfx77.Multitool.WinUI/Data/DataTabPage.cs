// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     One tab of a <see cref="DataTabHost" />: its strip item, the placeholder shown until the tab is filled, the
///     application's content, created once and kept while the tab leaves and rejoins the strip, and what its running
///     fill reported.
/// </summary>
/// <remarks>
///     The placeholder is BMT's Records placeholder: a centered column with a 200-DIP progress bar, shown while a fill
///     runs, above the secondary placeholder text, then the application's optional element. Its styles come from the
///     application's resources, which merge the Shared theme, as every Shared container's do.
/// </remarks>
internal sealed class DataTabPage
{
    private readonly ContentPresenter _content = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };

    private readonly StackPanel _placeholder = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 12
    };

    private readonly ProgressBar _progress = new() { Width = 200, IsIndeterminate = true };
    private readonly TextBlock _text = new();
    private string? _captionKey;
    private LocalizationController? _captionLocalization;
    private bool _extraRealized;
    private bool _realized;
    private bool _textBound;
    private LocalizationController? _textLocalization;
    private bool _textLoadedHooked;
    private LocalizationController? _textOwner;
    private DataTabPlaceholderText? _textShown;

    /// <summary>Creates the tab's item and placeholder without creating its content.</summary>
    /// <param name="spec">The validated spec.</param>
    /// <param name="localization">The host's controller, or null until it has one.</param>
    internal DataTabPage(DataTabSpec spec, LocalizationController? localization)
    {
        Spec = spec;
        UnfilledText = UnfilledTextOf(spec);
        Item = new TabViewItem
        {
            IsClosable = false,
            Tag = spec.Key,
            Style = (Style)Application.Current.Resources["ExploreDataTabStyle"]
        };
        AutomationProperties.SetAutomationId(Item, DataTabKeys.AutomationId(spec.Key));
        _progress.Style = (Style)Application.Current.Resources["MultitoolTabProgressBarStyle"];
        _text.Style = (Style)Application.Current.Resources["MultitoolEmptyTabPlaceholderStyle"];
        AutomationProperties.SetAutomationId(_text, DataTabKeys.AutomationId(spec.Key) + ".Placeholder");
        AutomationProperties.SetLabeledBy(_progress, _text);
        _placeholder.Children.Add(_progress);
        _placeholder.Children.Add(_text);
        var root = new Grid();
        root.Children.Add(_placeholder);
        root.Children.Add(_content);
        Item.Content = root;
        BindCaption(localization);
    }

    /// <summary>The tab's item in the strip; its tag is the key.</summary>
    internal TabViewItem Item { get; }

    /// <summary>The latest spec given for this key.</summary>
    internal DataTabSpec Spec { get; private set; }

    /// <summary>The application's text for while no source is ready, from the spec's placeholder key, or null.</summary>
    internal DocumentText? UnfilledText { get; private set; }

    /// <summary>The context of the tab's running fill, or null; only that fill's reports apply.</summary>
    internal DataTabFillContext? CurrentFill { get; private set; }

    /// <summary>The running fill's status, or null for the Shared loading text.</summary>
    internal DocumentText? FillStatus { get; set; }

    /// <summary>The running fill's progress from 0 to 1, or null while it cannot tell.</summary>
    internal double? FillProgress { get; set; }

    /// <summary>The message a filled tab shows instead of its content because the source has nothing for it, or null.</summary>
    internal DocumentText? EmptyMessage { get; private set; }

    /// <summary>Takes a later spec for the same key: its caption, fill and placeholder text, but not its content.</summary>
    /// <param name="spec">The validated spec.</param>
    /// <param name="localization">The host's controller, or null.</param>
    internal void Apply(DataTabSpec spec, LocalizationController? localization)
    {
        if (!string.Equals(spec.PlaceholderKey, Spec.PlaceholderKey, StringComparison.Ordinal))
        {
            UnfilledText = UnfilledTextOf(spec);
        }

        Spec = spec;
        BindCaption(localization);
    }

    /// <summary>Binds the caption and the item's accessible name, again only when the key or controller changed.</summary>
    /// <param name="localization">The host's controller, or null.</param>
    internal void BindCaption(LocalizationController? localization)
    {
        if (string.Equals(_captionKey, Spec.LabelKey, StringComparison.Ordinal) &&
            ReferenceEquals(_captionLocalization, localization))
        {
            return;
        }

        _captionKey = Spec.LabelKey;
        _captionLocalization = localization;
        DataText.Bind(localization, Item, TabViewItem.HeaderProperty, Spec.LabelKey);
        DataText.Bind(localization, Item, AutomationProperties.NameProperty, Spec.LabelKey);
    }

    /// <summary>Creates the content once, collapsed until the tab shows it, so a fill can write into it.</summary>
    /// <exception cref="InvalidOperationException">The application's factory returned null.</exception>
    internal void Realize()
    {
        if (_realized)
        {
            return;
        }

        _content.Content = Spec.Content() ??
                           throw new InvalidOperationException("A Data tab's content factory returned null.");
        _realized = true;
    }

    /// <summary>Starts presenting a new fill: its reports apply from now on, and the last fill's are dropped.</summary>
    /// <param name="fill">The new fill's context.</param>
    internal void BeginFill(DataTabFillContext fill)
    {
        CurrentFill = fill;
        FillStatus = null;
        FillProgress = null;
        EmptyMessage = null;
    }

    /// <summary>Ends a fill's presentation, if it is still the current fill, keeping its empty message if it filled.</summary>
    /// <param name="fill">The fill that ended.</param>
    /// <param name="emptyMessage">The message to show instead of the content, or null.</param>
    internal void EndFill(DataTabFillContext fill, DocumentText? emptyMessage)
    {
        if (!ReferenceEquals(CurrentFill, fill))
        {
            return;
        }

        CurrentFill = null;
        FillStatus = null;
        FillProgress = null;
        EmptyMessage = emptyMessage;
    }

    /// <summary>Drops everything the tab's fills reported, as when its fill is cancelled or its source is reset.</summary>
    internal void Forget()
    {
        CurrentFill = null;
        FillStatus = null;
        FillProgress = null;
        EmptyMessage = null;
    }

    /// <summary>Shows the content in place of the placeholder, creating it first if needed.</summary>
    internal void ShowContent()
    {
        Realize();
        _placeholder.Visibility = Visibility.Collapsed;
        _content.Visibility = Visibility.Visible;
    }

    /// <summary>Shows the placeholder with a text and, while a fill runs, the progress bar.</summary>
    /// <param name="text">The text.</param>
    /// <param name="filling">Whether a fill is running, which shows the progress bar.</param>
    /// <param name="fraction">The fill's progress from 0 to 1, or null for a running bar.</param>
    /// <param name="localization">The host's controller, or null.</param>
    /// <exception cref="InvalidOperationException">The application's placeholder element factory returned null.</exception>
    internal void ShowPlaceholder(DataTabPlaceholderText text, bool filling, double? fraction,
        LocalizationController? localization)
    {
        RealizeExtra();
        _content.Visibility = Visibility.Collapsed;
        _placeholder.Visibility = Visibility.Visible;
        _progress.Visibility = filling ? Visibility.Visible : Visibility.Collapsed;
        _progress.IsIndeterminate = fraction is null;
        _progress.Value = (fraction ?? 0) * 100;
        if (_textBound && _textShown == text && ReferenceEquals(_textLocalization, localization))
        {
            return;
        }

        _textShown = text;
        _textLocalization = localization;
        BindText();
    }

    /// <summary>The application's text for while no source is ready.</summary>
    /// <param name="spec">The spec.</param>
    /// <returns>The text, or null for the Shared one.</returns>
    private static DocumentText? UnfilledTextOf(DataTabSpec spec)
    {
        return spec.PlaceholderKey is { } key ? DocumentText.Resource(key) : null;
    }

    /// <summary>Adds the application's placeholder element the first time the placeholder shows.</summary>
    /// <exception cref="InvalidOperationException">The application's factory returned null.</exception>
    private void RealizeExtra()
    {
        if (_extraRealized || Spec.PlaceholderExtra is not { } factory)
        {
            return;
        }

        _placeholder.Children.Add(factory() ??
                                  throw new InvalidOperationException(
                                      "A Data tab's placeholder element factory returned null."));
        _extraRealized = true;
    }

    /// <summary>
    ///     Binds the shown text live through the host's controller, else the owner found before, else the window's
    ///     context; before any is known the text waits for the placeholder to be loaded.
    /// </summary>
    private void BindText()
    {
        if (_textShown is not { } text)
        {
            return;
        }

        var owner = _textLocalization ?? _textOwner ?? Localization.Localization.GetContext(_text);
        if (owner is null)
        {
            _textBound = false;
            _text.Text = string.Empty;
            if (!_textLoadedHooked)
            {
                _text.Loaded += OnTextLoaded;
                _textLoadedHooked = true;
            }

            return;
        }

        _textOwner = owner;
        _textBound = true;
        owner.Bind(_text, TextBlock.TextProperty, text.Renderer(owner));
    }

    /// <summary>Binds a text that waited for its window's localization context.</summary>
    /// <param name="sender">The placeholder text.</param>
    /// <param name="args">The event data.</param>
    private void OnTextLoaded(object sender, RoutedEventArgs args)
    {
        if (!_textBound)
        {
            BindText();
        }
    }
}
