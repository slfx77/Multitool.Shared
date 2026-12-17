namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains a failed scene/source release and its preparation context until the view registers and reports it.</summary>
/// <remarks>
///     The failed release task has already attempted its owner. Retention is not retry authorization
///     or successful cleanup. Only the input's internal claimant route may retry an existing ordered media
///     owner after complete preparation and native retirement; never invoke SourceOwner directly.
///     A view using OwnedPreparation must catch/register this exception
///     inside its factory wrapper, before that helper can suppress a stale factory failure.
/// </remarks>
internal sealed class NativeSceneCleanupException : Exception
{
    /// <summary>Retains the exact failed input, original owner exception and optional preparation failure.</summary>
    /// <param name="failedInput">Input still retaining the source whose cleanup failed.</param>
    /// <param name="cleanupFailure">Actual source cleanup error, or an already typed release failure.</param>
    /// <param name="preparationFailure">Optional earlier preparation error or cancellation.</param>
    internal NativeSceneCleanupException(NativeSceneInput failedInput, Exception cleanupFailure,
        Exception? preparationFailure = null)
        : base("Native scene source cleanup failed; the input remains retained for reporting.",
            preparationFailure is null ? cleanupFailure : new AggregateException(preparationFailure, cleanupFailure))
    {
        FailedInput = failedInput;
        SourceOwner = failedInput.RetainedSourceOwner;
        CleanupFailure = cleanupFailure is NativeSceneCleanupException known ? known.CleanupFailure : cleanupFailure;
        PreparationFailure = preparationFailure;
    }

    /// <summary>Gets the exact input retaining the incomplete source release.</summary>
    internal NativeSceneInput FailedInput { get; }

    /// <summary>Gets the original retained source owner for registration/reporting, never for duplicate cleanup.</summary>
    internal IAsyncDisposable? SourceOwner { get; }

    /// <summary>Gets the original source owner's exact cleanup exception.</summary>
    internal Exception CleanupFailure { get; }

    /// <summary>Gets the preparation error/cancellation that preceded cleanup, when present.</summary>
    internal Exception? PreparationFailure { get; }
}
