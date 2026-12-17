// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>Stored marks on a line.</summary>
[Flags]
public enum ConversationLineFlags
{
    /// <summary>No marks.</summary>
    None = 0,

    /// <summary>The line ends the conversation.</summary>
    EndsConversation = 1
}

/// <summary>A check on a line or link: the app's words for the skill, the level and an outcome.</summary>
/// <param name="Skill">The app's word for the skill checked.</param>
/// <param name="Level">The app's words for the level needed, or null.</param>
/// <param name="Outcome">The app's words for an outcome, or null.</param>
/// <exception cref="ArgumentException">The skill is null, empty or white space.</exception>
public sealed record ConversationCheck(string Skill, string? Level = null, string? Outcome = null)
{
    /// <summary>Gets the app's word for the skill checked.</summary>
    public string Skill { get; } = string.IsNullOrWhiteSpace(Skill)
        ? throw new ArgumentException("The skill is required.", nameof(Skill))
        : Skill;
}

/// <summary>
///     One line record (a variant) inside a topic. Media sit on parts; a media-only line has one part with Text
///     null.
/// </summary>
/// <param name="Key">The line's key.</param>
/// <param name="Topic">The key of the topic that holds the line.</param>
/// <exception cref="ArgumentNullException">The key or the topic is null.</exception>
public sealed record ConversationLine(ConversationKey Key, ConversationKey Topic)
{
    private const ConversationLineFlags DefinedFlags = ConversationLineFlags.EndsConversation;

    private readonly ConversationLineFlags _flags;

    /// <summary>Gets the line's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));

    /// <summary>Gets the key of the topic that holds the line.</summary>
    public ConversationKey Topic { get; } = Topic ?? throw new ArgumentNullException(nameof(Topic));

    /// <summary>Gets the line's editor id, or null.</summary>
    public string? EditorId { get; init; }

    /// <summary>Gets the owning anchor's key, or null when the line belongs to every anchor of its topic.</summary>
    public ConversationKey? Anchor { get; init; }

    /// <summary>Gets the line's own label, such as "1b"; null shows the 1-based position.</summary>
    public string? NumberText { get; init; }

    /// <summary>Gets the chronology supplied by the source, such as a quest stage, when available.</summary>
    public int? StoryOrder { get; init; }

    /// <summary>Gets the speaker as the line names it, or null.</summary>
    public ConversationSpeakerRef? Speaker { get; init; }

    /// <summary>Gets the line's response steps in order.</summary>
    public IReadOnlyList<ConversationPart> Parts { get; init; } = [];

    /// <summary>Gets the player's words that lead to the line, or null.</summary>
    public ConversationPrompt? Prompt { get; init; }

    /// <summary>Gets the check on the line, or null.</summary>
    public ConversationCheck? Check { get; init; }

    /// <summary>Gets the line's stored marks.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value has a bit that no mark defines.</exception>
    public ConversationLineFlags Flags
    {
        get => _flags;
        init => _flags = (value & ~DefinedFlags) == 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Flags));
    }

    /// <summary>Gets the line's conditions, joined by AND; each is one shown OR group.</summary>
    public IReadOnlyList<ConversationCondition> Conditions { get; init; } = [];

    /// <summary>Gets the line's links in stored order.</summary>
    public IReadOnlyList<ConversationLink> Links { get; init; } = [];

    /// <summary>Gets what the line does when said, in stored order.</summary>
    public IReadOnlyList<ConversationEffect> Effects { get; init; } = [];

    /// <summary>Gets the key of a line that has the same words, or null.</summary>
    public ConversationKey? SameWordsAs { get; init; }

    /// <summary>Gets the app-built sections of the line's stored rows and raw fields.</summary>
    public IReadOnlyList<RecordSection> Sections { get; init; } = [];

    /// <summary>Gets what was not read for the line.</summary>
    public IReadOnlyList<ConversationGap> Gaps { get; init; } = [];

    /// <summary>Gets where the line came from in the source, or null.</summary>
    public ConversationOrigin? Origin { get; init; }
}
