using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Presents borrowed track descriptions and requests explicit changes without owning media or its clock.</summary>
/// <remarks>
///     Use on the UI thread. The source owner confirms changes through <see cref="SetTracks" />;
///     a request never silently changes the confirmed selection. Language updates retain the existing choice controls.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class NativeMediaTrackSelector : UserControl
{
    private readonly ComboBox _audio = CreateChoices("Playback.Tracks.Audio");
    private readonly DropDownButton _button = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    private readonly Flyout _flyout = new();
    private readonly ComboBox _video = CreateChoices("Playback.Tracks.Video");
    private bool _canChange;
    private bool _canDisableVideo = true;
    private bool _isBusy;
    private DecodedMediaTrackSelection _selection = new(null, null);
    private IStringCatalog _strings = SharedStrings.Create();
    private DecodedMediaTrack[] _tracks = [];
    private bool _updating;

    /// <summary>Creates one retained flyout containing only the media kinds present in the source.</summary>
    public NativeMediaTrackSelector()
    {
        var panel = new StackPanel { Spacing = 12, MinWidth = 240, MaxWidth = 440 };
        panel.Children.Add(_audio);
        panel.Children.Add(_video);
        _flyout.Content = panel;
        _button.Flyout = _flyout;
        AutomationProperties.SetAutomationId(_button, "Playback.Tracks");
        _audio.SelectionChanged += OnSelectionChanged;
        _video.SelectionChanged += OnSelectionChanged;
        Content = _button;
        Visibility = Visibility.Collapsed;
        RefreshText();
    }

    /// <summary>Whether a kind has alternatives, including unsupported occurrences, or an omitted kind can be enabled.</summary>
    /// <remarks>An ordinary source with one selected audio and one selected video track does not need a toolbar.</remarks>
    public bool HasChoices => _tracks.Count(track => track.Kind == DecodedMediaKind.Audio) > 1
                              || _tracks.Count(track => track.Kind == DecodedMediaKind.Video) > 1
                              || (_selection.AudioTrackId is null && _selection.VideoTrackId is not null
                                                                  && _tracks.Any(track =>
                                                                      track.Kind == DecodedMediaKind.Audio &&
                                                                      track.IsSupported))
                              || (_selection.VideoTrackId is null && _selection.AudioTrackId is not null
                                                                  && _tracks.Any(track =>
                                                                      track.Kind == DecodedMediaKind.Video &&
                                                                      track.IsSupported));

    /// <summary>Requests a supported selection after a user changes a choice; the owner must confirm or reject it.</summary>
    public event EventHandler<DecodedMediaTrackSelection>? TrackSelectionRequested;

    /// <summary>Publishes source-owned track state without raising a selection request or touching playback.</summary>
    /// <param name="tracks">Actual source occurrences, copied for stable presentation until the next publication.</param>
    /// <param name="selection">
    ///     The confirmed selection, including an occurrence which has become unsupported;
    ///     both identifiers may be null while opening or for an empty or unavailable source.
    /// </param>
    /// <param name="canChange">Whether the owning playback path currently supports explicit track changes.</param>
    /// <param name="isBusy">Whether an owning operation is preparing a selection and further requests must wait.</param>
    /// <param name="canDisableVideo">Whether the backend permits disabling selected video while retaining audio.</param>
    /// <exception cref="ArgumentNullException">The descriptions or selection are null.</exception>
    /// <exception cref="ArgumentException">Identities are blank, duplicated, missing, or selected with the wrong kind.</exception>
    public void SetTracks(IReadOnlyList<DecodedMediaTrack> tracks, DecodedMediaTrackSelection selection,
        bool canChange, bool isBusy = false, bool canDisableVideo = true)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(selection);
        var snapshot = tracks.ToArray();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in snapshot)
        {
            if (track is null || string.IsNullOrWhiteSpace(track.Id) || !identities.Add(track.Id)
                || !Enum.IsDefined(track.Kind))
            {
                throw new ArgumentException("Tracks require unique nonblank identities and a known media kind.",
                    nameof(tracks));
            }
        }

        ValidateSelection(snapshot, selection.AudioTrackId, DecodedMediaKind.Audio);
        ValidateSelection(snapshot, selection.VideoTrackId, DecodedMediaKind.Video);
        _updating = true;
        try
        {
            if (!_tracks.SequenceEqual(snapshot))
            {
                _flyout.Hide();
                _tracks = snapshot;
                Populate(_audio, DecodedMediaKind.Audio);
                Populate(_video, DecodedMediaKind.Video);
            }

            _selection = selection;
            _canChange = canChange;
            _isBusy = isBusy;
            _canDisableVideo = canDisableVideo;
            RestoreSelection();
            RefreshText();
            if (!HasChoices)
            {
                DismissTransientUi();
            }

            Visibility = HasChoices ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Closes the borrowed choices when their owning preview leaves its pane or replaces its player.</summary>
    public void DismissTransientUi()
    {
        _audio.IsDropDownOpen = false;
        _video.IsDropDownOpen = false;
        _flyout.Hide();
    }

    /// <summary>Refreshes display properties in place using the preview's existing shared language catalog.</summary>
    /// <param name="strings">The current window's shared strings, including its pseudo-localization setting.</param>
    internal void SetStrings(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        _strings = strings;
        RefreshText();
    }

    /// <summary>Creates a standard rounded selector with a stable automation identity and flexible caption width.</summary>
    /// <param name="automationId">The invariant media-kind selector identifier.</param>
    /// <returns>A retained native ComboBox; no source or decoder is created.</returns>
    private static ComboBox CreateChoices(string automationId)
    {
        var choices = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MaxWidth = 440 };
        AutomationProperties.SetAutomationId(choices, automationId);
        return choices;
    }

    /// <summary>Rejects an absent or wrong-kind identity while allowing truthful publication during native failure recovery.</summary>
    /// <param name="tracks">The incoming source snapshot.</param>
    /// <param name="id">The selected identity, or null to omit this kind.</param>
    /// <param name="kind">The required occurrence kind.</param>
    private static void ValidateSelection(DecodedMediaTrack[] tracks, string? id, DecodedMediaKind kind)
    {
        if (id is not null && !tracks.Any(track => track.Id == id && track.Kind == kind))
        {
            throw new ArgumentException("A selected track must be an existing occurrence of its media kind.",
                nameof(id));
        }
    }

    /// <summary>Replaces choices only when the source descriptions change, retaining unsupported occurrences for inspection.</summary>
    /// <param name="choices">The retained selector for this kind.</param>
    /// <param name="kind">The kind whose actual tracks are shown.</param>
    private void Populate(ComboBox choices, DecodedMediaKind kind)
    {
        choices.Items.Clear();
        choices.Items.Add(new ComboBoxItem());
        foreach (var track in _tracks.Where(track => track.Kind == kind))
        {
            var item = new ComboBoxItem { Tag = track, IsEnabled = track.IsSupported };
            AutomationProperties.SetAutomationId(item, $"Playback.Tracks.{kind}.{track.Id}");
            choices.Items.Add(item);
        }

        choices.Visibility = choices.Items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Reapplies the confirmed selection and prevents disabling the last selected media kind.</summary>
    private void RestoreSelection()
    {
        RestoreKind(_audio, _selection.AudioTrackId, _selection.VideoTrackId is not null);
        RestoreKind(_video, _selection.VideoTrackId, _canDisableVideo && _selection.AudioTrackId is not null);
        _audio.IsEnabled = _canChange && !_isBusy;
        _video.IsEnabled = _canChange && !_isBusy;
    }

    /// <summary>Updates a choice without replacing its items, with None enabled only while the other kind remains.</summary>
    /// <param name="choices">The retained kind selector.</param>
    /// <param name="id">The confirmed occurrence, or null.</param>
    /// <param name="canDisable">Whether omitting this kind would preserve another selected track.</param>
    private static void RestoreKind(ComboBox choices, string? id, bool canDisable)
    {
        foreach (ComboBoxItem item in choices.Items)
        {
            var track = item.Tag as DecodedMediaTrack;
            if (track is null)
            {
                item.IsEnabled = canDisable;
            }

            if (track?.Id == id && !ReferenceEquals(choices.SelectedItem, item))
            {
                choices.SelectedItem = item;
            }
        }
    }

    /// <summary>Forwards only a user-requested supported change, restoring confirmed state until the owner publishes.</summary>
    /// <param name="sender">The audio or video selector changed by keyboard, pointer, or accessibility activation.</param>
    /// <param name="args">The native choice notification; programmatic publications are suppressed.</param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_updating || sender is not ComboBox choices)
        {
            return;
        }

        var item = choices.SelectedItem as ComboBoxItem;
        var track = item?.Tag as DecodedMediaTrack;
        var requested = ReferenceEquals(choices, _audio)
            ? _selection with { AudioTrackId = track?.Id }
            : _selection with { VideoTrackId = track?.Id };
        _updating = true;
        try
        {
            RestoreSelection();
        }
        finally
        {
            _updating = false;
        }

        if (!_canChange || _isBusy || item is null || !item.IsEnabled || track is { IsSupported: false } ||
            requested == _selection
            || requested is { AudioTrackId: null, VideoTrackId: null })
        {
            return;
        }

        TrackSelectionRequested?.Invoke(this, requested);
    }

    /// <summary>Updates existing captions and accessible descriptions without assigning any selected item.</summary>
    private void RefreshText()
    {
        var title = _strings.GetString(_isBusy ? "Playback.Tracks.Busy" : "Playback.Tracks.Title");
        _button.Content = title;
        AutomationProperties.SetName(_button, title);
        var help = _strings.GetString(_canChange ? "Playback.Tracks.Help" : "Playback.Tracks.ReadOnly");
        AutomationProperties.SetHelpText(_button, help);
        ToolTipService.SetToolTip(_button, help);
        RefreshKindText(_audio, DecodedMediaKind.Audio);
        RefreshKindText(_video, DecodedMediaKind.Video);
    }

    /// <summary>Updates a media kind and its full descriptions, including reasons attached to disabled alternatives.</summary>
    /// <param name="choices">The retained native choices.</param>
    /// <param name="kind">The kind used for the shared caption fallback.</param>
    private void RefreshKindText(ComboBox choices, DecodedMediaKind kind)
    {
        var kindName =
            _strings.GetString(kind == DecodedMediaKind.Audio ? "Playback.Tracks.Audio" : "Playback.Tracks.Video");
        choices.Header = kindName;
        AutomationProperties.SetName(choices, kindName);
        var descriptions = new List<string>();
        foreach (ComboBoxItem item in choices.Items)
        {
            if (item.Tag is not DecodedMediaTrack track)
            {
                ComboBoxCaption.SetText(item, _strings.GetString("Playback.Tracks.None"));
                continue;
            }

            var label = string.IsNullOrWhiteSpace(track.Label)
                ? _strings.Format("Playback.Tracks.Fallback", kindName,
                    track.NativeIndex?.ToString(_strings.Culture) ?? track.Id)
                : track.Label;
            var codec = string.IsNullOrWhiteSpace(track.Codec)
                ? _strings.GetString("Playback.Tracks.UnknownCodec")
                : track.Codec;
            if (!string.IsNullOrWhiteSpace(track.Revision))
            {
                codec = _strings.Format("Playback.Tracks.CodecRevision", codec, track.Revision);
            }

            var caption = string.Join(" · ",
                new[] { label, track.Language, codec }.Where(value => !string.IsNullOrWhiteSpace(value)));
            var details = _strings.Format("Playback.Tracks.Identity", caption, track.Id);
            if (!string.IsNullOrWhiteSpace(track.Platform))
            {
                details += Environment.NewLine + track.Platform;
            }

            if (!track.IsSupported)
            {
                var reason = string.IsNullOrWhiteSpace(track.UnsupportedReason)
                    ? _strings.GetString("Playback.Tracks.Unsupported")
                    : track.UnsupportedReason;
                details += Environment.NewLine + reason;
                caption = _strings.Format("Playback.Tracks.Unavailable", caption);
            }

            ComboBoxCaption.SetText(item, caption);
            AutomationProperties.SetHelpText(item, details);
            ToolTipService.SetToolTip(item, details);
            descriptions.Add(details);
        }

        // A disabled option may not receive pointer or keyboard focus. Its explanation remains available on the selector.
        var help = string.Join(Environment.NewLine + Environment.NewLine, descriptions);
        AutomationProperties.SetHelpText(choices, help);
        ToolTipService.SetToolTip(choices, help);
    }
}
