// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>A stored filter that lets a line be said by speakers it does not name.</summary>
/// <param name="Reason">The adapter's word for the filter (shown as the bucket name).</param>
/// <param name="Text">The filter's value as shown (a group's name, a sample).</param>
/// <exception cref="ArgumentException">The reason or the text is null, empty or white space.</exception>
public sealed record ConversationSpeakerMatch(string Reason, string Text)
{
    /// <summary>Gets the adapter's word for the filter.</summary>
    public string Reason { get; } = string.IsNullOrWhiteSpace(Reason)
        ? throw new ArgumentException("The reason is required.", nameof(Reason))
        : Reason;

    /// <summary>Gets the filter's value as shown.</summary>
    public string Text { get; } = string.IsNullOrWhiteSpace(Text)
        ? throw new ArgumentException("The text is required.", nameof(Text))
        : Text;

    /// <summary>Gets the filter's record, or null.</summary>
    public ConversationTarget? Target { get; init; }

    /// <summary>Gets the keys of the speakers the app's reader finds the filter names.</summary>
    public IReadOnlyList<ConversationKey> Speakers { get; init; } = [];
}

/// <summary>A speaker as a line names it. At least one of Text, Raw and Key is set.</summary>
/// <param name="Text">The speaker's shown words, or null.</param>
/// <param name="Raw">The stored speaker value as read, or null.</param>
/// <param name="Key">The key of a document speaker, or null.</param>
/// <exception cref="ArgumentException">Text and Raw are null, empty or white space, and Key is null.</exception>
public sealed record ConversationSpeakerRef(string? Text, string? Raw = null, ConversationKey? Key = null)
{
    /// <summary>Gets the speaker's shown words, or null.</summary>
    public string? Text { get; } = Validate(Text, Raw, Key);

    /// <summary>Gets the stored speaker value as read, or null.</summary>
    public string? Raw { get; } = Raw;

    /// <summary>Gets the key of a document speaker, or null.</summary>
    public ConversationKey? Key { get; } = Key;

    /// <summary>Gets the stored filters that let other speakers say the line.</summary>
    public IReadOnlyList<ConversationSpeakerMatch> Matches { get; init; } = [];

    private static string? Validate(string? text, string? raw, ConversationKey? key)
    {
        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(raw) && key is null)
        {
            throw new ArgumentException("A speaker needs a text, a raw value or a key.", nameof(text));
        }

        return text;
    }
}
