// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using GroupKey =
    (int Mesh, int Primitive, string Feature, Slfx77.Multitool.Core.Models.Export.ModelFidelityOutcome? Outcome,
    string Reason, string Description, string? Domain, string? Unit, double? Maximum, bool Observed);

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compacts repeated embedded morph-feature declarations while leaving the operation's complete report untouched.</summary>
internal sealed class ModelGltfFidelitySummary
{
    /// <summary>Retains a bounded projection of an already validated and sorted complete report.</summary>
    /// <param name="rows">Uncombined rows in their original stable order.</param>
    /// <param name="groups">Repeated declarations with exact nested target sets.</param>
    /// <param name="sourceRowCount">The complete report's row count before summarization.</param>
    private ModelGltfFidelitySummary(IReadOnlyList<ModelFidelityRow> rows,
        IReadOnlyList<ModelGltfFidelityGroup> groups, int sourceRowCount)
    {
        Rows = rows;
        Groups = groups;
        SourceRowCount = sourceRowCount;
    }

    /// <summary>Original rows whose declarations could not be combined without losing distinctions.</summary>
    internal IReadOnlyList<ModelFidelityRow> Rows { get; }

    /// <summary>Groups in the order of their first source target, independently of hash-table enumeration.</summary>
    internal IReadOnlyList<ModelGltfFidelityGroup> Groups { get; }

    /// <summary>The number of rows retained in the unchanged external operation report.</summary>
    internal int SourceRowCount { get; }

    /// <summary>Groups only declarations differing in morph-target ordinal and known observed error.</summary>
    /// <param name="rows">Unique, domain-validated rows sorted by exact target and feature, bounded by ModelFidelityReport.</param>
    /// <param name="token">Cancels grouping, range construction and error aggregation.</param>
    /// <returns>A projection sharing source strings and singleton rows, with independently owned group/range collections.</returns>
    /// <remarks>
    ///     Outcome, description, accepted bound, bound presence and measurement presence all participate in the
    ///     key. Unknown observations never become known through another target's measurement. Only targets within the
    ///     same exact mesh and primitive can combine. This is O(n) expected time and O(n) auxiliary row references.
    /// </remarks>
    internal static ModelGltfFidelitySummary Create(IReadOnlyList<ModelFidelityRow> rows, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (rows.Count > ModelFidelityReport.MaximumRows)
            throw new ArgumentException("The fidelity summary requires a bounded complete report.", nameof(rows));
        var buckets = new Dictionary<GroupKey, List<ModelFidelityRow>>();
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind != SceneElementKind.MorphTarget) continue;
            var key = Key(row);
            if (!buckets.TryGetValue(key, out var bucket)) buckets.Add(key, bucket = []);
            bucket.Add(row);
        }

        var singles = new List<ModelFidelityRow>();
        var groups = new List<ModelGltfFidelityGroup>();
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind != SceneElementKind.MorphTarget || buckets[Key(row)].Count < 2)
            {
                singles.Add(row);
                continue;
            }

            var bucket = buckets[Key(row)];
            if (ReferenceEquals(bucket[0], row)) groups.Add(Group(bucket, token));
        }

        return new ModelGltfFidelitySummary(singles.AsReadOnly(), groups.AsReadOnly(), rows.Count);
    }

    /// <summary>Forms an ordinal declaration key without replacing exact source text or accepted error budgets.</summary>
    /// <param name="row">A morph-target row with a structurally valid nested identity.</param>
    /// <returns>Every declaration dimension other than target ordinal and the magnitude of a known observation.</returns>
    private static GroupKey Key(ModelFidelityRow row)
    {
        return (row.Target.Index!.Value, row.Target.PrimitiveIndex!.Value, row.FeatureId, row.Outcome,
            row.ReasonCode, row.Description, row.Bounds?.Domain, row.Bounds?.Unit,
            row.Bounds?.MaximumError, row.Bounds?.ObservedError is not null);
    }

    /// <summary>Builds exact contiguous ranges and the maximum of already established observations.</summary>
    /// <param name="rows">At least two same-key rows in increasing original morph-target order.</param>
    /// <param name="token">Cancels target and bound traversal.</param>
    /// <returns>A summary with no invented targets, changed classifications or weakened accepted bounds.</returns>
    private static ModelGltfFidelityGroup Group(List<ModelFidelityRow> rows, CancellationToken token)
    {
        var first = rows[0];
        var ranges = new List<(int First, int Last)>();
        var start = first.Target.MorphTargetIndex!.Value;
        var last = start;
        var observed = first.Bounds?.ObservedError;
        for (var index = 1; index < rows.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = rows[index];
            var target = row.Target.MorphTargetIndex!.Value;
            if (target <= last)
                throw new ArgumentException("Summary targets must be unique and ordered.", nameof(rows));
            if (target != (long)last + 1)
            {
                ranges.Add((start, last));
                start = target;
            }

            last = target;
            if (observed is { } known) observed = Math.Max(known, row.Bounds!.ObservedError!.Value);
        }

        ranges.Add((start, last));
        var bounds = first.Bounds is { } original
            ? new ModelFidelityBounds(original.Domain, original.Unit, original.MaximumError, observed)
            : null;
        var representative = new ModelFidelityRow(first.Target, first.FeatureId, first.Outcome,
            first.ReasonCode, first.Description, bounds);
        return new ModelGltfFidelityGroup(representative, rows.Count, ranges.AsReadOnly());
    }
}
