// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One note a world scene presenter publishes about the shown scene: a resource key, its arguments and its kind.</summary>
/// <remarks>
///     Notes are never drawn over the scene (owner request, October 2026). A presenter publishes them; a host shows the
///     warnings in its own status line, and a consumer may log them. The key and arguments are kept, not the text, so the
///     note renders in whatever language the reader chooses (<see cref="Render" />). The arguments are copied.
/// </remarks>
public sealed class WorldSceneNote
{
    private readonly object?[] _arguments;

    /// <summary>Validates and retains one note.</summary>
    /// <param name="key">The nonblank resource key of the note's text, such as <c>WorldScene.MissingModels</c>.</param>
    /// <param name="arguments">The format arguments, in order; copied.</param>
    /// <param name="kind">Whether the note is a warning or information.</param>
    /// <exception cref="ArgumentNullException">The key or the arguments are null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public WorldSceneNote(string key, IReadOnlyList<object?> arguments, WorldSceneNoteKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        Key = key;
        _arguments = [.. arguments];
        Arguments = Array.AsReadOnly(_arguments);
        Kind = kind;
    }

    /// <summary>Gets the resource key of the note's text.</summary>
    public string Key { get; }

    /// <summary>Gets a read-only view of the copied format arguments, in order.</summary>
    public IReadOnlyList<object?> Arguments { get; }

    /// <summary>Gets whether the note is a warning or information.</summary>
    public WorldSceneNoteKind Kind { get; }

    /// <summary>Creates a note with the kind <see cref="KindOf" /> gives its key.</summary>
    /// <param name="key">The nonblank resource key.</param>
    /// <param name="arguments">The format arguments, in order; copied.</param>
    /// <returns>The note.</returns>
    /// <exception cref="ArgumentNullException">The key or the arguments are null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public static WorldSceneNote Create(string key, IReadOnlyList<object?> arguments)
    {
        return new WorldSceneNote(key, arguments, KindOf(key));
    }

    /// <summary>Classifies a note key of the shared world scene presenter.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>
    ///     Information for the notes on how the shown scene was prepared (<c>WorldScene.LayersLowered</c>,
    ///     <c>WorldScene.SourcesLowered</c> and <c>WorldScene.Skipped</c>); Warning for every other key, such as
    ///     <c>WorldScene.MissingModels</c>, <c>WorldScene.Duplicates</c> and <c>WorldScene.Failed</c>, so a note added
    ///     later stays visible until it is classified.
    /// </returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public static WorldSceneNoteKind KindOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key switch
        {
            "WorldScene.LayersLowered" or "WorldScene.SourcesLowered" or "WorldScene.Skipped" =>
                WorldSceneNoteKind.Information,
            _ => WorldSceneNoteKind.Warning
        };
    }

    /// <summary>Renders the note's text in a catalog's language.</summary>
    /// <param name="catalog">The catalog, such as the shared catalog of the display language or of en-US for a log.</param>
    /// <returns>The text: the key's string without arguments, else the key's format with the arguments.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    public string Render(IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return _arguments.Length == 0 ? catalog.GetString(Key) : catalog.Format(Key, _arguments);
    }
}
