namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides mutable adapter metadata, value equality and observable borrowed-resource ownership.</summary>
/// <param name="name">The searchable display name used by value equality.</param>
/// <param name="path">An optional second search field.</param>
/// <param name="eligible">Whether the adapter's independent filter admits the item.</param>
internal sealed class BrowserFilterTestItem(string name, string? path = null, bool eligible = true) : IDisposable
{
    /// <summary>The mutable display name, allowing a repeated filter to observe updated metadata.</summary>
    public string Name { get; set; } = name;

    /// <summary>An optional source path, independent of the display label.</summary>
    public string? Path { get; } = path;

    /// <summary>The adapter's domain-specific eligibility result.</summary>
    public bool Eligible { get; } = eligible;

    /// <summary>Whether a caller has explicitly released this fixture's resource.</summary>
    public bool Disposed { get; private set; }

    /// <summary>Records disposal so tests can detect accidental ownership by filtering.</summary>
    public void Dispose()
    {
        Disposed = true;
    }

    /// <summary>Compares labels by value so tests detect accidental use of value equality for item identity.</summary>
    /// <param name="obj">The other possible fixture item.</param>
    /// <returns>Whether the labels are ordinally equal.</returns>
    public override bool Equals(object? obj)
    {
        return obj is BrowserFilterTestItem item &&
               StringComparer.Ordinal.Equals(Name, item.Name);
    }

    /// <summary>Hashes the current label consistently with the fixture's value equality.</summary>
    /// <returns>The ordinal label hash.</returns>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Name);
    }
}
