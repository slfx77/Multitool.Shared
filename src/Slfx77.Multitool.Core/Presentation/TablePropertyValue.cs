using System.Reflection;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Resolves the existing public-property path vocabulary used by table sorting and width measurement.</summary>
public static class TablePropertyValue
{
    /// <summary>Traverses public instance properties using the original dot-separated path rules; missing properties return null.</summary>
    /// <param name="item">The source row or native object being inspected.</param>
    /// <param name="path">The dot-separated public instance property path.</param>
    /// <returns>The resolved value, or null for a null intermediate or missing property.</returns>
    /// <exception cref="TargetInvocationException">A resolved source property getter throws.</exception>
    public static object? Get(object? item, string path)
    {
        var value = item;
        foreach (var segment in path.Split('.',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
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
}
