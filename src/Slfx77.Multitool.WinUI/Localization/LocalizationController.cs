using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Owns one window's live display bindings without owning or recreating its controls.</summary>
/// <remarks>Construct, bind, change language, and dispose on the window's UI thread.</remarks>
public sealed class LocalizationController : IDisposable
{
    private static readonly DependencyProperty BindingsProperty = DependencyProperty.RegisterAttached(
        "DisplayBindings", typeof(object), typeof(Localization), new PropertyMetadata(null));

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

    /// <summary>Detaches all surviving observers after the window has drained its source and settings work.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Language.Changed -= OnLanguageChanged;
        foreach (var weak in _bindings)
        {
            if (weak.TryGetTarget(out var binding))
            {
                binding.Detach();
            }
        }

        _bindings.Clear();
    }

    /// <summary>Binds a key and copied arguments to an existing display property.</summary>
    /// <param name="target">The existing control or detached flyout item.</param>
    /// <param name="property">The display dependency property.</param>
    /// <param name="key">The invariant resource key.</param>
    /// <param name="arguments">Captured values; only explicit ResourceArgument values are translated.</param>
    public void Bind(DependencyObject target, DependencyProperty property, string key, params object?[] arguments)
    {
        Bind(target, property, CreateResourceRenderer(key, arguments));
    }

    /// <summary>Binds a pure display formatter without rerunning its source operation.</summary>
    /// <param name="target">The existing control.</param>
    /// <param name="property">The display dependency property.</param>
    /// <param name="render">A presentation-only formatter over the current catalog.</param>
    public void Bind(DependencyObject target, DependencyProperty property, Func<IStringCatalog, string> render)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(render);
        Localization.ClearPending(target, property);
        Localization.AssignContext(target, this);
        var properties = GetTargetBindings(target, true)!;
        if (!properties.TryGetValue(property, out var binding))
        {
            binding = new DisplayBinding(target, property);
            properties.Add(property, binding);
            _bindings.Add(new WeakReference<DisplayBinding>(binding));
        }

        binding.Set(render);
        binding.Apply(Language.Catalog);
        Localization.ApplyPending(target);
    }

    /// <summary>Binds one selector's retained visual and accessible caption to a resource with copied arguments.</summary>
    /// <param name="item">An existing plain-caption item whose identity and tag remain unchanged.</param>
    /// <param name="key">The invariant resource key.</param>
    /// <param name="arguments">Captured values; explicit ResourceArgument values resolve with the display catalog.</param>
    /// <exception cref="ArgumentException">The key is blank or the item uses unsupported content or templates.</exception>
    /// <exception cref="ObjectDisposedException">This window's controller has retired.</exception>
    public void BindChoice(ComboBoxItem item, string key, params object?[] arguments)
    {
        BindChoice(item, CreateResourceRenderer(key, arguments));
    }

    /// <summary>Binds one selector caption in place so closed selections refresh without selection notifications.</summary>
    /// <param name="item">An existing item containing a TextBlock, a plain string, or no content.</param>
    /// <param name="render">A pure display formatter reused by the visual caption and accessible name.</param>
    /// <exception cref="ArgumentNullException">The item or formatter is null.</exception>
    /// <exception cref="ArgumentException">The item uses arbitrary content or a custom content template.</exception>
    /// <exception cref="ObjectDisposedException">This window's controller has retired.</exception>
    public void BindChoice(ComboBoxItem item, Func<IStringCatalog, string> render)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(render);
        var caption = ComboBoxCaption.GetOrCreateCaption(item);
        // Retire any prior content binding without moving a selected label out of WinUI's presenter.
        SetRaw(item, ContentControl.ContentProperty, item.Content);
        Bind(caption, TextBlock.TextProperty, render);
        Bind(item, AutomationProperties.NameProperty, render);
    }

    /// <summary>Publishes raw data while retiring any former display binding, even for equal text.</summary>
    /// <param name="target">The existing object.</param>
    /// <param name="property">The property being returned to the data producer.</param>
    /// <param name="value">The exact untranslated source value.</param>
    public void SetRaw(DependencyObject target, DependencyProperty property, object? value)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        Localization.ClearPending(target, property);
        if (GetTargetBindings(target, false) is { } properties && properties.TryGetValue(property, out var binding))
        {
            binding.Clear();
        }

        target.SetValue(property, value);
    }

    /// <summary>Resolves an underlying caption without changing its current visual decoration.</summary>
    /// <param name="target">The existing object.</param>
    /// <param name="property">The registered display property.</param>
    /// <param name="fallback">The value for an unregistered property.</param>
    /// <param name="catalog">Optional explicit catalog for legacy invariant caption matching.</param>
    /// <returns>The retained resource value or fallback.</returns>
    public string Resolve(DependencyObject target, DependencyProperty property, string fallback,
        IStringCatalog? catalog = null)
    {
        return GetTargetBindings(target, false) is { } properties && properties.TryGetValue(property, out var binding)
            ? binding.Resolve(catalog ?? Language.Catalog, fallback)
            : fallback;
    }

    /// <summary>Keeps caption lookup with the native target rather than a collectible managed wrapper.</summary>
    /// <param name="target">The existing native display target.</param>
    /// <param name="create">Whether a new registration may allocate target-local state.</param>
    /// <returns>This controller's property bindings, or null when lookup finds no registration.</returns>
    /// <remarks>The controller retains bindings weakly; the registry contains no strong reference to its target.</remarks>
    private Dictionary<DependencyProperty, DisplayBinding>? GetTargetBindings(DependencyObject target, bool create)
    {
        ArgumentNullException.ThrowIfNull(target);
        var owners = target.GetValue(BindingsProperty)
            as ConditionalWeakTable<LocalizationController, Dictionary<DependencyProperty, DisplayBinding>>;
        if (owners is null)
        {
            if (!create)
            {
                return null;
            }

            owners = new ConditionalWeakTable<LocalizationController, Dictionary<DependencyProperty, DisplayBinding>>();
            target.SetValue(BindingsProperty, owners);
        }

        if (create)
        {
            return owners.GetOrCreateValue(this);
        }

        return owners.TryGetValue(this, out var properties) ? properties : null;
    }

    /// <summary>Registers semicolon-separated Property=Resource declarations from authored XAML.</summary>
    /// <param name="target">The existing resource target.</param>
    /// <param name="declarations">Explicit display-only mappings.</param>
    /// <exception cref="ArgumentException">A declaration or property is unsupported.</exception>
    public void BindKeys(DependencyObject target, string declarations)
    {
        VisitKeyDeclarations(target, declarations, (property, key) => Bind(target, property, key));
    }

    /// <summary>Captures resource values once for both owned and not-yet-owned declarations.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Values copied at declaration time; explicit ResourceArgument values resolve at display time.</param>
    /// <returns>The existing display formatter, independent of any window or controller.</returns>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    internal static Func<IStringCatalog, string> CreateResourceRenderer(string key, object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        var captured = (object?[])arguments.Clone();
        return catalog => captured.Length == 0
            ? catalog.GetString(key)
            : catalog.Format(key, captured.Select(value => value is ResourceArgument resource
                ? catalog.GetString(resource.Key)
                : value).ToArray());
    }

    /// <summary>Uses one parser and property vocabulary for immediate and deferred XAML declarations.</summary>
    /// <param name="target">The existing target used to resolve typed display properties.</param>
    /// <param name="declarations">Semicolon-separated Property=Resource declarations.</param>
    /// <param name="bind">Receives each validated property and key synchronously in authored order.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">A declaration or display property is unsupported.</exception>
    internal static void VisitKeyDeclarations(DependencyObject target, string declarations,
        Action<DependencyProperty, string> bind)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(bind);
        foreach (var pair in declarations.Split(';',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0 || separator == pair.Length - 1)
            {
                throw new ArgumentException("A display binding requires Property=Resource.", nameof(declarations));
            }

            bind(DisplayProperty.Resolve(target, pair[..separator]), pair[(separator + 1)..]);
        }
    }

    /// <summary>Registers all authored resource-property suffixes under a former MRT UID prefix.</summary>
    /// <param name="target">The existing resource target.</param>
    /// <param name="uid">The invariant resource prefix.</param>
    public void BindUid(DependencyObject target, string uid)
    {
        var prefix = uid + ".";
        foreach (var key in _resourcePropertyKeys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
            {
                Bind(target, DisplayProperty.Resolve(target, key[prefix.Length..]), key);
            }
        }
    }

    /// <summary>Refreshes live properties from one immutable catalog snapshot and prunes collected controls.</summary>
    /// <param name="sender">The window's display-language service.</param>
    /// <param name="args">The applied selection notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        var catalog = Language.Catalog;
        for (var index = _bindings.Count - 1; index >= 0; index--)
        {
            if (!_bindings[index].TryGetTarget(out var binding) || !binding.Apply(catalog))
            {
                _bindings.RemoveAt(index);
            }
        }
    }
}
