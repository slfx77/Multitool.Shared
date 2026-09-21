namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains one requested Play until its exact source target and native completion are ready.</summary>
/// <param name="Serial">Owner command identity used to reject queued callbacks after Pause or replacement.</param>
/// <param name="PresentationVersion">The pane activation that requested playback.</param>
/// <param name="Target">The native elapsed seek target, before decoder alignment.</param>
internal sealed record NativeDecodedPlayIntent(long Serial, long PresentationVersion, TimeSpan Target);
