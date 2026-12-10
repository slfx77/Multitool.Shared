// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>What a media item is.</summary>
public enum ConversationMediaKind
{
    /// <summary>Spoken audio of a line.</summary>
    Voice,

    /// <summary>Mouth movement timed to a voice.</summary>
    LipSync,

    /// <summary>Facial movement or a face model.</summary>
    Face,

    /// <summary>A still picture of the speaker.</summary>
    Portrait,

    /// <summary>A video or audio clip.</summary>
    Clip,

    /// <summary>A still picture shown with the line.</summary>
    Picture,

    /// <summary>Music played with the line.</summary>
    Music,

    /// <summary>A body animation played with the line.</summary>
    Animation
}

/// <summary>How the reader's search for a media item's file ended.</summary>
public enum ConversationMediaStatus
{
    /// <summary>One file was found.</summary>
    Resolved,

    /// <summary>No file was found.</summary>
    Missing,

    /// <summary>More than one file matches and none is preferred.</summary>
    Ambiguous,

    /// <summary>A file was found in a form no reader decodes.</summary>
    Unsupported,

    /// <summary>Files match only under a source other than the line's own.</summary>
    OtherSourceOnly,

    /// <summary>Files match the line, none for the wanted variant.</summary>
    VariantNotFound
}

/// <summary>A media item of a line, part, speaker or anchor, with where its file is or was looked for.</summary>
public sealed record ConversationMedia
{
    /// <summary>Creates a media item. A resolved item requires its chosen location.</summary>
    /// <param name="kind">What the item is.</param>
    /// <param name="status">How the search for its file ended.</param>
    /// <param name="location">The chosen file or piece of one, when known.</param>
    /// <exception cref="ArgumentOutOfRangeException">The kind or status is undefined.</exception>
    /// <exception cref="ArgumentNullException">The item is resolved and its location is null.</exception>
    public ConversationMedia(ConversationMediaKind kind, ConversationMediaStatus status,
        ConversationMediaLocation? location = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        if (status == ConversationMediaStatus.Resolved)
        {
            ArgumentNullException.ThrowIfNull(location);
        }

        Kind = kind;
        Status = status;
        Location = location;
    }

    /// <summary>Gets what the item is.</summary>
    public ConversationMediaKind Kind { get; }

    /// <summary>Gets how the search for the item's file ended.</summary>
    public ConversationMediaStatus Status { get; }

    /// <summary>Gets the chosen file or piece of one; required when the status is Resolved.</summary>
    public ConversationMediaLocation? Location { get; }

    /// <summary>Gets the path the reader looked for, or null.</summary>
    public string? ExpectedPath { get; init; }

    /// <summary>Gets the files that may hold the item, including those in other sources or builds.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<ConversationMediaCandidate> Candidates
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Candidates));
    } = [];

    /// <summary>Gets the variant the item is for, such as a voice, a take or a platform, or null.</summary>
    public string? Variant { get; init; }

    /// <summary>Gets the item's shown key, or null.</summary>
    public string? Identity { get; init; }

    /// <summary>Gets the reader's stored evidence for the status, or null; the app decides how to show it.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets the conditions under which the item is available, joined by AND.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<ConversationCondition> Availability
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Availability));
    } = [];

    /// <summary>Gets the items that go with this one, such as lip sync beside a voice.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<ConversationMedia> Companions
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Companions));
    } = [];
}
