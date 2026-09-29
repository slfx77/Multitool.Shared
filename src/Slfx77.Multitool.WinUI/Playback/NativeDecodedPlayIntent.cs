namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Retains requested Play through target readiness and native completion until playback is confirmed or intent is
///     canceled.
/// </summary>
/// <param name="Serial">Owner command identity used to reject queued callbacks after Pause or replacement.</param>
/// <param name="PresentationVersion">The pane activation that requested playback.</param>
/// <param name="Target">The native elapsed seek target, before decoder alignment.</param>
internal sealed record NativeDecodedPlayIntent(long Serial, long PresentationVersion, TimeSpan Target);
