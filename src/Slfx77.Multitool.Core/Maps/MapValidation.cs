using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Small shared validation helpers for immutable map presentation values.</summary>
internal static class MapValidation
{
    /// <summary>Rejects non-finite positions before they reach transforms or native drawing.</summary>
    internal static void Point(MapPoint point, string parameter)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentOutOfRangeException(parameter);
    }

    /// <summary>Rejects the uninitialized rectangle value at document admission boundaries.</summary>
    internal static void Rectangle(MapRectangle bounds, string parameter)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new ArgumentOutOfRangeException(parameter);
    }

    /// <summary>Rejects non-finite coordinate basis vectors.</summary>
    internal static void Vector(Vector3 value, string parameter)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
            throw new ArgumentOutOfRangeException(parameter);
    }

    /// <summary>Checks normalized straight-alpha color components.</summary>
    internal static void Color(Vector4 value, string parameter)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) ||
            !float.IsFinite(value.W) ||
            value.X < 0 || value.X > 1 || value.Y < 0 || value.Y > 1 ||
            value.Z < 0 || value.Z > 1 || value.W < 0 || value.W > 1)
            throw new ArgumentOutOfRangeException(parameter);
    }

    /// <summary>Copies a bounded collection so later edits cannot replace retained items.</summary>
    internal static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> items, int maximum, string parameter)
    {
        ArgumentNullException.ThrowIfNull(items, parameter);
        if (items.Count > maximum) throw new ArgumentOutOfRangeException(parameter);
        var copy = new T[items.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            if (items[index] is null)
                throw new ArgumentException("A map collection cannot contain null items.", parameter);
            copy[index] = items[index];
        }

        return Array.AsReadOnly(copy);
    }
}
