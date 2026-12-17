// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Shares bounded palette text and source-range admission without interpreting native data.</summary>
internal static class ScenePaletteValidation
{
    /// <summary>Checks one exact retained label or identity without trimming its source representation.</summary>
    /// <param name="value">The required source string.</param>
    /// <param name="parameter">The constructor argument reported on failure.</param>
    /// <param name="maximumCharacters">The inclusive UTF-16 character limit.</param>
    /// <param name="allowBlank">Whether this is a display label rather than an identity.</param>
    /// <returns>The retained character count.</returns>
    internal static long Text(string value, string parameter, int maximumCharacters, bool allowBlank = false)
    {
        ArgumentNullException.ThrowIfNull(value, parameter);
        if (!allowBlank)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, parameter);
        }

        if (value.Length > maximumCharacters)
        {
            throw new ArgumentOutOfRangeException(parameter, "Palette metadata exceeds its text bound.");
        }

        return value.Length;
    }

    /// <summary>Checks a retained byte extent and counts all location and asset-occurrence text.</summary>
    /// <param name="location">Original immutable source provenance, or null when unavailable.</param>
    /// <param name="byteLength">The exact retained content length, or null when original bytes were not retained.</param>
    /// <returns>The location's complete retained UTF-16 character count.</returns>
    /// <exception cref="ArgumentException">A known declared extent differs from the retained bytes.</exception>
    internal static long Location(SceneSourceLocation? location, long? byteLength)
    {
        if (location is null)
        {
            return 0;
        }

        if (byteLength is { } actual && location.ByteLength is { } declared && actual != declared)
        {
            throw new ArgumentException("The palette source extent must match its retained content length.",
                nameof(location));
        }

        var characters = Text(location.SourceIdentity, nameof(location), ScenePalette.MaximumNameCharacters);
        if (location.ElementIdentity is { } element)
        {
            characters += Text(element, nameof(location), ScenePalette.MaximumNameCharacters, true);
        }

        if (location.AssetReference is { } asset)
        {
            characters += Text(asset.SourceId, nameof(location), ScenePalette.MaximumNameCharacters);
            characters += Text(asset.Path, nameof(location), ScenePalette.MaximumNameCharacters, true);
            if (asset.OccurrenceId is { } occurrence)
            {
                characters += Text(occurrence, nameof(location), ScenePalette.MaximumNameCharacters);
            }
        }

        return characters;
    }
}
