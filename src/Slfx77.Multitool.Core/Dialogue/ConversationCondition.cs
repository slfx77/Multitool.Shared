// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>What a shown condition line states.</summary>
public enum ConversationConditionKind
{
    /// <summary>A stored test on the state of the source.</summary>
    Test,

    /// <summary>A choice made earlier in the conversation.</summary>
    Choice,

    /// <summary>A stored script that decides the line.</summary>
    Script,

    /// <summary>A stored value whose meaning no reader knows.</summary>
    Unread
}

/// <summary>One run of a condition line: text, an optional link, or code drawn monospace.</summary>
/// <param name="Text">The run's words as shown; not empty.</param>
/// <param name="Target">The record the run links to, or null.</param>
/// <param name="IsCode">Whether the run is code, drawn monospace.</param>
public sealed record ConversationPhrase(string Text, ConversationTarget? Target = null, bool IsCode = false)
{
    /// <summary>Gets the run's words as shown.</summary>
    /// <exception cref="ArgumentException">The value is null or empty.</exception>
    public string Text
    {
        get;
        init => field = NotEmpty(value, nameof(Text));
    } = NotEmpty(Text, nameof(Text));

    private static string NotEmpty(string value, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, name);
        return value;
    }
}

/// <summary>One shown condition line, as the source states it: one OR group of Alternatives members.</summary>
/// <remarks>A line's conditions are joined by AND. Unread is a stored value whose meaning no reader knows.</remarks>
/// <param name="Kind">What the line states.</param>
/// <param name="Phrases">The runs of the line in order; at least one.</param>
public sealed record ConversationCondition(ConversationConditionKind Kind, IReadOnlyList<ConversationPhrase> Phrases)
{
    /// <summary>Gets what the line states.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined kind.</exception>
    public ConversationConditionKind Kind
    {
        get;
        init => field = Defined(value, nameof(Kind));
    } = Defined(Kind, nameof(Kind));

    /// <summary>Gets the runs of the line in order.</summary>
    /// <exception cref="ArgumentNullException">The value or one of its runs is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public IReadOnlyList<ConversationPhrase> Phrases
    {
        get;
        init => field = Checked(value, nameof(Phrases));
    } = Checked(Phrases, nameof(Phrases));

    /// <summary>Gets how many stored members the OR group joins; one for a single test.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int Alternatives
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(Alternatives));
            field = value;
        }
    } = 1;

    /// <summary>Gets the stored column or field name of an unread value, or null.</summary>
    public string? Label { get; init; }

    /// <summary>Gets the tooltip of the line, or null.</summary>
    public string? ToolTip { get; init; }

    /// <summary>Gets the line's text: the runs' text joined with nothing between them.</summary>
    public string Text => string.Concat(Phrases.Select(phrase => phrase.Text));

    private static ConversationConditionKind Defined(ConversationConditionKind value, string name) =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(name, value, null);

    private static IReadOnlyList<ConversationPhrase> Checked(IReadOnlyList<ConversationPhrase> value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        if (value.Count == 0)
        {
            throw new ArgumentException("A condition line has at least one phrase.", name);
        }

        foreach (var phrase in value)
        {
            if (phrase is null)
            {
                throw new ArgumentNullException(name, "A condition line cannot hold a null phrase.");
            }
        }

        return value;
    }
}

/// <summary>One stored result of a line, such as a script run after it is said.</summary>
/// <param name="Text">The result as shown.</param>
/// <param name="Target">The record the result links to, or null.</param>
/// <param name="IsCode">Whether the result is code, drawn monospace.</param>
public sealed record ConversationEffect(string Text, ConversationTarget? Target = null, bool IsCode = false)
{
    /// <summary>Gets the result as shown.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or white space.</exception>
    public string Text
    {
        get;
        init => field = NotBlank(value, nameof(Text));
    } = NotBlank(Text, nameof(Text));

    private static string NotBlank(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        return value;
    }
}
