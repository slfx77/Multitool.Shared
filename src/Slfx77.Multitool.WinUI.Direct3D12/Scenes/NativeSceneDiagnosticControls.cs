using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Displays source-bound incomplete-preview warnings using retained stock native controls.</summary>
/// <remarks>
///     The presenter remains the source and adoption owner. This control borrows immutable diagnostics
///     and the existing cancellation token; language changes never sample, reframe or replace the renderer.
/// </remarks>
public sealed class NativeSceneDiagnosticControls : UserControl, IDisposable
{
    private readonly PresentationActivity _activity;
    private readonly Button _details = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    private readonly Flyout _flyout = new();
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly InfoBar _panel = new() { Severity = InfoBarSeverity.Warning, IsClosable = false, IsOpen = false };
    private readonly ScrollViewer _scroll;
    private long _binding;
    private bool _disposed;
    private ModelDocument? _document;
    private LocalizationController? _localization;
    private bool _refreshing;
    private bool _refreshPending;
    private CancellationToken _sourceCancellation;
    private CancellationTokenRegistration _sourceRetired;
    private IStringCatalog _strings = SharedStrings.Create();

    /// <summary>Creates a compact warning summary and a retained native flyout for complete selectable diagnostics.</summary>
    public NativeSceneDiagnosticControls()
    {
        _scroll = new ScrollViewer
        {
            Content = _message, MaxWidth = 560, MaxHeight = 360,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Disabled
        };
        _flyout.Content = _scroll;
        // The content has its own root-bounded size; the stock presenter otherwise
        // clips that measured content at its narrower default maximum width.
        _flyout.FlyoutPresenterStyle = new Style(typeof(FlyoutPresenter))
        {
            Setters =
            {
                new Setter(MaxWidthProperty, double.PositiveInfinity),
                new Setter(HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch)
            }
        };
        _details.Click += OnDetailsClick;
        _panel.ActionButton = _details;
        Content = _panel;
        Visibility = Visibility.Collapsed;
        _activity = new PresentationActivity(this, _flyout.Hide);
        AutomationProperties.SetAutomationId(_panel, "SceneDiagnostics.Panel");
        AutomationProperties.SetAutomationId(_details, "SceneDiagnostics.Details");
        AutomationProperties.SetAutomationId(_scroll, "SceneDiagnostics.Scroll");
        AutomationProperties.SetAutomationId(_message, "SceneDiagnostics.Message");
        Loaded += OnLoaded;
        Refresh();
    }

    /// <summary>Detaches source and language observers before the presenter retires its borrowed window services.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed) return;
        _disposed = true;
        Loaded -= OnLoaded;
        _details.Click -= OnDetailsClick;
        _activity.Dispose();
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = null;
        ClearBindingCore();
    }

    /// <summary>Publishes one currently adopted document's copied warnings without acquiring another source owner.</summary>
    /// <param name="document">The exact scene accepted by the owning presenter.</param>
    /// <param name="sourceCancellation">The existing source and selection lifetime.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">The source has already retired.</exception>
    /// <exception cref="ObjectDisposedException">The control has been disposed.</exception>
    public void Bind(ModelDocument document, CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(document);
        sourceCancellation.ThrowIfCancellationRequested();
        var binding = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        if (_binding != binding)
            throw new OperationCanceledException("The scene diagnostic binding was replaced.", sourceCancellation);
        if (document.Diagnostics.Count == 0) return;
        _document = document;
        _sourceCancellation = sourceCancellation;
        _sourceRetired = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && _binding == binding && sourceCancellation.IsCancellationRequested) ClearBinding();
        }));
        Refresh();
    }

    /// <summary>Revokes the current warnings before source replacement or retirement without changing the camera or playback.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>
    ///     Clears copied presentation references and invalidates queued cancellation callbacks before publishing empty
    ///     text.
    /// </summary>
    /// <returns>The generation being cleared, allowing an outer bind to reject reentrant replacement.</returns>
    private long ClearBindingCore()
    {
        var binding = ++_binding;
        _sourceRetired.Dispose();
        _sourceRetired = default;
        _document = null;
        _sourceCancellation = default;
        _flyout.Hide();
        Refresh();
        return binding;
    }

    /// <summary>Uses the containing window's live language service while retaining the scene and native controls.</summary>
    /// <param name="localization">Borrowed window localization, or null for the shared default catalog.</param>
    public void SetLocalization(LocalizationController? localization)
    {
        VerifyAlive();
        if (ReferenceEquals(_localization, localization)) return;
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = localization;
        if (_localization is not null) _localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Coalesces reentrant display changes so obsolete text cannot overwrite a newly bound or cleared source.</summary>
    private void Refresh()
    {
        _refreshPending = true;
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            while (_refreshPending)
            {
                _refreshPending = false;
                var document = !_disposed && !_sourceCancellation.IsCancellationRequested ? _document : null;
                var title = _strings.GetString("SceneDiagnostics.Title");
                var text = new StringBuilder();
                if (document is not null)
                {
                    foreach (var diagnostic in document.Diagnostics)
                    {
                        if (text.Length != 0) text.AppendLine().AppendLine();
                        text.Append(diagnostic.Message.Resolve(_strings));
                    }
                }

                _panel.Title = title;
                var count = document?.Diagnostics.Count ?? 0;
                var summary = _strings.Format("SceneDiagnostics.Summary", count);
                var details = _strings.GetString("SceneDiagnostics.Details");
                _panel.Message = summary;
                _details.Content = details;
                _message.Text = text.ToString();
                AutomationProperties.SetName(_panel, title);
                AutomationProperties.SetHelpText(_panel, summary);
                AutomationProperties.SetName(_details, details);
                AutomationProperties.SetHelpText(_details, title);
                AutomationProperties.SetName(_scroll, title);
                var hasWarnings = count > 0;
                _details.IsEnabled = hasWarnings;
                if (!hasWarnings) _flyout.Hide();
                _panel.IsOpen = hasWarnings;
                Visibility = hasWarnings ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>Opens complete warnings through the standard keyboard- and pointer-activated native button.</summary>
    /// <param name="sender">The retained Details button.</param>
    /// <param name="args">The native invocation notification.</param>
    private void OnDetailsClick(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        if (_sourceCancellation.IsCancellationRequested)
        {
            ClearBinding();
            return;
        }

        if (_document is null || !_activity.IsActive) return;
        if (XamlRoot is { } root)
        {
            _scroll.MaxWidth = Math.Min(560, Math.Max(1, root.Size.Width - 64));
            _scroll.MaxHeight = Math.Min(360, Math.Max(1, root.Size.Height - 64));
        }

        _flyout.ShowAt(_details);
    }

    /// <summary>Reformats immutable warning expressions using shared resources without invoking the source adapter.</summary>
    /// <param name="sender">The window language service.</param>
    /// <param name="args">The completed display-language change.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed) return;
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        Refresh();
    }

    /// <summary>Adopts an inherited window localization context when used in a native composition.</summary>
    /// <param name="sender">This retained control.</param>
    /// <param name="args">The native mounting notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!_disposed && Localization.Localization.GetContext(this) is { } localization)
            SetLocalization(localization);
    }

    /// <summary>Requires a live control on its owning native dispatcher.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects native control access from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Scene diagnostic controls require their owning UI thread.");
    }
}
