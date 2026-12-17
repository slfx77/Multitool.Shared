using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Small shared validation helpers for immutable map presentation values.</summary>
internal static class MapValidation
{
    /// <summary>Rejects non-finite positions before they reach transforms or native drawing.</summary>
    internal static void Point(MapPoint point, string parameter)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects the uninitialized rectangle value at document admission boundaries.</summary>
    internal static void Rectangle(MapRectangle bounds, string parameter)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects non-finite coordinate basis vectors.</summary>
    internal static void Vector(Vector3 value, string parameter)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Checks normalized straight-alpha color components.</summary>
    internal static void Color(Vector4 value, string parameter)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) ||
            !float.IsFinite(value.W) ||
            value.X < 0 || value.X > 1 || value.Y < 0 || value.Y > 1 ||
            value.Z < 0 || value.Z > 1 || value.W < 0 || value.W > 1)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects a null, blank or overlong invariant identifier or content key.</summary>
    /// <param name="value">The identifier, compared ordinally by its consumers.</param>
    /// <param name="parameter">The public argument name.</param>
    internal static void Identifier([NotNull] string? value, string parameter)
    {
        Nonblank(value, parameter);
        if (value.Length > MapLimits.MaximumTextLength)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Rejects a blank or overlong optional identifier; null means the identifier is absent.</summary>
    /// <param name="value">The optional identifier.</param>
    /// <param name="parameter">The public argument name.</param>
    internal static void OptionalIdentifier(string? value, string parameter)
    {
        if (value is not null)
        {
            Identifier(value, parameter);
        }
    }

    /// <summary>Rejects a null or overlong display label; an empty label remains valid.</summary>
    /// <param name="value">The display text, retained exactly as supplied.</param>
    /// <param name="parameter">The public argument name.</param>
    internal static void Label([NotNull] string? value, string parameter)
    {
        if (value is null)
        {
            throw new ArgumentNullException(parameter);
        }

        if (value.Length > MapLimits.MaximumTextLength)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Copies a bounded set of nonblank identities into an ordinally compared immutable set.</summary>
    /// <param name="items">The caller's set, enumerated once.</param>
    /// <param name="maximum">The largest admitted number of distinct identities.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <returns>A frozen ordinal copy.</returns>
    internal static IReadOnlySet<string> IdentitySet(IReadOnlySet<string> items, int maximum, string parameter)
    {
        if (items is null)
        {
            throw new ArgumentNullException(parameter);
        }

        if (items.Count > maximum)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }

        var copy = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in items)
        {
            Nonblank(id, parameter);
            if (copy.Count >= maximum && !copy.Contains(id))
            {
                throw new ArgumentOutOfRangeException(parameter);
            }

            copy.Add(id);
        }

        return copy.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Copies a bounded collection so later edits cannot replace retained items.</summary>
    internal static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> items, int maximum, string parameter)
    {
        ArgumentNullException.ThrowIfNull(items, parameter);
        if (items.Count > maximum)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }

        var copy = new T[items.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            if (items[index] is null)
            {
                throw new ArgumentException("A map collection cannot contain null items.", parameter);
            }

            copy[index] = items[index];
        }

        return Array.AsReadOnly(copy);
    }

    /// <summary>Rejects a null, empty or whitespace-only string under the caller's public argument name.</summary>
    /// <param name="value">The required text.</param>
    /// <param name="parameter">The public argument name.</param>
    private static void Nonblank([NotNull] string? value, string parameter)
    {
        if (value is null)
        {
            throw new ArgumentNullException(parameter);
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("The value cannot be an empty string or composed entirely of whitespace.",
                parameter);
        }
    }
}
