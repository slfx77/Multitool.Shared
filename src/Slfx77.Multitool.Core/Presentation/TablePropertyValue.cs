using System.Reflection;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Resolves the existing public-property path vocabulary used by table sorting and width measurement.</summary>
public static class TablePropertyValue
{
    /// <summary>
    ///     Traverses public instance properties using the original dot-separated path rules; missing properties return
    ///     null.
    /// </summary>
    /// <param name="item">The source row or native object being inspected.</param>
    /// <param name="path">The dot-separated public instance property path.</param>
    /// <returns>The resolved value, or null for a null intermediate or missing property.</returns>
    /// <exception cref="ArgumentNullException">The property path is null.</exception>
    /// <exception cref="TargetInvocationException">A resolved source property getter throws.</exception>
    public static object? Get(object? item, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var value = item;
        foreach (var segment in GetSegments(path))
        {
            if (value == null)
            {
                return null;
            }

            var property = value.GetType().GetProperty(
                segment,
                BindingFlags.Instance | BindingFlags.Public);
            if (property == null)
            {
                return null;
            }

            value = property.GetValue(value);
        }

        return value;
    }

    /// <summary>Resolves the notification root with the same normalization used for reflected value traversal.</summary>
    /// <param name="path">The dot-separated public instance property path.</param>
    /// <returns>The first nonempty normalized segment, or an empty string when none exists.</returns>
    internal static string GetRootProperty(string path)
    {
        var segments = GetSegments(path);
        return segments.Length == 0 ? "" : segments[0];
    }

    /// <summary>Splits a property path using the shared whitespace and empty-segment policy.</summary>
    /// <param name="path">The authored property path.</param>
    /// <returns>The ordered nonempty trimmed segments.</returns>
    private static string[] GetSegments(string path)
    {
        return path.Split('.',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
