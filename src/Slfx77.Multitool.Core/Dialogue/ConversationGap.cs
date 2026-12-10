// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>Why something is absent from a conversation document.</summary>
public enum ConversationGapKind
{
    /// <summary>The source holds it, and no reader reads it yet.</summary>
    NotRead,

    /// <summary>The reader looked for it and the source does not hold it.</summary>
    NotFound,

    /// <summary>The source holds it in a form no reader decodes.</summary>
    Unsupported
}

/// <summary>What was not read. Views show it; nothing is put in its place.</summary>
/// <param name="Kind">Why it is absent.</param>
/// <param name="Subject">The adapter's words for what is absent.</param>
public sealed record ConversationGap(ConversationGapKind Kind, string Subject)
{
    /// <summary>Gets why it is absent.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined kind.</exception>
    public ConversationGapKind Kind
    {
        get;
        init => field = Defined(value);
    } = Defined(Kind);

    /// <summary>Gets the adapter's words for what is absent.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or white space.</exception>
    public string Subject
    {
        get;
        init => field = NotBlank(value);
    } = NotBlank(Subject);

    /// <summary>Gets what the absent item belongs to or would lead to, or null.</summary>
    public ConversationTarget? Target { get; init; }

    /// <summary>Gets where in the source the absent item sits, or null.</summary>
    public ConversationOrigin? Origin { get; init; }

    private static ConversationGapKind Defined(ConversationGapKind value) =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Kind), value, null);

    private static string NotBlank(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(Subject));
        return value;
    }
}

/// <summary>Where something came from in the source. At least one of Path, StringId and Record is set.</summary>
public sealed record ConversationOrigin
{
    /// <summary>Creates an origin from a path, a string id, a record, or any of them together.</summary>
    /// <param name="path">The file's path in its source, or null.</param>
    /// <param name="stringId">The id of a stored string, or null.</param>
    /// <param name="record">The record that holds it, or null.</param>
    /// <exception cref="ArgumentException">All three are null, or a given path or string id is empty or white
    /// space.</exception>
    public ConversationOrigin(string? path, string? stringId = null, ConversationTarget? record = null)
    {
        if (path is null && stringId is null && record is null)
        {
            throw new ArgumentException("An origin needs a path, a string id or a record.", nameof(path));
        }

        if (path is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
        }

        if (stringId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(stringId);
        }

        Path = path;
        StringId = stringId;
        Record = record;
    }

    /// <summary>Gets the file's path in its source, or null.</summary>
    public string? Path { get; }

    /// <summary>Gets the id of a stored string, or null.</summary>
    public string? StringId { get; }

    /// <summary>Gets the record that holds it, or null.</summary>
    public ConversationTarget? Record { get; }

    /// <summary>Gets the file, build or module that holds it, or null.</summary>
    public string? Module { get; init; }

    /// <summary>Gets the zero-based row in a stored table, or null.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int? Row
    {
        get;
        init
        {
            if (value is { } row)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(row, nameof(Row));
            }

            field = value;
        }
    }

    /// <summary>Gets the byte offset in the file, or null.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long? Offset
    {
        get;
        init
        {
            if (value is { } offset)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(offset, nameof(Offset));
            }

            field = value;
        }
    }

    /// <summary>Gets the files that override it, in load order.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<string> OverriddenBy
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(OverriddenBy));
    } = [];
}
