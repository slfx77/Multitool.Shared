using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Reports when a retained presentation leaves the loaded, visible visual tree.</summary>
/// <remarks>
///     All access must occur on the owner's UI thread. Only the owner and its visual ancestors'
///     <see cref="UIElement.Visibility" /> values participate; child visibility, clipping, opacity,
///     occlusion, and window activation do not. Visibility changes settle in one dispatcher callback
///     so synchronously hiding and restoring the same pane does not retire its presentation.
///     Actual unloading is an immediate departure; delayed notifications for an already remounted
///     owner are reconciled against its current ancestry. This attachment never owns media or sources.
/// </remarks>
public sealed class PresentationActivity : IDisposable
{
    private readonly Action? _onActivated;
    private readonly Action _onDeactivated;
    private readonly FrameworkElement _owner;
    private readonly List<(UIElement Element, long Token)> _registrations = [];
    private bool _disposed;
    private bool _evaluationQueued;
    private int _generation;
    private bool _loaded;
    private bool _reportedActive;
    private bool _wasActive;

    /// <summary>Preserves the existing departure-only constructor for source and binary consumers.</summary>
    /// <param name="owner">The presentation whose loaded state and visible ancestry are observed.</param>
    /// <param name="onDeactivated">The owning UI thread's playback-stop or departure callback.</param>
    /// <exception cref="ArgumentNullException">The owner or callback is null.</exception>
    public PresentationActivity(FrameworkElement owner, Action onDeactivated)
        : this(owner, onDeactivated, null)
    {
    }

    /// <summary>Observes an existing presentation without invoking its callback for an initial hidden mount.</summary>
    /// <param name="owner">The retained media body whose own visibility and visual ancestors determine activity.</param>
    /// <param name="onDeactivated">
    ///     A synchronous UI-thread callback invoked once per active-to-inactive transition. The caller owns
    ///     playback cancellation, asynchronous work, error handling, and any final stop during disposal.
    /// </param>
    /// <param name="onActivated">
    ///     Optional UI-thread wake-up after a visible load or settled inactive-to-active
    ///     transition. It requests presentation only; it must not implicitly restart stopped playback.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public PresentationActivity(FrameworkElement owner, Action onDeactivated, Action? onActivated)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(onDeactivated);
        _owner = owner;
        _onDeactivated = onDeactivated;
        _onActivated = onActivated;
        _owner.Loaded += OnLoaded;
        _owner.Unloaded += OnUnloaded;
        _loaded = _owner.IsLoaded;
        if (_loaded)
        {
            RegisterAncestors();
            _wasActive = IsActive;
            _reportedActive = _wasActive;
        }
    }

    /// <summary>Gets the current loaded and ancestor-visibility state, without waiting for a queued notification.</summary>
    /// <remarks>Returns false after disposal. Use this immediate value before applying asynchronous autoplay results.</remarks>
    public bool IsActive
    {
        get
        {
            if (_disposed || !_loaded || !_owner.IsLoaded)
            {
                return false;
            }

            for (DependencyObject? current = _owner; current is not null; current = VisualTreeHelper.GetParent(current))
            {
                if (current is UIElement { Visibility: not Visibility.Visible })
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Detaches all observations and invalidates queued work without invoking the deactivation callback.</summary>
    /// <remarks>The presentation owner remains responsible for its explicit final playback stop and source disposal.</remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _loaded = false;
        _wasActive = false;
        _reportedActive = false;
        InvalidateEvaluation();
        _owner.Loaded -= OnLoaded;
        _owner.Unloaded -= OnUnloaded;
        UnregisterAncestors();
    }

    /// <summary>Rebuilds ancestor observations for the current visual-tree lifetime.</summary>
    /// <param name="sender">The presentation owner.</param>
    /// <param name="args">The loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        var wasLoaded = _loaded;
        InvalidateEvaluation();
        UnregisterAncestors();
        _loaded = true;
        RegisterAncestors();
        if (wasLoaded)
        {
            // A new mount may be reported before the old Unloaded. Preserve any active-to-hidden transition.
            EvaluateVisibility(_generation);
            return;
        }

        _wasActive = IsActive;
        _reportedActive = _wasActive;
        if (_reportedActive)
        {
            _onActivated?.Invoke();
        }
    }

    /// <summary>Retires a detached presentation, or reconciles a delayed notification after it has remounted.</summary>
    /// <param name="sender">The presentation owner.</param>
    /// <param name="args">The unloaded notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        // A virtualized row can remove and restore its content before Unloaded is delivered.
        // Retain transition history, but observe the current mount instead of latching it inactive.
        if (_owner.IsLoaded)
        {
            InvalidateEvaluation();
            UnregisterAncestors();
            _loaded = true;
            RegisterAncestors();
            EvaluateVisibility(_generation);
            return;
        }

        var wasActive = _wasActive;
        _loaded = false;
        _wasActive = false;
        _reportedActive = false;
        InvalidateEvaluation();
        UnregisterAncestors();
        if (wasActive)
        {
            _onDeactivated();
        }
    }

    /// <summary>Registers only visibility properties on the owner and its current visual ancestors.</summary>
    private void RegisterAncestors()
    {
        for (DependencyObject? current = _owner; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement element)
            {
                var token = element.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, OnVisibilityChanged);
                _registrations.Add((element, token));
            }
        }
    }

    /// <summary>Releases every callback registered by this attachment, retaining no former ancestors.</summary>
    private void UnregisterAncestors()
    {
        foreach (var (element, token) in _registrations)
        {
            element.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
        }

        _registrations.Clear();
    }

    /// <summary>Coalesces same-dispatch visibility churn while remembering that a hidden pane became active.</summary>
    /// <param name="sender">The owner or ancestor whose visibility changed.</param>
    /// <param name="property">The registered visibility property.</param>
    private void OnVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        if (_disposed || !_loaded)
        {
            return;
        }

        if (IsActive)
        {
            _wasActive = true;
        }

        if (_evaluationQueued)
        {
            return;
        }

        _evaluationQueued = true;
        var generation = _generation;
        if (!_owner.DispatcherQueue.TryEnqueue(() => EvaluateVisibility(generation)))
        {
            EvaluateVisibility(generation);
        }
    }

    /// <summary>Notifies one settled departure without allowing stale work to affect a newer loaded lifetime.</summary>
    /// <param name="generation">The loaded lifetime that scheduled the evaluation.</param>
    private void EvaluateVisibility(int generation)
    {
        if (_disposed || generation != _generation)
        {
            return;
        }

        _evaluationQueued = false;
        var active = IsActive;
        var departed = _wasActive && !active;
        var activated = !_reportedActive && active;
        _wasActive = active;
        _reportedActive = active;
        if (departed)
        {
            _onDeactivated();
        }
        else if (activated)
        {
            _onActivated?.Invoke();
        }
    }

    /// <summary>Invalidates a former lifetime's queued evaluation without retaining any dispatcher handle.</summary>
    private void InvalidateEvaluation()
    {
        _generation++;
        _evaluationQueued = false;
    }
}
