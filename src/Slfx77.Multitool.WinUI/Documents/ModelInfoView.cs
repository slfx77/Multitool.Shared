// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Displays complete bounded model-inspection metadata through native category and page controls.</summary>
/// <remarks>
///     The application supplies an already prepared presentation and its existing source token.
///     This control never reads a source, acquires a lease, starts an operation or owns localization.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class ModelInfoView : UserControl, IDisposable
{
    private readonly StructuredDetailsView _details = new() { UseSharedCatalog = true };
    private readonly Button _next = new() { MinWidth = 0 };

    private readonly TextBlock _page = new()
        { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    private readonly Button _previous = new() { MinWidth = 0 };
    private readonly ComboBox _sections = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private long _binding;
    private bool _disposed;
    private LocalizationController? _localization;
    private int _pageCount;
    private int _pageIndex;
    private ModelInfoPresentation? _presentation;
    private CancellationTokenRegistration _sourceRetirement;
    private CancellationToken _sourceToken;
    private bool _updating;

    /// <summary>Creates retained native selectors and a virtualized bounded property view.</summary>
    public ModelInfoView()
    {
        _previous.Content = new FontIcon { Glyph = "\uE76B", FontSize = 14 };
        _next.Content = new FontIcon { Glyph = "\uE76C", FontSize = 14 };
        var navigation = new Grid { ColumnSpacing = 8 };
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_page, 1);
        Grid.SetColumn(_next, 2);
        navigation.Children.Add(_previous);
        navigation.Children.Add(_page);
        navigation.Children.Add(_next);
        var commands = new StackPanel { Spacing = 8, Margin = new Thickness(8) };
        commands.Children.Add(_sections);
        commands.Children.Add(navigation);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_details, 1);
        layout.Children.Add(commands);
        layout.Children.Add(_details);
        Content = layout;
        _sections.SelectionChanged += OnSectionChanged;
        _previous.Click += OnPrevious;
        _next.Click += OnNext;
        RefreshCommands();
    }

    /// <summary>
    ///     Detaches all native events and source callbacks; borrowed window and source services remain owned by their
    ///     caller.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Clear();
        _disposed = true;
        _sections.SelectionChanged -= OnSectionChanged;
        _previous.Click -= OnPrevious;
        _next.Click -= OnNext;
        _details.Dispose();
        _localization = null;
    }

    /// <summary>Reports a failed explicit category or page action to the containing workflow.</summary>
    public event EventHandler<Exception>? Failed;

    /// <summary>Uses the containing window's retained localization service and stable automation namespace.</summary>
    /// <param name="localization">The borrowed window display owner.</param>
    /// <param name="automationPrefix">The consumer's stable control identity prefix.</param>
    /// <exception cref="InvalidOperationException">A different localization owner was already supplied.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix = "ModelInfo")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_localization is not null)
        {
            if (!ReferenceEquals(_localization, localization))
            {
                throw new InvalidOperationException("The model result view belongs to another window.");
            }

            return;
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        Localization.Localization.SetContext(_details, localization);
        if (_details.IsLoaded)
        {
            _details.RefreshLocalizationContext();
        }

        Bind(_sections, ComboBox.HeaderProperty, "SourceChecks.Section");
        Bind(_sections, AutomationProperties.NameProperty, "SourceChecks.Section");
        Bind(_previous, ToolTipService.ToolTipProperty, "SourceChecks.Previous");
        Bind(_previous, AutomationProperties.NameProperty, "SourceChecks.Previous");
        Bind(_next, ToolTipService.ToolTipProperty, "SourceChecks.Next");
        Bind(_next, AutomationProperties.NameProperty, "SourceChecks.Next");
        AutomationProperties.SetAutomationId(_sections, automationPrefix + ".Section");
        AutomationProperties.SetAutomationId(_previous, automationPrefix + ".Previous");
        AutomationProperties.SetAutomationId(_next, automationPrefix + ".Next");
        AutomationProperties.SetAutomationId(_page, automationPrefix + ".Page");
        AutomationProperties.SetAutomationId(_details, automationPrefix + ".Details");
        RefreshCommands();
    }

    /// <summary>Installs copied model metadata and revokes every prior page and source-retirement callback.</summary>
    /// <param name="presentation">The portable metadata-only presentation; no read or writer is invoked.</param>
    /// <param name="sourceCancellation">The application's existing source or selection lifetime.</param>
    /// <exception cref="InvalidOperationException">The window localization owner has not been supplied.</exception>
    /// <exception cref="OperationCanceledException">The original source has already retired.</exception>
    public void SetPresentation(ModelInfoPresentation presentation, CancellationToken sourceCancellation = default)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var localization =
            _localization ?? throw new InvalidOperationException("Initialize the model result view first.");
        sourceCancellation.ThrowIfCancellationRequested();
        Clear();
        var binding = ++_binding;
        _presentation = presentation;
        _sourceToken = sourceCancellation;
        _updating = true;
        try
        {
            foreach (var section in presentation.Sections)
            {
                var item = new ComboBoxItem { Tag = section.Index };
                localization.BindChoice(item, catalog => section.Title.Resolve(
                    SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)));
                _sections.Items.Add(item);
            }

            if (_sections.Items.Count > 0)
            {
                _sections.SelectedIndex = 0;
            }
        }
        finally
        {
            _updating = false;
        }

        PresentPage();
        _sourceRetirement = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && binding == _binding && sourceCancellation.IsCancellationRequested)
            {
                Clear();
            }
        }));
    }

    /// <summary>Releases copied metadata and pending source callbacks without touching borrowed source or window owners.</summary>
    public void Clear()
    {
        if (_disposed)
        {
            return;
        }

        ++_binding;
        _sourceRetirement.Dispose();
        _sourceRetirement = default;
        _sourceToken = default;
        _presentation = null;
        _pageIndex = 0;
        _pageCount = 0;
        _updating = true;
        try
        {
            _sections.Items.Clear();
        }
        finally
        {
            _updating = false;
        }

        _details.Clear();
        RefreshCommands();
    }

    /// <summary>Suspends native reference actions without replacing the current category, page or metadata.</summary>
    /// <param name="active">Whether the containing pane is currently active.</param>
    public void SetPresentationActive(bool active)
    {
        _details.SetPresentationActive(active);
    }

    /// <summary>Resets paging only after an explicit category change.</summary>
    /// <param name="sender">The retained category selector.</param>
    /// <param name="args">The native selection event.</param>
    private void OnSectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_disposed || _updating)
        {
            return;
        }

        _pageIndex = 0;
        PresentRequestedPage();
    }

    /// <summary>Displays the preceding metadata page without rereading or retaining a model payload.</summary>
    /// <param name="sender">The previous-page command.</param>
    /// <param name="args">The native activation event.</param>
    private void OnPrevious(object sender, RoutedEventArgs args)
    {
        if (_disposed || _pageIndex == 0)
        {
            return;
        }

        _pageIndex--;
        PresentRequestedPage();
    }

    /// <summary>Displays the next metadata page while preserving the original result and category identity.</summary>
    /// <param name="sender">The next-page command.</param>
    /// <param name="args">The native activation event.</param>
    private void OnNext(object sender, RoutedEventArgs args)
    {
        if (_disposed || _pageIndex + 1 >= _pageCount)
        {
            return;
        }

        _pageIndex++;
        PresentRequestedPage();
    }

    /// <summary>Contains native event failures while reporting them through the application's existing diagnostic owner.</summary>
    private void PresentRequestedPage()
    {
        try
        {
            PresentPage();
        }
        catch (Exception error)
        {
            Failed?.Invoke(this, error);
        }
    }

    /// <summary>Builds one bounded native page and displays explicit item and page counts.</summary>
    private void PresentPage()
    {
        if (_disposed)
        {
            return;
        }

        if (_sourceToken.IsCancellationRequested)
        {
            Clear();
            return;
        }

        if (_presentation is null || _sections.SelectedItem is not ComboBoxItem { Tag: int section })
        {
            RefreshCommands();
            return;
        }

        try
        {
            var page = _presentation.CreatePage(section, _pageIndex, cancellationToken: _sourceToken);
            _pageCount = page.PageCount;
            _details.SetDocument(page.Document, sourceCancellation: _sourceToken);
            var localization = _localization!;
            localization.Bind(_page, TextBlock.TextProperty, catalog => SharedStrings.Create(catalog.Culture,
                localization.Language.IsPseudoLocalized).Format("SourceChecks.Page", page.PageIndex + 1,
                page.PageCount, page.TotalItems));
            RefreshCommands();
        }
        catch (OperationCanceledException) when (_sourceToken.IsCancellationRequested)
        {
            Clear();
        }
    }

    /// <summary>Updates command admission independently of result data and native focus.</summary>
    private void RefreshCommands()
    {
        _sections.IsEnabled = _presentation is not null && _sections.Items.Count > 0;
        _previous.IsEnabled = _presentation is not null && _pageIndex > 0;
        _next.IsEnabled = _presentation is not null && _pageIndex + 1 < _pageCount;
        if (_presentation is null && _localization is not null)
        {
            Bind(_page, TextBlock.TextProperty, "SourceChecks.Empty");
        }
    }

    /// <summary>Binds common vocabulary through the existing window without retaining another language controller.</summary>
    /// <param name="target">The retained native target.</param>
    /// <param name="property">Its display-only property.</param>
    /// <param name="key">A shared catalog resource key.</param>
    private void Bind(DependencyObject target, DependencyProperty property, string key)
    {
        var localization = _localization!;
        localization.Bind(target, property, catalog => SharedStrings.Create(catalog.Culture,
            localization.Language.IsPseudoLocalized).GetString(key));
    }
}
