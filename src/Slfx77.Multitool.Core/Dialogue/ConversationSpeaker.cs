// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>An adapter-made group under a speaker (records built from it, lines that name it).</summary>
/// <param name="Label">The adapter's words for the group, shown as its bucket name.</param>
/// <param name="Members">The group's members in order.</param>
/// <exception cref="ArgumentException">The label is null, empty or white space.</exception>
/// <exception cref="ArgumentNullException">The member list is null.</exception>
public sealed record ConversationSpeakerGroup(string Label, IReadOnlyList<ConversationTarget> Members)
{
    /// <summary>Gets the adapter's words for the group.</summary>
    public string Label { get; } = string.IsNullOrWhiteSpace(Label)
        ? throw new ArgumentException("The label is required.", nameof(Label))
        : Label;

    /// <summary>Gets the group's members in order.</summary>
    public IReadOnlyList<ConversationTarget> Members { get; } =
        Members ?? throw new ArgumentNullException(nameof(Members));
}

/// <summary>One speaker of the document, with the app's words for its kind.</summary>
/// <param name="Key">The speaker's key.</param>
/// <param name="Name">The speaker's shown name.</param>
/// <param name="Kind">The app's display word for the speaker's kind.</param>
/// <exception cref="ArgumentNullException">The key is null.</exception>
/// <exception cref="ArgumentException">The name or the kind is null, empty or white space.</exception>
public sealed record ConversationSpeaker(ConversationKey Key, string Name, string Kind)
{
    /// <summary>Gets the speaker's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));

    /// <summary>Gets the speaker's shown name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("The name is required.", nameof(Name))
        : Name;

    /// <summary>Gets the app's display word for the speaker's kind.</summary>
    public string Kind { get; } = string.IsNullOrWhiteSpace(Kind)
        ? throw new ArgumentException("The kind is required.", nameof(Kind))
        : Kind;

    /// <summary>Gets the speaker's editor id, or null.</summary>
    public string? EditorId { get; init; }

    /// <summary>Gets the raw speaker code or tag, or null.</summary>
    public string? Code { get; init; }

    /// <summary>Gets the second text on a speaker row, or null.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets the speaker's stored record, or null.</summary>
    public ConversationTarget? Record { get; init; }

    /// <summary>Gets the speaker's shown attributes in order.</summary>
    public IReadOnlyList<RecordField> Attributes { get; init; } = [];

    /// <summary>Gets the adapter-made groups under the speaker, in order.</summary>
    public IReadOnlyList<ConversationSpeakerGroup> Groups { get; init; } = [];

    /// <summary>Gets the speaker's own media, such as a portrait or a face.</summary>
    public IReadOnlyList<ConversationMedia> Media { get; init; } = [];

    /// <summary>Gets what was not read for the speaker.</summary>
    public IReadOnlyList<ConversationGap> Gaps { get; init; } = [];
}
