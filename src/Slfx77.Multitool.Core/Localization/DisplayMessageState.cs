namespace Slfx77.Multitool.Core.Localization;

/// <summary>Retains a display message while relinquishing ownership when external source data replaces its value.</summary>
/// <remarks>The presentation owner serializes access; this state never changes process cultures or owns source operations.</remarks>
public sealed class DisplayMessageState
{
    private string? _last;
    private Func<IStringCatalog, string>? _render;

    /// <summary>Whether a retained message still owns the displayed property.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Captures a resource identifier and a copy of the formatting argument array.</summary>
    /// <param name="key">The invariant display resource.</param>
    /// <param name="arguments">Immutable argument values; ordinary strings remain source data.</param>
    public void SetMessage(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        var captured = (object?[])arguments.Clone();
        SetRenderer(catalog => captured.Length == 0 ? catalog.GetString(key) : catalog.Format(key, captured));
    }

    /// <summary>Captures a pure display formatter and restores localization ownership.</summary>
    /// <param name="render">A formatter that must not alter source, selection, or operation state.</param>
    public void SetRenderer(Func<IStringCatalog, string> render)
    {
        ArgumentNullException.ThrowIfNull(render);
        _render = render;
        IsActive = true;
    }

    /// <summary>Releases ownership when a value written by another producer differs from the last display value.</summary>
    /// <param name="value">The externally observed property text.</param>
    public void Observe(string? value)
    {
        if (!string.Equals(value, _last, StringComparison.Ordinal))
        {
            IsActive = false;
        }
    }

    /// <summary>Releases ownership explicitly, including when raw data equals the former translation.</summary>
    public void Clear()
    {
        IsActive = false;
    }

    /// <summary>Formats an active message and records the exact value the UI will assign.</summary>
    /// <param name="catalog">One immutable display catalog snapshot.</param>
    /// <returns>The formatted display value.</returns>
    /// <exception cref="InvalidOperationException">External data has already replaced this display message.</exception>
    public string Render(IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!IsActive || _render is null)
        {
            throw new InvalidOperationException("The display message no longer owns this property.");
        }

        _last = _render(catalog);
        return _last;
    }

    /// <summary>Resolves the underlying label for caption matching without reclaiming a decorated property.</summary>
    /// <param name="catalog">The requested display or invariant comparison catalog.</param>
    /// <param name="fallback">The value for a property that has never had a formatter.</param>
    /// <returns>The retained caption or fallback.</returns>
    public string Resolve(IStringCatalog catalog, string fallback)
    {
        return _render?.Invoke(catalog) ?? fallback;
    }
}
