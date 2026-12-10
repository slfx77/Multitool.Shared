// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>An opaque, app-made identity: a record id as text, a composite table key, a string id.</summary>
/// <remarks>Compared ordinally. A sealed record, so no default instance bypasses the check.</remarks>
public sealed record ConversationKey
{
    /// <summary>Creates a key from its text.</summary>
    /// <param name="value">The key's text, compared ordinally.</param>
    /// <exception cref="ArgumentException">The value is null, empty or white space.</exception>
    public ConversationKey(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Gets the key's text.</summary>
    public string Value { get; }

    /// <summary>Returns the key's text.</summary>
    /// <returns>The key's text.</returns>
    public override string ToString() => Value;
}

/// <summary>What a <see cref="ConversationTarget" /> points at.</summary>
public enum ConversationTargetKind
{
    /// <summary>A stored record that is not one of the other kinds.</summary>
    Record,

    /// <summary>A <see cref="ConversationAnchor" />.</summary>
    Anchor,

    /// <summary>A <see cref="ConversationTopic" />.</summary>
    Topic,

    /// <summary>A <see cref="ConversationLine" />.</summary>
    Line,

    /// <summary>A <see cref="ConversationSpeaker" />.</summary>
    Speaker,

    /// <summary>A media file or a piece of one.</summary>
    Media,

    /// <summary>A source resource opened through the application's existing navigation.</summary>
    Resource
}

/// <summary>Something a view can navigate to; Text is the link's shown words (an id or name), or null.</summary>
/// <param name="Kind">What the target points at.</param>
/// <param name="Key">The target's key.</param>
/// <param name="Text">The link's shown words, or null.</param>
/// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
/// <exception cref="ArgumentNullException">The key is null.</exception>
public sealed record ConversationTarget(ConversationTargetKind Kind, ConversationKey Key, string? Text = null)
{
    /// <summary>Gets what the target points at.</summary>
    public ConversationTargetKind Kind { get; } =
        Enum.IsDefined(Kind) ? Kind : throw new ArgumentOutOfRangeException(nameof(Kind));

    /// <summary>Gets the target's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));
}
