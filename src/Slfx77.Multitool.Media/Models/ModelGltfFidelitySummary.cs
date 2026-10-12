// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using GroupKey =
    (int Mesh, int Primitive, string Feature, Slfx77.Multitool.Core.Models.Export.ModelFidelityOutcome? Outcome,
    string Reason, string Description, string? Domain, string? Unit, double? Maximum, bool Observed);
using ElementKey =
    (Slfx77.Multitool.Core.Models.SceneElementKind Kind, int Primitive, string Feature,
    Slfx77.Multitool.Core.Models.Export.ModelFidelityOutcome? Outcome, string Reason, string Description, string? Domain,
    string? Unit, double? Maximum, bool Observed, Slfx77.Multitool.Core.Models.SceneNormalProvenanceKind? NormalKind,
    string? NormalRule);

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Compacts repeated embedded feature declarations while leaving the operation's complete report untouched: morph
///     declarations within one primitive and, only when that is not enough, repeated declarations over the other
///     target kinds (<see cref="CreateWithElements" />).
/// </summary>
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

    /// <summary>
    ///     Groups morph declarations as <see cref="Create" /> does and, in addition, identical declarations over the other
    ///     indexed target kinds: one group per feature, outcome, reason, description, bounds and normal provenance, its
    ///     targets as ranges of target indices (a primitive group keeps one primitive index and ranges over mesh indices).
    ///     The carrier uses it only when the morph-only summary still exceeds the reservation.
    /// </summary>
    /// <param name="rows">Unique, domain-validated rows sorted by exact target and feature, bounded by ModelFidelityReport.</param>
    /// <param name="normalProvenance">The source-normal provenance a row carries into the carrier, or null.</param>
    /// <param name="keepSingle">Rows that must stay singletons because other carrier state is reserved per row.</param>
    /// <param name="token">Cancels grouping and range construction.</param>
    /// <returns>A projection sharing source strings and singleton rows, with independently owned group/range collections.</returns>
    /// <remarks>
    ///     A row whose target has no index (the document) never groups. Unknown observations never become known through
    ///     another target's measurement, and a group's observed bound is the maximum known one, as for morph groups.
    /// </remarks>
    internal static ModelGltfFidelitySummary CreateWithElements(IReadOnlyList<ModelFidelityRow> rows,
        Func<ModelFidelityRow, SceneNormalProvenance?> normalProvenance, Func<ModelFidelityRow, bool> keepSingle,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(normalProvenance);
        ArgumentNullException.ThrowIfNull(keepSingle);
        token.ThrowIfCancellationRequested();
        if (rows.Count > ModelFidelityReport.MaximumRows)
            throw new ArgumentException("The fidelity summary requires a bounded complete report.", nameof(rows));
        var morphBuckets = new Dictionary<GroupKey, List<ModelFidelityRow>>();
        var elementBuckets = new Dictionary<ElementKey, List<ModelFidelityRow>>();
        var elementKeys = new Dictionary<ModelFidelityRow, ElementKey>(ReferenceEqualityComparer.Instance);
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind == SceneElementKind.MorphTarget)
            {
                var key = Key(row);
                if (!morphBuckets.TryGetValue(key, out var bucket))
                {
                    bucket = [];
                    morphBuckets.Add(key, bucket);
                }

                bucket.Add(row);
            }
            else if (row.Target.Index is not null && !keepSingle(row))
            {
                var key = ElementKeyOf(row, normalProvenance(row));
                elementKeys.Add(row, key);
                if (!elementBuckets.TryGetValue(key, out var bucket))
                {
                    bucket = [];
                    elementBuckets.Add(key, bucket);
                }

                bucket.Add(row);
            }
        }

        var singles = new List<ModelFidelityRow>();
        var groups = new List<ModelGltfFidelityGroup>();
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind == SceneElementKind.MorphTarget)
            {
                var bucket = morphBuckets[Key(row)];
                if (bucket.Count < 2) singles.Add(row);
                else if (ReferenceEquals(bucket[0], row)) groups.Add(Group(bucket, token));
            }
            else if (elementKeys.TryGetValue(row, out var key) && elementBuckets[key] is { Count: > 1 } bucket)
            {
                if (ReferenceEquals(bucket[0], row)) groups.Add(ElementGroup(bucket, normalProvenance(row), token));
            }
            else
            {
                singles.Add(row);
            }
        }

        return new ModelGltfFidelitySummary(singles.AsReadOnly(), groups.AsReadOnly(), rows.Count);
    }

    /// <summary>Forms an element declaration key: every dimension other than the target index.</summary>
    /// <param name="row">A row with an indexed, non-morph target.</param>
    /// <param name="provenance">Its source-normal provenance, or null.</param>
    /// <returns>The key; a primitive keeps its primitive index, every other kind uses -1 there.</returns>
    private static ElementKey ElementKeyOf(ModelFidelityRow row, SceneNormalProvenance? provenance)
    {
        return (row.Target.Kind, row.Target.PrimitiveIndex ?? -1, row.FeatureId, row.Outcome, row.ReasonCode,
            row.Description, row.Bounds?.Domain, row.Bounds?.Unit, row.Bounds?.MaximumError,
            row.Bounds?.ObservedError is not null, provenance?.Kind, provenance?.RuleId);
    }

    /// <summary>Builds exact contiguous target-index ranges and the maximum of already established observations.</summary>
    /// <param name="rows">At least two same-key rows in increasing original target-index order.</param>
    /// <param name="provenance">The group's common source-normal provenance, or null.</param>
    /// <param name="token">Cancels target and bound traversal.</param>
    /// <returns>A summary with no invented targets, changed classifications or weakened accepted bounds.</returns>
    private static ModelGltfFidelityGroup ElementGroup(List<ModelFidelityRow> rows, SceneNormalProvenance? provenance,
        CancellationToken token)
    {
        var first = rows[0];
        var ranges = new List<(int First, int Last)>();
        var start = first.Target.Index!.Value;
        var last = start;
        var observed = first.Bounds?.ObservedError;
        for (var index = 1; index < rows.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = rows[index];
            var target = row.Target.Index!.Value;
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
        return new ModelGltfFidelityGroup(representative, rows.Count, ranges.AsReadOnly(), provenance);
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
