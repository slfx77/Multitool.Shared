using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Owns one presentation value while allowing its existing target to be collected.</summary>
internal sealed class DisplayBinding
{
    private readonly long _callback;
    private readonly DisplayMessageState _message = new();
    private readonly DependencyProperty _property;
    private readonly WeakReference<DependencyObject> _target;
    private bool _applying;

    /// <summary>Observes a display property without retaining its target strongly.</summary>
    /// <param name="target">The retained XAML object.</param>
    /// <param name="property">The display property to observe.</param>
    internal DisplayBinding(DependencyObject target, DependencyProperty property)
    {
        _target = new WeakReference<DependencyObject>(target);
        _property = property;
        _callback = target.RegisterPropertyChangedCallback(property, OnPropertyChanged);
    }

    /// <summary>Replaces the presentation formatter and restores ownership.</summary>
    /// <param name="render">A pure formatter over one coherent catalog snapshot.</param>
    internal void Set(Func<IStringCatalog, string> render)
    {
        _message.SetRenderer(render);
    }

    /// <summary>Releases ownership before a raw assignment, including one equal to the previous display value.</summary>
    internal void Clear()
    {
        _message.Clear();
    }

    /// <summary>Resolves a retained label independently of temporary sorting decorations.</summary>
    /// <param name="catalog">The selected or explicit comparison catalog.</param>
    /// <param name="fallback">Text for a property with no retained formatter.</param>
    /// <returns>The underlying localized label or fallback.</returns>
    internal string Resolve(IStringCatalog catalog, string fallback)
    {
        return _message.Resolve(catalog, fallback);
    }

    /// <summary>Refreshes still-owned text in place on its UI thread.</summary>
    /// <param name="catalog">One catalog snapshot shared by this refresh pass.</param>
    /// <returns>Whether the target is alive.</returns>
    internal bool Apply(IStringCatalog catalog)
    {
        if (!_target.TryGetTarget(out var target))
        {
            return false;
        }

        if (!_message.IsActive)
        {
            return true;
        }

        _applying = true;
        try
        {
            target.SetValue(_property, _message.Render(catalog));
        }
        finally
        {
            _applying = false;
        }

        return true;
    }

    /// <summary>Unregisters the observer when the owning window is disposed.</summary>
    internal void Detach()
    {
        _message.Clear();
        if (_target.TryGetTarget(out var target))
        {
            target.UnregisterPropertyChangedCallback(_property, _callback);
        }
    }

    /// <summary>Releases a display property when application code publishes different source data.</summary>
    /// <param name="sender">The existing property owner.</param>
    /// <param name="property">The changed property.</param>
    private void OnPropertyChanged(DependencyObject sender, DependencyProperty property)
    {
        if (!_applying)
        {
            _message.Observe(sender.GetValue(property) as string);
        }
    }
}
