using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the actual WinUI visibility and loaded events through a corpus-free development fixture.</summary>
/// <remarks>Invariant diagnostic labels and IDs make callback counts observable without replacing the shared observer.</remarks>
internal sealed class PresentationActivityProbe : IDisposable
{
    private readonly StackPanel _root = new() { Spacing = 8 };
    private readonly Grid _ancestor = new();
    private readonly Border _owner = new() { Visibility = Visibility.Collapsed, Padding = new Thickness(8) };
    private readonly TextBlock _child = new() { Text = "Observed presentation body" };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly PresentationActivity _activity;
    private int _deactivations;
    private bool _observerDisposed;
    private bool _disposed;

    /// <summary>Builds an initially hidden owner with controls outside its observed ancestor chain.</summary>
    /// <param name="localization">The gallery's existing window-owned context; this fixture does not own it.</param>
    public PresentationActivityProbe(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(_root, localization);
        AutomationProperties.SetAutomationId(_state, "Gallery.Activity.State");
        AutomationProperties.SetAutomationId(_owner, "Gallery.Activity.Owner");
        _owner.Child = _child;
        _ancestor.Children.Add(_owner);
        _root.Children.Add(_state);
        _root.Children.Add(_ancestor);
        _activity = new PresentationActivity(_owner, OnDeactivated);
        _owner.Loaded += OnOwnerLifetimeChanged;
        _owner.Unloaded += OnOwnerLifetimeChanged;
        AddCommandRow("ShowOwner", "Show owner", "HideOwner", "Hide owner");
        AddCommandRow("ShowAncestor", "Show ancestor", "HideAncestor", "Hide ancestor");
        AddCommandRow("Churn", "Hide and restore synchronously", "ToggleChild", "Toggle child only");
        AddCommandRow("Detach", "Detach owner", "Attach", "Remount owner");
        AddCommandRow("Dispose", "Dispose observer", "Refresh", "Read current state");
        RefreshState();
    }

    /// <summary>The one retained fixture root mounted by the gallery's optional diagnostic section.</summary>
    public FrameworkElement Root => _root;

    /// <summary>Detaches the observer and fixture lifetime subscriptions without simulating a departure.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _observerDisposed = true;
        _activity.Dispose();
        _owner.Loaded -= OnOwnerLifetimeChanged;
        _owner.Unloaded -= OnOwnerLifetimeChanged;
    }

    /// <summary>Adds two stock buttons whose actions remain accessible when the observed body is hidden.</summary>
    /// <param name="firstId">The first command's invariant identifier suffix.</param>
    /// <param name="firstLabel">Its development-only label.</param>
    /// <param name="secondId">The second command's invariant identifier suffix.</param>
    /// <param name="secondLabel">Its development-only label.</param>
    private void AddCommandRow(string firstId, string firstLabel, string secondId, string secondLabel)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(CreateCommand(firstId, firstLabel));
        row.Children.Add(CreateCommand(secondId, secondLabel));
        _root.Children.Add(row);
    }

    /// <summary>Creates a stock command without relying on translated UI text for automation lookup.</summary>
    /// <param name="id">The invariant command suffix.</param>
    /// <param name="label">The development-only label.</param>
    /// <returns>A button owned by this fixture's visual tree.</returns>
    private Button CreateCommand(string id, string label)
    {
        var button = new Button { Content = label, Tag = id };
        AutomationProperties.SetAutomationId(button, "Gallery.Activity." + id);
        button.Click += OnCommand;
        return button;
    }

    /// <summary>Performs one real visibility, visual-tree lifetime, or disposal operation for the native harness.</summary>
    /// <param name="sender">The stock button carrying its invariant command tag.</param>
    /// <param name="args">The native invocation notification.</param>
    private void OnCommand(object sender, RoutedEventArgs args)
    {
        if (_disposed || sender is not Button { Tag: string command })
        {
            return;
        }

        switch (command)
        {
            case "ShowOwner": _owner.Visibility = Visibility.Visible; break;
            case "HideOwner": _owner.Visibility = Visibility.Collapsed; break;
            case "ShowAncestor": _ancestor.Visibility = Visibility.Visible; break;
            case "HideAncestor": _ancestor.Visibility = Visibility.Collapsed; break;
            case "Churn":
                _owner.Visibility = Visibility.Collapsed;
                _owner.Visibility = Visibility.Visible;
                break;
            case "ToggleChild":
                _child.Visibility = _child.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                break;
            case "Detach": _ancestor.Children.Remove(_owner); break;
            case "Attach":
                if (!_ancestor.Children.Contains(_owner)) _ancestor.Children.Add(_owner);
                break;
            case "Dispose":
                _observerDisposed = true;
                _activity.Dispose();
                break;
            case "Refresh": break;
        }

        RefreshState();
    }

    /// <summary>Counts the observer's real callback and exposes state after its transition has been committed.</summary>
    private void OnDeactivated()
    {
        _deactivations++;
        RefreshState();
    }

    /// <summary>Exposes actual loaded/unloaded transitions after the observer's earlier registered handlers run.</summary>
    /// <param name="sender">The observed owner.</param>
    /// <param name="args">The loaded or unloaded event.</param>
    private void OnOwnerLifetimeChanged(object sender, RoutedEventArgs args) => RefreshState();

    /// <summary>Publishes invariant scalar diagnostics without changing visibility or observer state.</summary>
    private void RefreshState()
    {
        _state.Text = FormattableString.Invariant(
            $"callbacks={_deactivations}; active={_activity.IsActive}; loaded={_owner.IsLoaded}; disposed={_observerDisposed}");
    }
}
