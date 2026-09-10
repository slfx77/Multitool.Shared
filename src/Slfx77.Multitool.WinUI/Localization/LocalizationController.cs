using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Owns one window's live display bindings without owning or recreating its controls.</summary>
/// <remarks>Construct, bind, change language, and dispose on the window's UI thread.</remarks>
public sealed class LocalizationController : IDisposable
{
    private readonly ConditionalWeakTable<DependencyObject, Dictionary<DependencyProperty, DisplayBinding>> _targets = new();
    private readonly List<WeakReference<DisplayBinding>> _bindings = [];
    private readonly string[] _resourcePropertyKeys;
    private bool _disposed;

    /// <summary>Subscribes to the language service owned by the same window.</summary>
    /// <param name="language">The window's display catalog service.</param>
    /// <param name="resourcePropertyKeys">Optional MRT property keys used by UID-prefix declarations.</param>
    public LocalizationController(DisplayLanguage language, IEnumerable<string>? resourcePropertyKeys = null)
    {
        ArgumentNullException.ThrowIfNull(language);
        Language = language;
        _resourcePropertyKeys = resourcePropertyKeys?.ToArray() ?? [];
        Language.Changed += OnLanguageChanged;
    }

    /// <summary>The window's selected display language; machine formatting cultures are unchanged.</summary>
    public DisplayLanguage Language { get; }

    /// <summary>Binds a key and copied arguments to an existing display property.</summary>
    /// <param name="target">The existing control or detached flyout item.</param>
    /// <param name="property">The display dependency property.</param>
    /// <param name="key">The invariant resource key.</param>
    /// <param name="arguments">Captured values; only explicit ResourceArgument values are translated.</param>
    public void Bind(DependencyObject target, DependencyProperty property, string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var captured = (object?[])arguments.Clone();
        Bind(target, property, catalog => captured.Length == 0 ? catalog.GetString(key)
            : catalog.Format(key, captured.Select(value => value is ResourceArgument resource ? catalog.GetString(resource.Key) : value).ToArray()));
    }

    /// <summary>Binds a pure display formatter without rerunning its source operation.</summary>
    /// <param name="target">The existing control.</param>
    /// <param name="property">The display dependency property.</param>
    /// <param name="render">A presentation-only formatter over the current catalog.</param>
    public void Bind(DependencyObject target, DependencyProperty property, Func<IStringCatalog, string> render)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(render);
        Localization.SetContext(target, this);
        var properties = _targets.GetOrCreateValue(target);
        if (!properties.TryGetValue(property, out var binding))
        {
            binding = new(target, property);
            properties.Add(property, binding);
            _bindings.Add(new(binding));
        }
        binding.Set(render);
        binding.Apply(Language.Catalog);
    }

    /// <summary>Publishes raw data while retiring any former display binding, even for equal text.</summary>
    /// <param name="target">The existing object.</param>
    /// <param name="property">The property being returned to the data producer.</param>
    /// <param name="value">The exact untranslated source value.</param>
    public void SetRaw(DependencyObject target, DependencyProperty property, object? value)
    {
        if (_targets.TryGetValue(target, out var properties) && properties.TryGetValue(property, out var binding)) binding.Clear();
        target.SetValue(property, value);
    }

    /// <summary>Resolves an underlying caption without changing its current visual decoration.</summary>
    /// <param name="target">The existing object.</param>
    /// <param name="property">The registered display property.</param>
    /// <param name="fallback">The value for an unregistered property.</param>
    /// <param name="catalog">Optional explicit catalog for legacy invariant caption matching.</param>
    /// <returns>The retained resource value or fallback.</returns>
    public string Resolve(DependencyObject target, DependencyProperty property, string fallback, IStringCatalog? catalog = null)
        => _targets.TryGetValue(target, out var properties) && properties.TryGetValue(property, out var binding)
            ? binding.Resolve(catalog ?? Language.Catalog, fallback) : fallback;

    /// <summary>Registers semicolon-separated Property=Resource declarations from authored XAML.</summary>
    /// <param name="target">The existing resource target.</param>
    /// <param name="declarations">Explicit display-only mappings.</param>
    /// <exception cref="ArgumentException">A declaration or property is unsupported.</exception>
    public void BindKeys(DependencyObject target, string declarations)
    {
        foreach (var pair in declarations.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0 || separator == pair.Length - 1) throw new ArgumentException("A display binding requires Property=Resource.", nameof(declarations));
            Bind(target, DisplayProperty.Resolve(target, pair[..separator]), pair[(separator + 1)..]);
        }
    }

    /// <summary>Registers all authored resource-property suffixes under a former MRT UID prefix.</summary>
    /// <param name="target">The existing resource target.</param>
    /// <param name="uid">The invariant resource prefix.</param>
    public void BindUid(DependencyObject target, string uid)
    {
        var prefix = uid + ".";
        foreach (var key in _resourcePropertyKeys)
            if (key.StartsWith(prefix, StringComparison.Ordinal)) Bind(target, DisplayProperty.Resolve(target, key[prefix.Length..]), key);
    }

    /// <summary>Detaches all surviving observers after the window has drained its source and settings work.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Language.Changed -= OnLanguageChanged;
        foreach (var weak in _bindings) if (weak.TryGetTarget(out var binding)) binding.Detach();
        _bindings.Clear();
    }

    /// <summary>Refreshes live properties from one immutable catalog snapshot and prunes collected controls.</summary>
    /// <param name="sender">The window's display-language service.</param>
    /// <param name="args">The applied selection notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        var catalog = Language.Catalog;
        for (var index = _bindings.Count - 1; index >= 0; index--)
            if (!_bindings[index].TryGetTarget(out var binding) || !binding.Apply(catalog)) _bindings.RemoveAt(index);
    }
}
