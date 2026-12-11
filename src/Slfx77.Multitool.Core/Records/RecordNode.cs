// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Records;

/// <summary>A record or group in an application's browse tree. The same instance identifies a row for one source.</summary>
/// <param name="Key">The host's stable navigation key.</param>
/// <param name="DisplayName">The display name of the record or group.</param>
public sealed record RecordNode(string Key, string DisplayName)
{
    /// <summary>The source identifier shown as part of a search, such as a form ID or a script row ID.</summary>
    public string? Id { get; init; }

    /// <summary>The authored or decoded record kind.</summary>
    public string? Kind { get; init; }

    /// <summary>Additional detail shown in the table.</summary>
    public string? Detail { get; init; }

    /// <summary>The number of children, if the application's source supplied it without loading them.</summary>
    public int? Count { get; init; }

    /// <summary>An optional symbol-font glyph.</summary>
    public string? Glyph { get; init; }

    /// <summary>The host's own record data, kept opaque to the view.</summary>
    public object? Data { get; init; }

    /// <summary>The complete children when their records are already available for browse and search.</summary>
    public IReadOnlyList<RecordNode>? KnownChildren { get; init; }

    /// <summary>Loads children on expansion when <see cref="KnownChildren" /> has not been supplied.</summary>
    public Func<CancellationToken, ValueTask<IReadOnlyList<RecordNode>>>? LoadChildrenAsync { get; init; }
}
