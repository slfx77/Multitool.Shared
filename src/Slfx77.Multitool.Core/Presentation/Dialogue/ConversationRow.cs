// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.Core.Presentation.Dialogue;

/// <summary>The neutral shape of one conversation row; the app's planner fills every field.</summary>
/// <remarks>Shared sets no rule for any field.</remarks>
/// <param name="Line">The line the row shows.</param>
public sealed record ConversationRow(ConversationLine Line)
{
    /// <summary>Gets the line the row shows.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ConversationLine Line
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Line));
    } = Line ?? throw new ArgumentNullException(nameof(Line));

    /// <summary>Gets the row's key, which is the line's key.</summary>
    public ConversationKey Key => Line.Key;

    /// <summary>Gets the row's number as shown; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Number
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Number));
    } = "";

    /// <summary>Gets the speaker as shown; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Speaker
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Speaker));
    } = "";

    /// <summary>Gets the shown text lines, in order.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<string> Lines
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Lines));
    } = [];

    /// <summary>Gets the short form of the row's conditions, or null.</summary>
    public string? ConditionShort { get; init; }

    /// <summary>Gets the row's sections in the app's order.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<RecordSection> Sections
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Sections));
    } = [];

    /// <summary>Gets the row's band as an ordinal; zero by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Band
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(Band));
            field = value;
        }
    }

    /// <summary>Gets whether the row has media the app can play.</summary>
    public bool CanPlay { get; init; }

    /// <summary>Gets the row's accessible name as the planner words it; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string AccessibleName
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(AccessibleName));
    } = "";

    /// <summary>Returns <see cref="AccessibleName" />.</summary>
    /// <returns>The row's accessible name.</returns>
    public override string ToString() => AccessibleName;
}
