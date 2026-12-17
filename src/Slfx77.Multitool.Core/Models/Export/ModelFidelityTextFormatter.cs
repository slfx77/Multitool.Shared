// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shares complete invariant fidelity rows between inspection and completed-writer text output.</summary>
internal static class ModelFidelityTextFormatter
{
    /// <summary>Writes every original row and bound in report order without summarizing losses or resolving pending evidence.</summary>
    /// <param name="destination">The borrowed output, left open and unflushed.</param>
    /// <param name="report">The immutable original fidelity report.</param>
    /// <param name="prefix">The caller's established field prefix, including its optional trailing period.</param>
    /// <param name="cancellationToken">Cancels between rows and during escaped field output.</param>
    /// <exception cref="OperationCanceledException">Output was canceled; a written prefix remains.</exception>
    /// <exception cref="IOException">The destination cannot accept text.</exception>
    /// <exception cref="ObjectDisposedException">The destination has been closed by its owner.</exception>
    internal static void Write(TextWriter destination, ModelFidelityReport report, string prefix,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var row in report.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var target = row.Target;
            var identity =
                $"{target.Kind}/{Number(target.Index)}/{Number(target.PrimitiveIndex)}/{Number(target.MorphTargetIndex)}";
            Line(destination, prefix + "fidelity",
                $"{identity} | {row.FeatureId} | {row.Outcome?.ToString() ?? "pending"} | {row.ReasonCode} | {row.Description}",
                cancellationToken);
            if (row.Bounds is { } bounds)
            {
                Line(destination, prefix + "bound",
                    $"{bounds.Domain} | observed {Number(bounds.ObservedError)} | maximum {Number(bounds.MaximumError)} {bounds.Unit}",
                    cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Streams a complete escaped field using the caller's newline convention without flushing or truncating it.</summary>
    /// <param name="destination">The borrowed output.</param>
    /// <param name="key">The established field label.</param>
    /// <param name="value">The original value, or null for an explicit question mark.</param>
    /// <param name="cancellationToken">Cancels before output and throughout long values.</param>
    internal static void Line(TextWriter destination, string key, string? value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        destination.Write(key);
        destination.Write(": ");
        ModelTextOutput.Write(destination, value, int.MaxValue, cancellationToken);
        destination.WriteLine();
    }

    /// <summary>Preserves the inspection formatter's nullable invariant scalar representation.</summary>
    /// <param name="value">The original boxed scalar, or null for an unknown value.</param>
    /// <returns>The invariant scalar text or a question mark, without changing its precision policy.</returns>
    private static string Number(object? value)
    {
        return value is null ? "?" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "?";
    }
}
