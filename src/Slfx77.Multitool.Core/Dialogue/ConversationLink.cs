// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>What a stored link from a line leads to.</summary>
public enum ConversationLinkKind
{
    /// <summary>A topic offered as a choice after the line.</summary>
    Choice,

    /// <summary>A topic the line makes available.</summary>
    Unlocks,

    /// <summary>A line said straight after this one.</summary>
    FollowUp,

    /// <summary>A topic named by a word inside the line's text.</summary>
    Word,

    /// <summary>A line whose stored text this line uses.</summary>
    SharesText,

    /// <summary>The next step in a stored sequence.</summary>
    Next,

    /// <summary>A topic that leads to this line.</summary>
    From,

    /// <summary>The line stored before this one.</summary>
    Previous
}

/// <summary>Where a linked word sits in a part's text.</summary>
/// <param name="Part">The index of the part in the line's part list; zero or more.</param>
/// <param name="Start">The first character of the word in the part's text; zero or more.</param>
/// <param name="Length">The number of characters; one or more.</param>
public readonly record struct ConversationTextSpan(int Part, int Start, int Length)
{
    /// <summary>Gets the index of the part in the line's part list.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Part
    {
        get;
        init => field = NotNegative(value, nameof(Part));
    } = NotNegative(Part, nameof(Part));

    /// <summary>Gets the first character of the word in the part's text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Start
    {
        get;
        init => field = NotNegative(value, nameof(Start));
    } = NotNegative(Start, nameof(Start));

    /// <summary>Gets the number of characters.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
    public int Length
    {
        get;
        init => field = Positive(value, nameof(Length));
    } = Positive(Length, nameof(Length));

    private static int NotNegative(int value, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, name);
        return value;
    }

    private static int Positive(int value, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, name);
        return value;
    }
}

/// <summary>A stored link from a line, in stored order. Adapters emit only the links their readers keep.</summary>
/// <param name="Kind">What the link leads to.</param>
/// <param name="Target">The linked topic, line or record.</param>
public sealed record ConversationLink(ConversationLinkKind Kind, ConversationTarget Target)
{
    /// <summary>Gets what the link leads to.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined kind.</exception>
    /// <exception cref="ArgumentException">
    ///     A span is set and the value is not <see cref="ConversationLinkKind.Word" />.
    /// </exception>
    public ConversationLinkKind Kind
    {
        get;
        init
        {
            var kind = Defined(value, nameof(Kind));
            if (Span is not null && kind != ConversationLinkKind.Word)
            {
                throw new ArgumentException("Only a word link has a span.", nameof(Kind));
            }

            field = kind;
        }
    } = Defined(Kind, nameof(Kind));

    /// <summary>Gets the linked topic, line or record.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ConversationTarget Target
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Target));
    } = Target ?? throw new ArgumentNullException(nameof(Target));

    /// <summary>Gets the shown label, such as a prompt or a target name, or null.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the trailing words of a choice, or null.</summary>
    public string? Words { get; init; }

    /// <summary>Gets the check attached to the link, or null.</summary>
    public ConversationCheck? Check { get; init; }

    /// <summary>Gets where the linked word sits in the line's text; set on word links only.</summary>
    /// <exception cref="ArgumentException">A non-null value is set on a link that is not a word link.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A span has no characters.</exception>
    public ConversationTextSpan? Span
    {
        get;
        init
        {
            if (value is not null && Kind != ConversationLinkKind.Word)
            {
                throw new ArgumentException("Only a word link has a span.", nameof(Span));
            }

            if (value is { Length: 0 })
            {
                throw new ArgumentOutOfRangeException(nameof(Span), "A word link span needs at least one character.");
            }

            field = value;
        }
    }

    private static ConversationLinkKind Defined(ConversationLinkKind value, string name) =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(name, value, null);
}
