// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

using GroupKey =
    (int Mesh, int Primitive, string Feature, Slfx77.Multitool.Core.Models.Export.ModelFidelityOutcome? Outcome,
    string Reason, string Description, string? Domain, string? Unit, double? Maximum, bool Observed);
using ElementKey =
    (Slfx77.Multitool.Core.Models.SceneElementKind Kind, int Primitive, string Feature,
    Slfx77.Multitool.Core.Models.Export.ModelFidelityOutcome? Outcome, string Reason, string Description, string? Domain
    ,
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
    /// <summary>
    ///     The slot an element group's description holds in place of each SHA-256 token (64 lowercase hex characters
    ///     between non-hex characters) that differs between its targets; the group carries the tokens per target.
    /// </summary>
    internal const string HashPlaceholder = "{sha256}";

    /// <summary>The length of a hex SHA-256 token.</summary>
    private const int HashLength = 64;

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
        {
            throw new ArgumentException("The fidelity summary requires a bounded complete report.", nameof(rows));
        }

        var buckets = new Dictionary<GroupKey, List<ModelFidelityRow>>();
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind != SceneElementKind.MorphTarget)
            {
                continue;
            }

            var key = Key(row);
            if (!buckets.TryGetValue(key, out var bucket))
            {
                buckets.Add(key, bucket = []);
            }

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
            if (ReferenceEquals(bucket[0], row))
            {
                groups.Add(Group(bucket, token));
            }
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
    ///     Descriptions that differ only in SHA-256 tokens (a produced image's payload hash) group under one template with
    ///     the tokens kept per target (<see cref="HashPlaceholder" />); a description that already contains the placeholder
    ///     text is compared exactly.
    /// </remarks>
    internal static ModelGltfFidelitySummary CreateWithElements(IReadOnlyList<ModelFidelityRow> rows,
        Func<ModelFidelityRow, SceneNormalProvenance?> normalProvenance, Func<ModelFidelityRow, bool> keepSingle,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(normalProvenance);
        ArgumentNullException.ThrowIfNull(keepSingle);
        token.ThrowIfCancellationRequested();
        if (rows.Count > ModelFidelityReport.MaximumRows)
        {
            throw new ArgumentException("The fidelity summary requires a bounded complete report.", nameof(rows));
        }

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
                if (bucket.Count < 2)
                {
                    singles.Add(row);
                }
                else if (ReferenceEquals(bucket[0], row))
                {
                    groups.Add(Group(bucket, token));
                }
            }
            else if (elementKeys.TryGetValue(row, out var key) && elementBuckets[key] is { Count: > 1 } bucket)
            {
                if (ReferenceEquals(bucket[0], row))
                {
                    groups.Add(ElementGroup(bucket, normalProvenance(row), token));
                }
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
            SplitHashes(row.Description).Template, row.Bounds?.Domain, row.Bounds?.Unit, row.Bounds?.MaximumError,
            row.Bounds?.ObservedError is not null, provenance?.Kind, provenance?.RuleId);
    }

    /// <summary>Replaces each SHA-256 token of a description with <see cref="HashPlaceholder" />, keeping the tokens.</summary>
    /// <param name="description">The exact row description.</param>
    /// <returns>The template and its tokens in order; the description itself and no tokens when it has none.</returns>
    internal static (string Template, IReadOnlyList<string> Values) SplitHashes(string description)
    {
        if (description.Contains(HashPlaceholder, StringComparison.Ordinal))
        {
            return (description, []);
        }

        StringBuilder? template = null;
        List<string>? values = null;
        var copied = 0;
        var index = 0;
        while (index + HashLength <= description.Length)
        {
            if (IsHashAt(description, index))
            {
                template ??= new StringBuilder(description.Length);
                values ??= [];
                template.Append(description, copied, index - copied).Append(HashPlaceholder);
                values.Add(description.Substring(index, HashLength));
                index += HashLength;
                copied = index;
            }
            else
            {
                index++;
            }
        }

        if (template is null)
        {
            return (description, []);
        }

        template.Append(description, copied, description.Length - copied);
        return (template.ToString(), values!.AsReadOnly());
    }

    /// <summary>Whether exactly 64 lowercase hex characters, bounded by non-hex characters, start at an index.</summary>
    private static bool IsHashAt(string text, int start)
    {
        if (start > 0 && IsHex(text[start - 1]))
        {
            return false;
        }

        var end = start + HashLength;
        if (end < text.Length && IsHex(text[end]))
        {
            return false;
        }

        for (var index = start; index < end; index++)
        {
            if (!IsHex(text[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A lowercase hex digit.</summary>
    private static bool IsHex(char value)
    {
        return value is >= '0' and <= '9' or >= 'a' and <= 'f';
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
            {
                throw new ArgumentException("Summary targets must be unique and ordered.", nameof(rows));
            }

            if (target != (long)last + 1)
            {
                ranges.Add((start, last));
                start = target;
            }

            last = target;
            if (observed is { } known)
            {
                observed = Math.Max(known, row.Bounds!.ObservedError!.Value);
            }
        }

        ranges.Add((start, last));
        var bounds = first.Bounds is { } original
            ? new ModelFidelityBounds(original.Domain, original.Unit, original.MaximumError, observed)
            : null;
        var (template, firstValues) = SplitHashes(first.Description);
        List<IReadOnlyList<string>>? values = null;
        if (firstValues.Count > 0)
        {
            values = new List<IReadOnlyList<string>>(rows.Count);
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                values.Add(SplitHashes(row.Description).Values);
            }
        }

        var representative = new ModelFidelityRow(first.Target, first.FeatureId, first.Outcome,
            first.ReasonCode, template, bounds);
        return new ModelGltfFidelityGroup(representative, rows.Count, ranges.AsReadOnly(), provenance,
            values?.AsReadOnly());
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
            {
                throw new ArgumentException("Summary targets must be unique and ordered.", nameof(rows));
            }

            if (target != (long)last + 1)
            {
                ranges.Add((start, last));
                start = target;
            }

            last = target;
            if (observed is { } known)
            {
                observed = Math.Max(known, row.Bounds!.ObservedError!.Value);
            }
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
