// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     How one table's rows behave: checks, expansion and the order of tied rows. Every table variant in use is this one
///     table with different options.
/// </summary>
public sealed class TableOptions
{
    private readonly TableCheckMode _checks;
    private readonly TableExpansion _expansion;
    private readonly string? _tieBreakColumnId;

    /// <summary>Whether rows carry check boxes, and whether a parent's check covers its children. Default: none.</summary>
    public TableCheckMode Checks
    {
        get => _checks;
        init => _checks = Defined(value);
    }

    /// <summary>Whether rows below the roots are shown. Default: a flat list.</summary>
    public TableExpansion Expansion
    {
        get => _expansion;
        init => _expansion = Defined(value);
    }

    /// <summary>
    ///     The column, compared ascending, that orders rows the sorted column leaves tied, such as the name, or null to
    ///     keep tied rows in source order. A column the table does not have is ignored.
    /// </summary>
    /// <exception cref="ArgumentException">The identity is empty or white space.</exception>
    public string? TieBreakColumnId
    {
        get => _tieBreakColumnId;
        init => _tieBreakColumnId = value is null || !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("A tie-break column is null or has an identity.", nameof(value));
    }

    /// <summary>Rejects a value outside an option's enumeration.</summary>
    /// <typeparam name="TEnum">The option's enumeration.</typeparam>
    /// <param name="value">The value being set.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    private static TEnum Defined<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a defined table option.");
    }
}
