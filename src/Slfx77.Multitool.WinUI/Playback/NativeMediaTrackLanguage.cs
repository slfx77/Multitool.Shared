using System.Globalization;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Normalizes source language aliases without replacing an unknown language or discarding regional subtags.</summary>
internal static class NativeMediaTrackLanguage
{
    /// <summary>Returns an invariant correspondence key; absent or undetermined language remains explicitly unknown.</summary>
    /// <param name="language">The original source tag, never a translated label.</param>
    /// <returns>The normalized ISO language and retained subtags, or an empty key for unknown language.</returns>
    /// <exception cref="NotSupportedException">The tag cannot be normalized without guessing its language.</exception>
    internal static string Normalize(string? language)
    {
        if (string.IsNullOrWhiteSpace(language) || string.Equals(language, "und", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var separator = language.IndexOf('-');
        var primary = separator < 0 ? language : language[..separator];
        var suffix = separator < 0 ? string.Empty : language[separator..].ToLowerInvariant();
        if (suffix.Length > 0 &&
            suffix[1..].Split('-').Any(part => part.Length == 0 || !part.All(char.IsAsciiLetterOrDigit)))
        {
            throw new NotSupportedException("The original media language has invalid subtags.");
        }

        var alias = primary.ToLowerInvariant() switch
        {
            "eng" => "eng", "fra" or "fre" => "fra",
            _ => null
        };
        if (alias is not null)
        {
            return alias + suffix;
        }

        try
        {
            var code = CultureInfo.GetCultureInfo(primary).ThreeLetterISOLanguageName.ToLowerInvariant();
            if (code.Length == 3 && code.All(char.IsAsciiLetter))
            {
                return code + suffix;
            }
        }
        catch (CultureNotFoundException)
        {
        }

        throw new NotSupportedException("The original media language cannot be normalized for catalog binding.");
    }
}
