// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Operations;

/// <summary>Writes invariant package accounting without claiming Blender import or rendered-output fidelity.</summary>
public static class ModelPackageTextFormatter
{
    /// <summary>Writes publication evidence, planned fidelity counts and independent retirement diagnostics.</summary>
    /// <param name="output">The borrowed writer, left open and not flushed.</param>
    /// <param name="result">The completed operation result; no source or package is reopened.</param>
    /// <param name="cancellationToken">Cancels between fields and during bounded escaped text output.</param>
    /// <exception cref="OperationCanceledException">Formatting was canceled; previously written text remains.</exception>
    /// <remarks>
    ///     Source names and diagnostic controls are escaped. A published zip only establishes package creation;
    ///     its planned Blender rows are not proof of a successful import, encoded .blend file or rendered parity.
    /// </remarks>
    public static void Write(TextWriter output, ModelPackageResult result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        Line(output, "file", result.Input.RelativePath, cancellationToken);
        Line(output, "outcome", result.Outcome.ToString(), cancellationToken);
        Line(output, "output", result.OutputPath, cancellationToken);
        Line(output, "bytesWritten", result.BytesWritten.ToString(CultureInfo.InvariantCulture), cancellationToken);
        Line(output, "evidence", "Blender package only; Blender was not run.", cancellationToken);
        if (result.PlannedFidelity is { } fidelity)
        {
            var counts = Enum.GetValues<ModelFidelityOutcome>().Select(outcome =>
                outcome.ToString().ToLowerInvariant() + " " +
                fidelity.Count(outcome).ToString(CultureInfo.InvariantCulture));
            Line(output, "plannedFidelity", string.Join(", ", counts) + ", pending " +
                                            fidelity.PendingCount.ToString(CultureInfo.InvariantCulture),
                cancellationToken);
        }

        if (result.Reason is not null)
        {
            Line(output, "reason", result.Reason, cancellationToken);
        }

        if (result.CleanupFailure is not null)
        {
            Line(output, "cleanupFailure", result.CleanupFailure, cancellationToken);
        }

        if (result.ExitCode != 0)
        {
            Line(output, "exitCode", result.ExitCode.ToString(CultureInfo.InvariantCulture), cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes one bounded line-safe field using the common model diagnostic policy.</summary>
    private static void Line(TextWriter output, string key, string? value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        output.Write(key);
        output.Write(": ");
        ModelTextOutput.Write(output, value, 32768, cancellationToken);
        output.WriteLine();
    }
}
