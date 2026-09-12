namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Releases prepared input prerequisites only after both native player and waveform dependents have retired.</summary>
internal static class NativeMediaInputRetirement
{
    /// <summary>Drains the independent scan and preserves input ownership after any failed dependent retirement.</summary>
    /// <param name="input">The prepared native input and its ordered source/file owners.</param>
    /// <param name="waveform">The optional independently owned decoder scan.</param>
    /// <param name="nativeFailure">Failure detaching or releasing the already retired native player, or null.</param>
    /// <remarks>Optional generation failure does not fail waveform disposal. An actual failed retirement blocks
    /// input release; NativeMediaRetirements retains every owner and reports the failure on later shutdown.</remarks>
    internal static async Task ReleaseAsync(IAsyncDisposable? input, IAsyncDisposable? waveform, Exception? nativeFailure)
    {
        Exception? failure = nativeFailure;
        if (waveform is not null)
        {
            try { await waveform.DisposeAsync(); }
            catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        }
        if (failure is null && input is not null)
        {
            try { await input.DisposeAsync(); }
            catch (Exception error) { failure = error; }
        }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
