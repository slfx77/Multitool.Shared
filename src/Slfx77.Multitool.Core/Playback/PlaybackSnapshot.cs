namespace Slfx77.Multitool.Core.Playback;

/// <summary>An immutable observation of playback; a null duration denotes an unknown or unbounded timeline.</summary>
/// <param name="State">The backend's current state.</param>
/// <param name="Capabilities">Commands currently available for this source.</param>
/// <param name="Position">Elapsed source time, independent of UI clock or refresh rate.</param>
/// <param name="Duration">Known source duration, or null while unknown.</param>
/// <param name="Volume">Linear volume between zero and one.</param>
/// <param name="ErrorMessage">A backend failure description, or null.</param>
public sealed record PlaybackSnapshot(
    PlaybackState State,
    PlaybackCapabilities Capabilities,
    TimeSpan Position,
    TimeSpan? Duration,
    double Volume = 1,
    string? ErrorMessage = null)
{
    /// <summary>The state displayed when no source is attached.</summary>
    public static PlaybackSnapshot Empty { get; } =
        new(PlaybackState.Empty, PlaybackCapabilities.None, TimeSpan.Zero, null);
}
