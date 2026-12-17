using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Prepares one optional application replacement after native playback and every decoded provider explicitly
///     decline.
/// </summary>
/// <param name="context">The exact prepared input and final decline, with copied native observations when available.</param>
/// <param name="inputLease">Ownership transfers on callback entry, including cancellation, throwing, and returning null.</param>
/// <param name="cancellationToken">The existing session replacement/source lifetime.</param>
/// <returns>A newly owned prepared input, or null to preserve the exact original final-decline exception.</returns>
/// <remarks>
///     The callback must release or transfer its lease on every path. A returned input that still borrows original
///     bytes must retain this lease until its dependents drain. The callback must not replace, clear, or create another
///     playback session. The existing NativeMediaSession drains the original player, adopts a current result,
///     retires stale results and restores native position and presentation intent. Applications must establish
///     selection correspondence before accepting a converted input; labels and occurrence counts alone do not prove it.
///     Failed cleanup must retain retry owners on the primary exception under the existing WindowsFirstMediaInput keys.
/// </remarks>
public delegate Task<PreparedMediaInput?> NativeMediaFinalDeclineRecovery(
    NativeMediaFinalDeclineContext context, MediaInputLease inputLease, CancellationToken cancellationToken);
