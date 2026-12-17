namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises user-defined string equality without alternate span lookup support.</summary>
internal sealed class CustomPathComparer : StringComparer
{
    private readonly StringComparer _inner;

    /// <summary>Selects a built-in comparison rule while exposing only string-based operations.</summary>
    /// <param name="linguistic">Whether to use invariant linguistic equality instead of ordinal case folding.</param>
    internal CustomPathComparer(bool linguistic = false)
    {
        _inner = linguistic ? InvariantCulture : OrdinalIgnoreCase;
    }

    /// <summary>Orders source paths using the selected built-in comparer.</summary>
    /// <param name="x">The first path, or null.</param>
    /// <param name="y">The second path, or null.</param>
    /// <returns>The underlying ordering result.</returns>
    public override int Compare(string? x, string? y)
    {
        return _inner.Compare(x, y);
    }

    /// <summary>Compares complete source paths without changing their spelling.</summary>
    /// <param name="x">The first path, or null.</param>
    /// <param name="y">The second path, or null.</param>
    /// <returns>Whether the paths are equal under the selected rules.</returns>
    public override bool Equals(string? x, string? y)
    {
        return _inner.Equals(x, y);
    }

    /// <summary>Hashes a non-null source path using the same rules as equality.</summary>
    /// <param name="obj">The source path.</param>
    /// <returns>The underlying hash.</returns>
    /// <exception cref="ArgumentNullException">The path is null.</exception>
    public override int GetHashCode(string obj)
    {
        return _inner.GetHashCode(obj);
    }
}
