namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Describes one audio source descriptor without equating its source index with a playback-list position.</summary>
/// <param name="NativeId">Invariant decimal IMFStreamDescriptor identifier within this file's presentation.</param>
/// <param name="SourceStreamIndex">Absolute source descriptor index, used only after unambiguous catalog binding.</param>
/// <param name="Language">Original source language when present.</param>
/// <param name="CodecSubtype">Original Media Foundation encoding subtype GUID.</param>
/// <param name="SampleRate">Original declared sample rate, or null when absent.</param>
/// <param name="Channels">Original declared channel count, or null when absent.</param>
public sealed record NativeFilePcmTrack(
    string NativeId,
    int SourceStreamIndex,
    string? Language,
    Guid CodecSubtype,
    int? SampleRate,
    int? Channels);
