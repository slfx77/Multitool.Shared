// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>What kind of place a <see cref="ConversationSource" /> is.</summary>
public enum ConversationSourceKind
{
    /// <summary>One file.</summary>
    File,

    /// <summary>A folder of files; <see cref="ConversationSource.Origins" /> lists them in load order.</summary>
    Folder,

    /// <summary>An archive and its members.</summary>
    Archive,

    /// <summary>A memory image.</summary>
    MemoryDump,

    /// <summary>An installed copy; <see cref="ConversationSource.Origins" /> lists its files in load order.</summary>
    Install
}

/// <summary>Where the document was read from; Origins lists the contributing files in load order.</summary>
/// <param name="Kind">What kind of place the source is.</param>
/// <param name="Label">The source's shown name.</param>
/// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
/// <exception cref="ArgumentException">The label is null, empty or white space.</exception>
public sealed record ConversationSource(ConversationSourceKind Kind, string Label)
{
    /// <summary>Gets what kind of place the source is.</summary>
    public ConversationSourceKind Kind { get; } =
        Enum.IsDefined(Kind) ? Kind : throw new ArgumentOutOfRangeException(nameof(Kind));

    /// <summary>Gets the source's shown name.</summary>
    public string Label { get; } = string.IsNullOrWhiteSpace(Label)
        ? throw new ArgumentException("The label is required.", nameof(Label))
        : Label;

    /// <summary>Gets the contributing files in load order.</summary>
    public IReadOnlyList<string> Origins { get; init; } = [];
}

/// <summary>The adapter's words for the two browse groupings; SpeakerTab null means one grouping.</summary>
/// <param name="ScriptTab">The word for the grouping by anchor.</param>
/// <param name="SpeakerTab">The word for the grouping by speaker, or null when there is one grouping.</param>
/// <exception cref="ArgumentException">The script word is null, empty or white space.</exception>
public sealed record ConversationBrowseLabels(string ScriptTab, string? SpeakerTab)
{
    /// <summary>Gets the word for the grouping by anchor.</summary>
    public string ScriptTab { get; } = string.IsNullOrWhiteSpace(ScriptTab)
        ? throw new ArgumentException("The script grouping word is required.", nameof(ScriptTab))
        : ScriptTab;
}

/// <summary>One selection's conversations, built in memory when it opens; nothing is cached on disk.</summary>
/// <param name="Key">The document's key.</param>
/// <param name="Title">The document's title, the root name of its browse trees.</param>
/// <param name="Source">Where the document was read from.</param>
/// <exception cref="ArgumentNullException">The key or the source is null.</exception>
/// <exception cref="ArgumentException">The title is null, empty or white space.</exception>
public sealed record ConversationDocument(ConversationKey Key, string Title, ConversationSource Source)
{
    /// <summary>Gets the document's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));

    /// <summary>Gets the document's title.</summary>
    public string Title { get; } = string.IsNullOrWhiteSpace(Title)
        ? throw new ArgumentException("The title is required.", nameof(Title))
        : Title;

    /// <summary>Gets where the document was read from.</summary>
    public ConversationSource Source { get; } = Source ?? throw new ArgumentNullException(nameof(Source));

    /// <summary>Gets the app's caption text, such as counts and ids, or null.</summary>
    public string? Caption { get; init; }

    /// <summary>Gets the top-level anchors in source order; child anchors nest under them.</summary>
    public IReadOnlyList<ConversationAnchor> Anchors { get; init; } = [];

    /// <summary>Gets every topic once, in source order, whether or not an anchor lists it.</summary>
    public IReadOnlyList<ConversationTopic> Topics { get; init; } = [];

    /// <summary>Gets the speakers in source order.</summary>
    public IReadOnlyList<ConversationSpeaker> Speakers { get; init; } = [];

    /// <summary>Gets the media that no line record names.</summary>
    public IReadOnlyList<ConversationMedia> LooseMedia { get; init; } = [];

    /// <summary>Gets what was not read for the document as a whole.</summary>
    public IReadOnlyList<ConversationGap> Gaps { get; init; } = [];

    /// <summary>Gets the adapter's words for the browse groupings, or null.</summary>
    public ConversationBrowseLabels? BrowseLabels { get; init; }
}
