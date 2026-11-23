// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Contains one report destination's failures without stopping conversion or another report destination.</summary>
/// <remarks>
///     The stream is borrowed. Callers serialize item writes, completion, and disposal; each sink records only its
///     first nonfatal failure and stops writing afterward. Disposing the sink still releases its JSON writer.
/// </remarks>
internal sealed class ModelConvertReportSink : IAsyncDisposable
{
    private readonly Action<string> _recordFailure;
    private ModelConvertReportWriter? _writer;

    /// <summary>Starts a report on a borrowed stream, recording initialization failures without preventing conversion.</summary>
    /// <param name="output">The caller-owned destination, which this sink never closes.</param>
    /// <param name="plan">The exact output plan whose header is written immediately.</param>
    /// <param name="recordFailure">Receives the first bounded report failure once; later failures do not replace it.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    internal ModelConvertReportSink(Stream output, ModelOutputPlan plan, Action<string> recordFailure)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(recordFailure);
        _recordFailure = recordFailure;
        try
        {
            _writer = new ModelConvertReportWriter(output, plan);
        }
        catch (Exception error) when (IsReportFailure(error))
        {
            RecordFailure(error);
        }
    }

    /// <summary>The first destination failure, bounded to 2,048 characters plus a truncation marker, or null.</summary>
    internal string? Failure { get; private set; }

    /// <summary>Releases the JSON writer even after a report failure, leaving the borrowed destination open.</summary>
    /// <returns>Completion of writer disposal; nonfatal cleanup failures retain the first report failure.</returns>
    public async ValueTask DisposeAsync()
    {
        var writer = _writer;
        _writer = null;
        if (writer is null)
        {
            return;
        }

        try
        {
            await writer.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (IsReportFailure(error))
        {
            RecordFailure(error);
        }
    }

    /// <summary>Writes one item unless this destination has already failed or its writer has been released.</summary>
    /// <param name="detail">The current terminal item and its complete available evidence.</param>
    /// <returns>Completion after the item is flushed or a nonfatal destination failure is recorded.</returns>
    /// <exception cref="ArgumentNullException">The detail is null, including after a previous report failure.</exception>
    internal async ValueTask WriteItemAsync(ModelConversionDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        if (Failure is not null || _writer is not { } writer)
        {
            return;
        }

        try
        {
            await writer.WriteItemAsync(detail).ConfigureAwait(false);
        }
        catch (Exception error) when (IsReportFailure(error))
        {
            RecordFailure(error);
        }
    }

    /// <summary>Finishes this report independently of other destinations, unless this sink has failed or been disposed.</summary>
    /// <param name="result">The completed conversion accounting to serialize.</param>
    /// <returns>Completion after final JSON is flushed or a nonfatal destination failure is recorded.</returns>
    /// <exception cref="ArgumentNullException">The result is null, including after a previous report failure.</exception>
    internal async Task CompleteAsync(ModelConvertResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (Failure is not null || _writer is not { } writer)
        {
            return;
        }

        try
        {
            await writer.CompleteAsync(result).ConfigureAwait(false);
        }
        catch (Exception error) when (IsReportFailure(error))
        {
            RecordFailure(error);
        }
    }

    /// <summary>
    ///     Retains one bounded failure and notifies the observer once without allowing observer failure to stop
    ///     conversion.
    /// </summary>
    /// <param name="error">The first report initialization, write, completion, or disposal error.</param>
    private void RecordFailure(Exception error)
    {
        if (Failure is not null)
        {
            return;
        }

        var message = error.Message;
        Failure = message.Length <= 2048 ? message : message[..2048] + " [truncated]";
        try
        {
            _recordFailure(Failure);
        }
        catch (Exception callbackError) when (IsReportFailure(callbackError))
        {
            // The original report failure remains available through Failure if its observer cannot record it.
        }
    }

    /// <summary>Matches conversion's nonfatal exception boundary without hiding process-integrity or allocation failures.</summary>
    /// <param name="error">The exception raised by this destination or its failure observer.</param>
    /// <returns>Whether the exception can be recorded while independent conversion work continues.</returns>
    private static bool IsReportFailure(Exception error)
    {
        return error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
    }
}
