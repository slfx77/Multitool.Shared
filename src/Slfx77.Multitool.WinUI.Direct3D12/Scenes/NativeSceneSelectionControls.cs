using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Binds a retained native selector to authored scene identities without owning preparation, playback or source
///     lifetime.
/// </summary>
internal sealed class NativeSceneSelectionControls : IDisposable
{
    private readonly TextBlock _message;
    private readonly Action<int> _requestSelection;
    private readonly ComboBox _selector;
    private readonly IWindowWorkflowServices _window;
    private bool _busy;
    private bool _canSelect;
    private bool _disposed;
    private ModelDocument? _document;
    private string? _failure;
    private ComboBoxItem[] _items = [];
    private int _selectedIndex = -1;
    private bool _updating;

    /// <summary>Borrows the existing selector and window services, forwarding only explicit user selection to its presenter.</summary>
    /// <param name="selector">The persistent native combo box owned by the shared scene preview.</param>
    /// <param name="message">The retained native status text beside the preview's existing diagnostic controls.</param>
    /// <param name="window">Borrowed localization and diagnostics; this controller does not dispose them.</param>
    /// <param name="requestSelection">Starts presenter-owned preparation for an original zero-based scene index.</param>
    internal NativeSceneSelectionControls(ComboBox selector, TextBlock message, IWindowWorkflowServices window,
        Action<int> requestSelection)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(requestSelection);
        _selector = selector;
        _message = message;
        _window = window;
        _requestSelection = requestSelection;
        VerifyAccess();
        _window.Localization.Bind(selector, AutomationProperties.NameProperty,
            _ => Strings.GetString("SceneSelection.Label"));
        _window.Localization.Bind(message, TextBlock.TextProperty, _ => FailureCaption());
        selector.SelectionChanged += OnSelectionChanged;
        RefreshAvailability();
    }

    /// <summary>Gets the common catalog for the current display language without changing scene data.</summary>
    private IStringCatalog Strings => SharedStrings.Create(_window.Localization.Language.Culture,
        _window.Localization.Language.IsPseudoLocalized);

    /// <summary>Detaches native input and all owned display bindings while retaining the preview and window services.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _selector.SelectionChanged -= OnSelectionChanged;
        ClearBindingCore();
        _window.Localization.SetRaw(_selector, AutomationProperties.NameProperty, "");
        _window.Localization.SetRaw(_message, TextBlock.TextProperty, "");
    }

    /// <summary>Binds the adopted scene, retaining existing item controls when the underlying document is unchanged.</summary>
    /// <param name="presentation">The presenter-owned document, selected scene and optional scene preparation capability.</param>
    /// <exception cref="ArgumentOutOfRangeException">The selected index is outside the document's authored scene list.</exception>
    internal void Bind(NativeScenePresentation presentation)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(presentation);
        var document = presentation.Document;
        ArgumentOutOfRangeException.ThrowIfNegative(presentation.SceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(presentation.SceneIndex, document.Scenes.Count);
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            if (!ReferenceEquals(_document, document))
            {
                ClearItems();
                _document = document;
                _items = new ComboBoxItem[document.Scenes.Count];
                var prefix = AutomationProperties.GetAutomationId(_selector);
                if (string.IsNullOrWhiteSpace(prefix))
                {
                    prefix = "SceneSelection";
                }

                for (var index = 0; index < _items.Length; index++)
                {
                    var name = document.Scenes[index].Name;
                    var displayOrdinal = index + 1;
                    var item = _items[index] = new ComboBoxItem { Tag = index };
                    AutomationProperties.SetAutomationId(item,
                        prefix + ".Scene." + index.ToString(CultureInfo.InvariantCulture));
                    _window.Localization.BindChoice(item, _ => string.IsNullOrWhiteSpace(name)
                        ? Strings.Format("SceneSelection.Unnamed", displayOrdinal)
                        : name);
                }

                _selector.ItemsSource = _items;
            }

            _selectedIndex = presentation.SceneIndex;
            _selector.SelectedIndex = _selectedIndex;
            _canSelect = document.Scenes.Count > 1 && presentation.PrepareSceneAsync is not null;
            _busy = false;
            _failure = null;
        }
        finally
        {
            _updating = wasUpdating;
        }

        RefreshAvailability();
    }

    /// <summary>Revokes scene commands and releases item display bindings before the presenter retires a source.</summary>
    internal void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>Disables user input during presenter-owned preparation without clearing scene labels or identity.</summary>
    /// <param name="busy">Whether the existing presenter is preparing a requested scene.</param>
    internal void SetBusy(bool busy)
    {
        VerifyAlive();
        _busy = busy;
        RefreshAvailability();
    }

    /// <summary>Displays a presenter-reported unavailable-scene reason without changing selection or starting another request.</summary>
    /// <param name="reason">The original capability or preparation failure, or null to clear the diagnostic.</param>
    internal void SetFailure(string? reason)
    {
        VerifyAlive();
        _failure = reason;
        RefreshAvailability();
    }

    /// <summary>Restores an adopted or retained scene selection without requesting source preparation.</summary>
    /// <param name="index">The original zero-based scene index, or -1 when no scene is currently adopted.</param>
    /// <exception cref="ArgumentOutOfRangeException">No bound item has this scene index.</exception>
    internal void SetSelectedIndex(int index)
    {
        VerifyAlive();
        ArgumentOutOfRangeException.ThrowIfLessThan(index, -1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _items.Length);
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            _selectedIndex = index;
            _selector.SelectedIndex = index;
        }
        finally
        {
            _updating = wasUpdating;
        }
    }

    /// <summary>Forwards only a current native item selection; display refresh and programmatic restoration issue no command.</summary>
    /// <param name="sender">The retained scene selector.</param>
    /// <param name="args">Its native selection notification.</param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_disposed || _updating || _busy || !_canSelect || !ReferenceEquals(sender, _selector) ||
            _selector.SelectedItem is not ComboBoxItem { Tag: int index } item ||
            (uint)index >= (uint)_items.Length || !ReferenceEquals(_items[index], item) ||
            index == _selectedIndex)
        {
            return;
        }

        _requestSelection(index);
    }

    /// <summary>Shows the selector only for implemented multi-scene preparation and retains its current labels while busy.</summary>
    private void RefreshAvailability()
    {
        _selector.Visibility = _canSelect ? Visibility.Visible : Visibility.Collapsed;
        _selector.IsEnabled = !_disposed && _canSelect && !_busy;
        _message.Text = FailureCaption();
        _message.Visibility = _failure is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Formats the retained reason using the current display language without interpreting source identifiers.</summary>
    /// <returns>Empty text when no failure is retained, otherwise its localized presentation.</returns>
    private string FailureCaption()
    {
        return _failure is null ? "" : Strings.Format("SceneSelection.Unavailable", _failure);
    }

    /// <summary>Clears metadata and native rows while suppressing their programmatic selection notifications.</summary>
    private void ClearBindingCore()
    {
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            _document = null;
            _selectedIndex = -1;
            _canSelect = false;
            _busy = false;
            _failure = null;
            ClearItems();
        }
        finally
        {
            _updating = wasUpdating;
        }

        RefreshAvailability();
    }

    /// <summary>Releases this controller's item bindings without disposing the borrowed localization service.</summary>
    private void ClearItems()
    {
        _selector.ItemsSource = null;
        foreach (var item in _items)
        {
            if (item is null)
            {
                continue;
            }

            if (item.Content is TextBlock caption)
            {
                _window.Localization.SetRaw(caption, TextBlock.TextProperty, caption.Text);
            }

            _window.Localization.SetRaw(item, AutomationProperties.NameProperty, AutomationProperties.GetName(item));
        }

        _items = [];
    }

    /// <summary>Rejects changes after disposal or from outside the native control's dispatcher.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects cross-thread mutation of the retained native selector.</summary>
    private void VerifyAccess()
    {
        if (!_selector.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Scene selection controls require their owning WinUI thread.");
        }
    }
}
