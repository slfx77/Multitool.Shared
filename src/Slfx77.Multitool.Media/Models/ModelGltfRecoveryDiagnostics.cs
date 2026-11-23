// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reports bounded numeric recovery diagnostics without embedding arbitrary producer payloads.</summary>
internal static class ModelGltfRecoveryDiagnostics
{
    private const int MaximumCharacters = 4096;
    private const int MaximumCounters = 256;

    /// <summary>Retains numeric and Boolean diagnostic leaves as escaped JSON-pointer paths with exact JSON values.</summary>
    /// <param name="derivation">Reader-owned recovery provenance; its recipe is never executed.</param>
    /// <param name="token">Cancels bounded metadata traversal.</param>
    /// <returns>A report explaining the recovery and its counters, without a claim of pixel equivalence.</returns>
    /// <exception cref="NotSupportedException">The counters cannot all fit the bounded report; none are silently truncated.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested during traversal.</exception>
    internal static string Describe(SceneImageDerivation derivation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string prefix = "Uses reader-produced recovery pixels without an established source-equivalence bound. " +
                              "Numeric and Boolean diagnostics are provenance only: ";
        if (derivation.DetailsJson is null)
        {
            return prefix + "not supplied.";
        }

        using var json = JsonDocument.Parse(derivation.DetailsJson);
        var result = new StringBuilder(prefix);
        var count = 0;
        Append(json.RootElement, "", result, ref count, token);
        if (count == 0)
        {
            result.Append("none supplied.");
        }

        result.Append(" Other recipe details remain in the original source document.");
        return result.ToString();
    }

    /// <summary>Walks the already bounded source JSON and fails if complete scalar diagnostics exceed report capacity.</summary>
    /// <param name="value">The current provenance value.</param>
    /// <param name="path">An escaped JSON pointer locating this value in the original details.</param>
    /// <param name="result">The bounded report under construction.</param>
    /// <param name="count">The number of numeric and Boolean leaves already retained.</param>
    /// <param name="token">Cancels each property, element and scalar visit.</param>
    private static void Append(JsonElement value, string path, StringBuilder result, ref int count,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (path.Length > MaximumCharacters)
        {
            throw new NotSupportedException("Recovery diagnostic paths exceed the bounded GLB report capacity.");
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    Append(property.Value, path + "/" + property.Name.Replace("~", "~0", StringComparison.Ordinal)
                        .Replace("/", "~1", StringComparison.Ordinal), result, ref count, token);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var element in value.EnumerateArray())
                {
                    Append(element, path + "/" + (index++).ToString(CultureInfo.InvariantCulture), result, ref count,
                        token);
                }

                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                var name = "\"" + JsonEncodedText.Encode(path) + "\"";
                var scalar = value.GetRawText();
                if (count == MaximumCounters || result.Length + name.Length + scalar.Length + 3 > MaximumCharacters)
                {
                    throw new NotSupportedException(
                        "Recovery diagnostics exceed the bounded GLB report capacity; no counters were truncated.");
                }

                if (count++ != 0)
                {
                    result.Append("; ");
                }

                result.Append(name).Append('=').Append(scalar);
                break;
        }
    }
}
