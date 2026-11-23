namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Applies shared bounded domains without rewriting machine or source identities.</summary>
internal static class ModelSourceGuard
{
    /// <summary>Rejects blank or excessive text before a collection retains it.</summary>
    internal static void Text(string? value, string parameterName, int maximumLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Length > maximumLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Text exceeds its bounded contract.");
        }
    }

    /// <summary>Validates an explicit application-namespaced format identifier without changing its spelling.</summary>
    internal static void FormatId(string value)
    {
        Text(value, nameof(value), 256);
        if (!value.Contains('.') || value[0] == '.' || value[^1] == '.' ||
            value.Contains("..", StringComparison.Ordinal) ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '_' and not '-'))
        {
            throw new ArgumentException("A model reader requires an explicit namespaced format identifier.",
                nameof(value));
        }
    }
}
