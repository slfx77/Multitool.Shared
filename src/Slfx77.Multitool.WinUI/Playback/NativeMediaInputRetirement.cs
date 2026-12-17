using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Releases prepared input prerequisites only after the native player and independent analysis dependents have
///     retired.
/// </summary>
internal static class NativeMediaInputRetirement
{
    /// <summary>Drains the independent scan and preserves input ownership after any failed dependent retirement.</summary>
    /// <param name="input">The prepared native input and its ordered source/file owners.</param>
    /// <param name="waveform">The optional independently owned decoder scan.</param>
    /// <param name="nativeFailure">Failure detaching or releasing the already retired native player, or null.</param>
    /// <param name="timeline">The optional independent timeline scan, drained even when another dependent fails.</param>
    /// <param name="nativeRetirement">
    ///     Optional pending native shutdown; input remains retained until it completes
    ///     successfully.
    /// </param>
    /// <remarks>
    ///     Optional generation failure does not fail waveform disposal. An actual failed retirement blocks
    ///     input release; NativeMediaRetirements retains every owner and reports the failure on later shutdown.
    /// </remarks>
    /// <param name="inputRetirementFailed">
    ///     Optional nonthrowing internal notification that the final input disposal failed after every dependent
    ///     retirement succeeded. It records eligibility only; it must not start another disposal attempt.
    /// </param>
    internal static async Task ReleaseAsync(IAsyncDisposable? input, IAsyncDisposable? waveform,
        Exception? nativeFailure,
        IAsyncDisposable? timeline = null, Task? nativeRetirement = null, Action? inputRetirementFailed = null)
    {
        var failure = nativeFailure;
        if (waveform is not null)
        {
            try
            {
                await waveform.DisposeAsync();
            }
            catch (Exception error)
            {
                failure = failure is null ? error : new AggregateException(failure, error);
            }
        }

        if (timeline is not null)
        {
            try
            {
                await timeline.DisposeAsync();
            }
            catch (Exception error)
            {
                failure = failure is null ? error : new AggregateException(failure, error);
            }
        }

        if (nativeRetirement is not null)
        {
            try
            {
                await nativeRetirement;
            }
            catch (Exception error)
            {
                failure = failure is null ? error : new AggregateException(failure, error);
            }
        }

        if (failure is null && input is not null)
        {
            try
            {
                await input.DisposeAsync();
            }
            catch (Exception error)
            {
                failure = error;
                inputRetirementFailed?.Invoke();
            }
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
