// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>A stored emotion on a part: the app's word and an optional strength.</summary>
/// <param name="Name">The app's word for the emotion.</param>
/// <param name="Value">The stored strength, or null.</param>
/// <exception cref="ArgumentException">The name is null, empty or white space.</exception>
public sealed record ConversationEmotion(string Name, int? Value = null)
{
    /// <summary>Gets the app's word for the emotion.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("The name is required.", nameof(Name))
        : Name;
}

/// <summary>One response step: what is said, optionally timed, with its media.</summary>
/// <param name="Number">The step's stored number.</param>
/// <param name="Text">The words as shown, or null when the step has media only or its text was not read.</param>
/// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
public sealed record ConversationPart(int Number, string? Text)
{
    private readonly TimeSpan? _start;
    private readonly TimeSpan? _end;

    /// <summary>Gets the step's stored number.</summary>
    public int Number { get; } = Number >= 0 ? Number : throw new ArgumentOutOfRangeException(nameof(Number));

    /// <summary>Gets the stored text with its markup, when it differs from <see cref="Text" />.</summary>
    public string? RawText { get; init; }

    /// <summary>Gets the stored emotion, or null.</summary>
    public ConversationEmotion? Emotion { get; init; }

    /// <summary>Gets the stored note for the performer, or null.</summary>
    public string? ActorNote { get; init; }

    /// <summary>Gets the cue time, or null when the step is untimed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is after <see cref="End" />.</exception>
    public TimeSpan? Start
    {
        get => _start;
        init => _start = value is { } start && _end is { } end && end < start
            ? throw new ArgumentOutOfRangeException(nameof(Start))
            : value;
    }

    /// <summary>Gets the end time, or null when the step has none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is before <see cref="Start" />.</exception>
    public TimeSpan? End
    {
        get => _end;
        init => _end = value is { } end && _start is { } start && end < start
            ? throw new ArgumentOutOfRangeException(nameof(End))
            : value;
    }

    /// <summary>Gets the step's media: voice, lip sync, clip or portrait.</summary>
    public IReadOnlyList<ConversationMedia> Media { get; init; } = [];
}
