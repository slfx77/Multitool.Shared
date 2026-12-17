using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Data;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Maintains one actual splitter binding while preserving application names and style overrides.</summary>
/// <remarks>
///     Owned only by its styled target. All calls occur on that target's UI thread. Native name changes
///     run on the dispatcher after synchronous style updates finish; queued work retains the target weakly.
/// </remarks>
internal sealed class SplitterNameBinding : IDisposable
{
    private const string ToolkitDefaultName =
        "ms-resource://CommunityToolkit.WinUI.Controls.Sizers/CommunityToolkit.WinUI.Controls.Sizers/Resources/WCT_SizerBase_AutomationName";

    private readonly DispatcherQueue _dispatcher;
    private readonly long _nameCallback;
    private readonly long _styleCallback;
    private readonly WeakReference<FrameworkElement> _target;
    private readonly long _textCallback;
    private Binding? _binding;
    private bool _disposed;
    private bool _loaded;
    private bool _queued;
    private bool _updating;

    /// <summary>Observes the retained target and schedules its default after native style application finishes.</summary>
    /// <param name="target">The actual splitter, with its existing shared localized text and optional window owner.</param>
    internal SplitterNameBinding(FrameworkElement target)
    {
        _target = new WeakReference<FrameworkElement>(target);
        _dispatcher = target.DispatcherQueue;
        _loaded = target.IsLoaded;
        _nameCallback = target.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, OnPropertyChanged);
        _styleCallback = target.RegisterPropertyChangedCallback(FrameworkElement.StyleProperty, OnPropertyChanged);
        _textCallback =
            target.RegisterPropertyChangedCallback(SplitterPresentation.LocalizedNameProperty, OnPropertyChanged);
        target.Loaded += OnLoaded;
        target.Unloaded += OnUnloaded;
        try
        {
            QueueRefresh();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Retires observers immediately and defers removal of only the binding installed by this helper.</summary>
    /// <remarks>
    ///     Native clearing waits for style processing to unwind and for a connected target.
    ///     A detached target keeps only loading observers until retirement can preserve or clear its exact binding safely.
    /// </remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_target.TryGetTarget(out var target))
        {
            target.UnregisterPropertyChangedCallback(AutomationProperties.NameProperty, _nameCallback);
            target.UnregisterPropertyChangedCallback(FrameworkElement.StyleProperty, _styleCallback);
            target.UnregisterPropertyChangedCallback(SplitterPresentation.LocalizedNameProperty, _textCallback);
        }

        if (_binding is null)
        {
            DetachLoadingObservers();
            return;
        }

        QueueRefresh();
    }

    /// <summary>Checks whether the actual native binding still belongs to this default-name helper.</summary>
    /// <returns>False after any application assignment or replacement binding, including an equal-value assignment.</returns>
    private bool OwnsCurrentBinding()
    {
        return _loaded && _binding is not null &&
               _target.TryGetTarget(out var target) &&
               ReferenceEquals(target.GetBindingExpression(AutomationProperties.NameProperty)?.ParentBinding, _binding);
    }

    /// <summary>Coalesces reconciliation without mutating the native name inside a style or property callback.</summary>
    /// <remarks>A stopped dispatcher needs no retired display cleanup after observers are detached.</remarks>
    /// <exception cref="InvalidOperationException">The dispatcher rejects reconciliation for an active helper.</exception>
    private void QueueRefresh()
    {
        if (!_loaded || _queued)
        {
            return;
        }

        _queued = true;
        if (_dispatcher.TryEnqueue(DispatcherQueuePriority.Low, RunQueuedRefresh))
        {
            return;
        }

        _queued = false;
        if (_disposed)
        {
            return;
        }

        throw new InvalidOperationException("The splitter dispatcher rejected deferred name reconciliation.");
    }

    /// <summary>Reconciles one surviving target, or conditionally clears a retired helper's own native binding.</summary>
    /// <remarks>No source, control or window is retained strongly by the queued helper.</remarks>
    private void RunQueuedRefresh()
    {
        _queued = false;
        // A retained managed element can outlive its native binding infrastructure during window teardown.
        // Loading events provide this gate without querying the disconnected native object.
        if (!_loaded)
        {
            return;
        }

        if (!_target.TryGetTarget(out var target))
        {
            return;
        }

        if (_disposed)
        {
            if (OwnsCurrentBinding())
            {
                target.ClearValue(AutomationProperties.NameProperty);
            }

            _binding = null;
            DetachLoadingObservers();
            return;
        }

        Refresh();
    }

    /// <summary>Reconciles native property ownership without replacing application values or bindings.</summary>
    /// <remarks>
    ///     The existing localized-text callback replaces only this helper's scalar-source binding when
    ///     its text changes. No custom property path is required. Reentrant callbacks schedule a later coalesced pass.
    /// </remarks>
    private void Refresh()
    {
        if (_disposed || !_loaded || _updating || !_target.TryGetTarget(out var target))
        {
            return;
        }

        _updating = true;
        try
        {
            var owned = OwnsCurrentBinding();
            if (HasStyleName(target.Style))
            {
                if (owned)
                {
                    target.ClearValue(AutomationProperties.NameProperty);
                }

                return;
            }

            if (!owned && target.ReadLocalValue(AutomationProperties.NameProperty) !=
                DependencyProperty.UnsetValue)
            {
                return;
            }

            var text = SplitterPresentation.GetLocalizedName(target);
            if (owned && string.Equals(_binding!.Source as string, text, StringComparison.Ordinal))
            {
                return;
            }

            var previous = _binding;
            _binding = new Binding { Source = text, Mode = BindingMode.OneWay };
            try
            {
                target.SetBinding(AutomationProperties.NameProperty, _binding);
            }
            catch
            {
                if (!OwnsCurrentBinding())
                {
                    _binding = previous;
                }

                throw;
            }
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Finds the nearest explicit name setter, preserving application style values above the Toolkit URI.</summary>
    /// <param name="style">The target's currently applied explicit style and its finite BasedOn chain.</param>
    /// <returns>True for any nearest name setter except the exact unresolved Toolkit default.</returns>
    private static bool HasStyleName(Style? style)
    {
        for (var current = style; current is not null; current = current.BasedOn)
        for (var index = current.Setters.Count - 1; index >= 0; index--)
        {
            if (current.Setters[index] is Setter setter && setter.Property == AutomationProperties.NameProperty)
            {
                return setter.Value is not string text ||
                       !string.Equals(text, ToolkitDefaultName, StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>Schedules ownership reconciliation after an actual name, style or localized-default change.</summary>
    /// <param name="sender">The retained target.</param>
    /// <param name="property">The observed dependency property.</param>
    private void OnPropertyChanged(DependencyObject sender, DependencyProperty property)
    {
        QueueRefresh();
    }

    /// <summary>Schedules the final applied-style check after native initialization without recreating any control.</summary>
    /// <param name="sender">The retained target.</param>
    /// <param name="args">Its native loading notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _loaded = true;
        QueueRefresh();
    }

    /// <summary>Suspends queued native binding access when the target leaves the tree, including window destruction.</summary>
    /// <param name="sender">The retained target.</param>
    /// <param name="args">Its native unloading notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _loaded = false;
    }

    /// <summary>Releases the remaining loading observers once no owned native binding needs deferred retirement.</summary>
    private void DetachLoadingObservers()
    {
        _loaded = false;
        if (!_target.TryGetTarget(out var target))
        {
            return;
        }

        target.Loaded -= OnLoaded;
        target.Unloaded -= OnUnloaded;
    }
}
