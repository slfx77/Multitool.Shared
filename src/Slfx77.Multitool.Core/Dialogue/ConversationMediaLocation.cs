// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>The unit of a media location's range.</summary>
public enum ConversationMediaUnit
{
    /// <summary>The whole file or member; no range.</summary>
    Whole,

    /// <summary>A range counted in bytes.</summary>
    Byte,

    /// <summary>A range counted in sectors.</summary>
    Sector
}

/// <summary>A file or a piece of one: an archive member, a channel and range, a bank entry.</summary>
/// <remarks>
///     <see cref="ConversationMediaUnit.Whole" /> has no range, so <see cref="Start" /> and <see cref="Length" /> are
///     null; any other unit has both set. The constructor checks the three together.
/// </remarks>
/// <param name="Path">The file's path in its source.</param>
/// <param name="Unit">The unit of the range; <see cref="ConversationMediaUnit.Whole" /> for no range.</param>
/// <param name="Start">The range's first unit; null for the whole file, else zero or more.</param>
/// <param name="Length">The range's length in units; null for the whole file, else zero or more.</param>
public sealed record ConversationMediaLocation(
    string Path,
    ConversationMediaUnit Unit = ConversationMediaUnit.Whole,
    long? Start = null,
    long? Length = null)
{
    /// <summary>Gets the file's path in its source.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or white space.</exception>
    public string Path
    {
        get;
        init => field = NotBlank(value, nameof(Path));
    } = NotBlank(Path, nameof(Path));

    /// <summary>Gets the member inside an archive or bank, or null.</summary>
    public string? Member { get; init; }

    /// <summary>Gets the interleaved channel, or null.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int? Channel
    {
        get;
        init
        {
            if (value is { } channel)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(channel, nameof(Channel));
            }

            field = value;
        }
    }

    /// <summary>Gets the unit of the range; <see cref="ConversationMediaUnit.Whole" /> for no range.</summary>
    public ConversationMediaUnit Unit { get; } = CheckedUnit(Unit, Start, Length, nameof(Unit));

    /// <summary>Gets the range's first unit, or null for the whole file.</summary>
    public long? Start { get; } = NotNegative(Start, nameof(Start));

    /// <summary>Gets the range's length in units, or null for the whole file.</summary>
    public long? Length { get; } = NotNegative(Length, nameof(Length));

    private static string NotBlank(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        return value;
    }

    private static ConversationMediaUnit Defined(ConversationMediaUnit value, string name) =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(name, value, null);

    private static ConversationMediaUnit CheckedUnit(ConversationMediaUnit unit, long? start, long? length, string name)
    {
        var hasRange = Defined(unit, name) != ConversationMediaUnit.Whole;
        if (hasRange != start.HasValue || hasRange != length.HasValue)
        {
            throw new ArgumentException(
                hasRange ? "A range needs a start and a length." : "A whole file has no range.", name);
        }

        return unit;
    }

    private static long? NotNegative(long? value, string name)
    {
        if (value is { } number)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(number, name);
        }

        return value;
    }
}

/// <summary>A file that may hold a media item, with the source or build it is in.</summary>
/// <param name="Location">The file or piece of one.</param>
public sealed record ConversationMediaCandidate(ConversationMediaLocation Location)
{
    /// <summary>Gets the file or piece of one.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ConversationMediaLocation Location
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Location));
    } = Location ?? throw new ArgumentNullException(nameof(Location));

    /// <summary>Gets the source or build the file is in, or null.</summary>
    public string? Label { get; init; }

    /// <summary>Gets the file's content hash as text, or null.</summary>
    public string? Hash { get; init; }
}
