// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>The player's words that lead to a topic or line.</summary>
/// <param name="Text">The words as shown.</param>
/// <exception cref="ArgumentException">The text is null, empty or white space.</exception>
public sealed record ConversationPrompt(string Text)
{
    /// <summary>Gets the words as shown.</summary>
    public string Text { get; } = string.IsNullOrWhiteSpace(Text)
        ? throw new ArgumentException("The prompt text is required.", nameof(Text))
        : Text;

    /// <summary>Gets whether the player says the words aloud; null when the source does not say.</summary>
    public bool? SaidByPlayer { get; init; }
}

/// <summary>A step or picker row: one topic and its lines in the order the app gives.</summary>
/// <remarks>
///     <see cref="Kind" /> is the category word. <see cref="ShowsKind" /> says whether it is drawn beside the name;
///     false marks the plain kind, which still groups the topic. <see cref="Detail" /> is the topic's own detail.
/// </remarks>
/// <param name="Key">The topic's key.</param>
/// <param name="Name">The topic's shown name.</param>
/// <exception cref="ArgumentNullException">The key is null.</exception>
/// <exception cref="ArgumentException">The name is null, empty or white space.</exception>
public sealed record ConversationTopic(ConversationKey Key, string Name)
{
    /// <summary>Gets the topic's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));

    /// <summary>Gets the topic's shown name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("The name is required.", nameof(Name))
        : Name;

    /// <summary>Gets the topic's editor id, or null.</summary>
    public string? EditorId { get; init; }

    /// <summary>Gets the category word (app text), or null when the topic is ungrouped.</summary>
    public string? Kind { get; init; }

    /// <summary>Gets whether <see cref="Kind" /> is drawn beside the name; false for the plain kind.</summary>
    public bool ShowsKind { get; init; } = true;

    /// <summary>Gets the topic's own detail, drawn beside the name everywhere, or null.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets the player's words that lead to the topic, or null.</summary>
    public ConversationPrompt? Prompt { get; init; }

    /// <summary>Gets the topic's stored record, or null.</summary>
    public ConversationTarget? Record { get; init; }

    /// <summary>Gets the topic's lines in the order the app gives.</summary>
    public IReadOnlyList<ConversationLine> Lines { get; init; } = [];

    /// <summary>Gets the conditions every line of the topic holds, joined by AND.</summary>
    public IReadOnlyList<ConversationCondition> SharedConditions { get; init; } = [];

    /// <summary>Gets the app-built sections of the topic's stored fields.</summary>
    public IReadOnlyList<RecordSection> Sections { get; init; } = [];

    /// <summary>Gets what was not read for the topic.</summary>
    public IReadOnlyList<ConversationGap> Gaps { get; init; } = [];
}
