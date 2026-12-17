// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Writes a completed writer result and every fidelity explanation through one borrowed text destination.</summary>
public static class ModelWriteTextFormatter
{
    /// <summary>Writes the outcome, output path, committed byte count, reason and complete original fidelity rows and bounds.</summary>
    /// <param name="destination">The caller-owned writer, left open and not flushed.</param>
    /// <param name="result">The original converted or skipped result; no writer or source is invoked.</param>
    /// <param name="cancellationToken">Cancels before output, between fields and during escaped text.</param>
    /// <exception cref="ArgumentNullException">The destination or result is null.</exception>
    /// <exception cref="OperationCanceledException">Output was canceled; already written text remains.</exception>
    /// <exception cref="IOException">The destination cannot accept text.</exception>
    /// <exception cref="ObjectDisposedException">The destination has been closed by its owner.</exception>
    /// <remarks>
    ///     Numbers are invariant; unknown values remain question marks and unresolved outcomes remain pending.
    ///     Source controls are escaped without truncation. Formatting neither changes the result nor takes ownership of
    ///     output.
    /// </remarks>
    public static void Write(TextWriter destination, ModelWriteResult result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        ModelFidelityTextFormatter.Line(destination, "outcome", result.Outcome.ToString(), cancellationToken);
        ModelFidelityTextFormatter.Line(destination, "outputPath", result.OutputPath, cancellationToken);
        ModelFidelityTextFormatter.Line(destination, "bytesWritten",
            result.BytesWritten.ToString(CultureInfo.InvariantCulture),
            cancellationToken);
        ModelFidelityTextFormatter.Line(destination, "reason", result.Reason, cancellationToken);
        ModelFidelityTextFormatter.Write(destination, result.Fidelity, "", cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }
}
