using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Retains not-yet-owned declarations on one target until the existing controller can adopt them.</summary>
/// <remarks>
///     This UI-thread state only coordinates registration. It stores no controller or language, renders
///     nothing, and holds its target weakly. The target's attached value and event subscriptions retain
///     this state without a global registry. Each adopted or superseded property releases its observer;
///     the last release detaches Loaded and clears the attached state.
/// </remarks>
internal sealed class PendingLocalizationBindings
{
    private readonly Dictionary<DependencyProperty, (Func<IStringCatalog, string> Render, long Callback)> _pending =
        new();

    private readonly WeakReference<DependencyObject> _target;
    private bool _applying;
    private bool _loadedHooked;

    /// <summary>Creates target-local registration state without borrowing a future window owner.</summary>
    /// <param name="target">The unattached or not-yet-owned display target.</param>
    internal PendingLocalizationBindings(DependencyObject target)
    {
        _target = new WeakReference<DependencyObject>(target);
    }

    /// <summary>Replaces one pending formatter and observes subsequent raw property changes.</summary>
    /// <param name="property">The display property whose previous declaration is superseded.</param>
    /// <param name="render">The controller's existing formatter with arguments already captured.</param>
    internal void Set(DependencyProperty property, Func<IStringCatalog, string> render)
    {
        if (!_target.TryGetTarget(out var target))
        {
            return;
        }

        RemoveBinding(target, property);
        try
        {
            var callback = target.RegisterPropertyChangedCallback(property, OnPropertyChanged);
            _pending.Add(property, (render, callback));
            if (!_loadedHooked && target is FrameworkElement element)
            {
                element.Loaded += OnLoaded;
                _loadedHooked = true;
            }
        }
        finally
        {
            ReleaseIfEmpty(target);
        }

        Apply();
    }

    /// <summary>Cancels one queued declaration before a newer binding or raw value takes ownership.</summary>
    /// <param name="property">The property whose pending observer and formatter are retired.</param>
    internal void Remove(DependencyProperty property)
    {
        if (!_target.TryGetTarget(out var target))
        {
            return;
        }

        RemoveBinding(target, property);
        ReleaseIfEmpty(target);
    }

    /// <summary>Transfers remaining declarations one at a time without replaying superseded snapshots.</summary>
    /// <remarks>
    ///     Each entry and its raw-value observer are removed before controller binding. Reentrant direct
    ///     binds or raw assignments can therefore cancel later entries. Only keys are snapshotted;
    ///     each formatter is read from the live dictionary immediately before adoption. Recursive drain
    ///     requests return to this same loop, which resolves the current owner for every property.
    /// </remarks>
    internal void Apply()
    {
        if (_applying || !_target.TryGetTarget(out var target))
        {
            return;
        }

        _applying = true;
        try
        {
            while (_pending.Count > 0)
            {
                foreach (var property in _pending.Keys.ToArray())
                {
                    if (Localization.GetContext(target) is not { } owner)
                    {
                        return;
                    }

                    if (!_pending.TryGetValue(property, out var declaration))
                    {
                        continue;
                    }

                    RemoveBinding(target, property);
                    owner.Bind(target, property, declaration.Render);
                }
            }
        }
        finally
        {
            _applying = false;
            ReleaseIfEmpty(target);
        }
    }

    /// <summary>Removes the formatter and unregisters exactly the observer created for that declaration.</summary>
    /// <param name="target">The still-live owning target.</param>
    /// <param name="property">The property to retire, if present.</param>
    private void RemoveBinding(DependencyObject target, DependencyProperty property)
    {
        if (_pending.Remove(property, out var previous))
        {
            target.UnregisterPropertyChangedCallback(property, previous.Callback);
        }
    }

    /// <summary>Detaches the one Loaded subscription after the last pending property retires.</summary>
    /// <param name="target">The target whose empty attached state can be released.</param>
    private void ReleaseIfEmpty(DependencyObject target)
    {
        if (_applying || _pending.Count != 0)
        {
            return;
        }

        if (_loadedHooked && target is FrameworkElement element)
        {
            element.Loaded -= OnLoaded;
            _loadedHooked = false;
        }

        Localization.ReleasePending(target, this);
    }

    /// <summary>Uses normal loading to discover the owner assigned to a visual ancestor.</summary>
    /// <param name="sender">The target entering its visual tree.</param>
    /// <param name="args">The ordinary framework loading notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Apply();
    }

    /// <summary>Honors a direct changed raw value before any deferred formatter has displayed text.</summary>
    /// <param name="sender">The target whose display property changed.</param>
    /// <param name="property">The changed property whose declaration is superseded.</param>
    /// <remarks>Equal-value raw writes must use Localization.SetRaw or LocalizationController.SetRaw explicitly.</remarks>
    private void OnPropertyChanged(DependencyObject sender, DependencyProperty property)
    {
        Remove(property);
    }
}
