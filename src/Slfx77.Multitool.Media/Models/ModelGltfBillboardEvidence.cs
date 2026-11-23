// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Interns repeated long billboard evidence without trimming text or conflating source-node identities.</summary>
internal sealed class ModelGltfBillboardEvidence
{
    private readonly Dictionary<string, int> _indices;
    private readonly IReadOnlyList<string> _values;

    /// <summary>Retains private ordered references to strings already owned by the immutable source document.</summary>
    private ModelGltfBillboardEvidence(Dictionary<string, int> indices, IReadOnlyList<string> values)
    {
        _indices = indices;
        _values = values;
    }

    /// <summary>Whether the billboard carrier requires the explicit version-two evidence-reference schema.</summary>
    internal bool HasReferences => _values.Count != 0;

    /// <summary>Reserves the evidence table once, retaining worst-case JSON escaping and fixed schema overhead.</summary>
    internal long TableReservation => HasReferences ? 128 + _values.Sum(value => 4 + 6L * value.Length) : 0;

    /// <summary>Counts exact text occurrences within the existing carrier budget before allocating output JSON.</summary>
    /// <param name="source">The original typed billboard declarations, in source-node order.</param>
    /// <param name="token">Cancels each node and evidence-table traversal.</param>
    /// <returns>A deterministic table containing only repeated strings whose references reduce serialized storage.</returns>
    /// <exception cref="NotSupportedException">The unique text or typed-node domain alone exceeds the carrier budget.</exception>
    internal static ModelGltfBillboardEvidence Create(ModelDocument source, CancellationToken token)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        long reservation = 0;
        var nodes = 0;
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.Billboard is not { } billboard)
            {
                continue;
            }

            if (++nodes > ModelGltfCarriers.MaximumMetadataBytes / 2048)
            {
                throw new NotSupportedException("The typed billboard domain exceeds the four MiB carrier budget.");
            }

            Count(billboard.FacingEvidence, counts, order, ref reservation);
            Count(billboard.ScheduleEvidence, counts, order, ref reservation);
            Count(billboard.SourceScale?.Evidence, counts, order, ref reservation);
        }

        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var values = new List<string>();
        foreach (var value in order)
        {
            token.ThrowIfCancellationRequested();
            var count = counts[value];
            // At most 6144 evidence entries: a reference needs at most four digits and three extra name bytes.
            // Charge the entire table/schema overhead to each candidate, conservatively, using unescaped text size.
            if (count <= 1 || (count - 1) * (value.Length + 2L) <= (long)count * 7 + 49)
            {
                continue;
            }

            indices.Add(value, values.Count);
            values.Add(value);
        }

        return new ModelGltfBillboardEvidence(indices, values.AsReadOnly());
    }

    /// <summary>Reserves an inline string or a bounded table reference at one original field occurrence.</summary>
    /// <param name="value">Exact source text, or null when no evidence is declared.</param>
    /// <returns>A conservative UTF-8 JSON byte allowance for this occurrence.</returns>
    internal long OccurrenceReservation(string? value)
    {
        return value is not null && _indices.ContainsKey(value) ? 16 : 4 + 6L * (value?.Length ?? 0);
    }

    /// <summary>Writes either the original inline field or an unambiguous table-index field, never both.</summary>
    /// <param name="target">The source declaration's fresh JSON object.</param>
    /// <param name="name">The existing evidence field name.</param>
    /// <param name="value">The exact source text; null preserves the absent-field convention.</param>
    internal void Write(JsonObject target, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        if (_indices.TryGetValue(value, out var index))
        {
            target[name + "Ref"] = index;
        }
        else
        {
            target[name] = value;
        }
    }

    /// <summary>Creates the ordered version-two table while leaving the source-owned strings unchanged.</summary>
    /// <param name="token">Cancels before each entry.</param>
    /// <returns>A fresh JSON array with exact evidence strings.</returns>
    internal JsonArray ToJson(CancellationToken token)
    {
        var result = new JsonArray();
        foreach (var value in _values)
        {
            token.ThrowIfCancellationRequested();
            result.Add(JsonValue.Create(value));
        }

        return result;
    }

    /// <summary>Charges a new exact string once and retains its first occurrence, without allocating an escaped copy.</summary>
    /// <param name="value">The original evidence string.</param>
    /// <param name="counts">Exact ordinal occurrence counts.</param>
    /// <param name="order">First-encounter order, independent of dictionary enumeration.</param>
    /// <param name="reservation">The accumulated worst-case unique-text reservation.</param>
    /// <exception cref="NotSupportedException">Unique text cannot fit even with complete deduplication.</exception>
    private static void Count(string? value, Dictionary<string, int> counts, List<string> order, ref long reservation)
    {
        if (value is null)
        {
            return;
        }

        if (counts.TryGetValue(value, out var count))
        {
            counts[value] = checked(count + 1);
            return;
        }

        reservation = checked(reservation + 4 + 6L * value.Length);
        if (reservation > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException(
                "The unique billboard evidence exceeds the conservative four MiB carrier budget.");
        }

        counts.Add(value, 1);
        order.Add(value);
    }
}
