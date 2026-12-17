// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns one source-declared group of model nodes and its initial visibility choice.</summary>
/// <remarks>
///     Identity is ordinal and independent of the display label. Members retain source order and
///     repetitions; neither overlap nor a source-kind string implies hierarchy, rendering behavior or a
///     live selection. An explicit exclusive group permits at most one default-on set in that group.
/// </remarks>
public sealed class SceneLayerSet
{
    /// <summary>The default maximum number of node references retained by one layer set.</summary>
    public const int DefaultMaximumMembers = 1024 * 1024;

    /// <summary>Copies a bounded source membership sequence without retaining mutable caller storage.</summary>
    /// <param name="id">A nonblank, case-sensitive identity unique within the document.</param>
    /// <param name="label">The source display label, possibly empty, independent of identity.</param>
    /// <param name="members">Ordered nonnegative node indices; empty sets and repetitions are retained.</param>
    /// <param name="defaultOn">The source-declared initial choice, independent of current UI selection.</param>
    /// <param name="sourceKind">A nonblank adapter-defined source classification, retained without interpretation.</param>
    /// <param name="exclusiveGroup">An optional nonblank ordinal group identity; null declares no exclusivity.</param>
    /// <param name="maximumMembers">A positive bound on the number of copied node references.</param>
    /// <param name="cancellationToken">Cancellation observed before and during member enumeration.</param>
    /// <exception cref="ArgumentNullException">A required string or member sequence is null.</exception>
    /// <exception cref="ArgumentException">An identity or source kind is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A limit is not positive, an index is negative, or the member budget is
    ///     exceeded.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>
    ///     Values are not trimmed or normalized. Cross-document node bounds and exclusive defaults
    ///     are checked by scene validation. Source enumeration failures propagate; the enumerator is disposed.
    /// </remarks>
    public SceneLayerSet(string id, string label, IEnumerable<int> members, bool defaultOn,
        string sourceKind, string? exclusiveGroup = null, int maximumMembers = DefaultMaximumMembers,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(members);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceKind);
        if (exclusiveGroup is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(exclusiveGroup);
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumMembers);
        cancellationToken.ThrowIfCancellationRequested();

        Id = id;
        Label = label;
        Members = CopyMembers(members, maximumMembers, cancellationToken);
        DefaultOn = defaultOn;
        SourceKind = sourceKind;
        ExclusiveGroup = exclusiveGroup;
    }

    /// <summary>The exact ordinal identity, independent of the display label and node names.</summary>
    public string Id { get; }

    /// <summary>The unchanged source display label.</summary>
    public string Label { get; }

    /// <summary>Owned node references preserving the source's ordering and repeated occurrences.</summary>
    public IReadOnlyList<int> Members { get; }

    /// <summary>The source-declared initial visibility choice, not mutable presentation state.</summary>
    public bool DefaultOn { get; }

    /// <summary>The opaque source classification; common renderers do not interpret this string.</summary>
    public string SourceKind { get; }

    /// <summary>An optional ordinal identity shared by mutually exclusive alternatives.</summary>
    public string? ExclusiveGroup { get; }

    /// <summary>Copies nonnegative member indices up to the declared bound, preserving source order.</summary>
    /// <param name="members">The borrowed node-index producer.</param>
    /// <param name="maximumMembers">The maximum retained number of references.</param>
    /// <param name="cancellationToken">Cancellation checked for each yielded member and after enumeration.</param>
    /// <returns>An immutable owned membership snapshot.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An index is negative or the producer exceeds the bound.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static ReadOnlyCollection<int> CopyMembers(IEnumerable<int> members, int maximumMembers,
        CancellationToken cancellationToken)
    {
        var copy = new List<int>(Math.Min(4, maximumMembers));
        foreach (var member in members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (copy.Count == maximumMembers)
            {
                throw new ArgumentOutOfRangeException(nameof(members), "The layer-set member budget was exceeded.");
            }

            ArgumentOutOfRangeException.ThrowIfNegative(member, nameof(members));
            if (copy.Count == copy.Capacity)
            {
                copy.Capacity = (int)Math.Min(maximumMembers, (long)copy.Capacity * 2);
            }

            copy.Add(member);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return copy.AsReadOnly();
    }
}
