using Windows.Media.Playback;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns native dialogue audio, binding captions and source-path presentation in one retained control.</summary>
/// <remarks>
///     Applications resolve dialogue identities and supply verified prepared inputs. This control owns the existing native
///     media session and preview; it does not introduce a resolver, source snapshot or playback clock.
///     Public operations run on the owning dispatcher. Language updates change display bindings only.
///     Owned AWE adaptation under the root 0BSD license; source provenance is recorded in NOTICE.md.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class NativeDialoguePreview : UserControl, IAsyncDisposable
{
    private readonly TextBlock _heading = new();
    private readonly NativeMediaSession _media;
    private readonly TextBlock _path = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private string? _automationId;
    private long _binding;
    private bool _disposed;
    private LocalizationController? _localization;
    private Task? _shutdown;

    /// <summary>Creates AWE's native heading/status/path layout and one paused audio owner with a waveform.</summary>
    public NativeDialoguePreview()
    {
        _heading.Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"];
        _path.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
        Playback = new NativeMediaPreview
        {
            IsAudioOnly = true, ShowAudioWaveform = true, Volume = 0.8, Visibility = Visibility.Collapsed
        };
        var layout = new StackPanel { Spacing = 6 };
        layout.Children.Add(_heading);
        layout.Children.Add(_status);
        layout.Children.Add(_path);
        layout.Children.Add(Playback);
        Content = layout;
        Visibility = Visibility.Collapsed;
        _media = new NativeMediaSession(Playback);
        _media.Failed += OnMediaFailed;
    }

    /// <summary>Whether the section's own heading shows. A pane that already names the audio turns this off.</summary>
    public bool ShowsHeading
    {
        get => _heading.Visibility == Visibility.Visible;
        set => _heading.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Gets the borrowed native transport and waveform; this control owns their disposal.</summary>
    public NativeMediaPreview Playback { get; }

    /// <summary>Gets the borrowed current player, or null while preparing or after clearing; callers do not dispose it.</summary>
    public MediaPlayer? Player => _media.Player;

    /// <summary>Publishes one shutdown marker before draining media and disposing its borrowed presentation.</summary>
    /// <returns>The same completion for repeated or reentrant retirement requests.</returns>
    /// <exception cref="InvalidOperationException">The method runs off the owning dispatcher.</exception>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_shutdown is not null)
        {
            return new ValueTask(_shutdown);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdown = completion.Task;
        _disposed = true;
        ++_binding;
        _ = DisposeCoreAsync(completion);
        return new ValueTask(_shutdown);
    }

    /// <summary>Reports the accessible composite while preserving native text and stock transport peers.</summary>
    /// <returns>A group peer with this control's automation identity.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NativeDialoguePreviewAutomationPeer(this);
    }

    /// <summary>Binds the existing window's language and stable child identities without replacing playback controls.</summary>
    /// <param name="localization">The borrowed window display owner, retained until this control is disposed.</param>
    /// <param name="heading">An immutable raw or resource caption for the dialogue section.</param>
    /// <param name="automationId">The stable prefix for Heading, AudioStatus, AudioPath and Playback child identities.</param>
    /// <exception cref="ArgumentNullException">A required display owner or heading is null.</exception>
    /// <exception cref="ArgumentException">The automation prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">Initialization uses another owner/prefix or runs off the dispatcher.</exception>
    /// <exception cref="ObjectDisposedException">This control has retired.</exception>
    public void Initialize(LocalizationController localization, DocumentText heading, string automationId = "Dialogue")
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        if (_localization is not null && (!ReferenceEquals(_localization, localization) ||
                                          !string.Equals(_automationId, automationId, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "The dialogue preview already belongs to another display owner or identity.");
        }

        _localization = localization;
        _automationId = automationId;
        AutomationProperties.SetAutomationId(this, automationId);
        AutomationProperties.SetAutomationId(_heading, automationId + ".Heading");
        AutomationProperties.SetAutomationId(_status, automationId + ".AudioStatus");
        AutomationProperties.SetAutomationId(_path, automationId + ".AudioPath");
        AutomationProperties.SetAutomationId(Playback, automationId + ".Playback");
        localization.Bind(_heading, TextBlock.TextProperty, heading.Resolve);
        Playback.SetLocalization(localization);
    }

    /// <summary>Shows a resolved or pending binding caption and the original selectable source path.</summary>
    /// <param name="text">Immutable display text whose resource form follows live language changes.</param>
    /// <param name="sourcePath">The exact source path, or null for an empty path; never localized.</param>
    /// <remarks>Clear the previous row before resolving a different identity. This method does not replace a media input.</remarks>
    /// <exception cref="InvalidOperationException">The display owner is missing or the dispatcher is wrong.</exception>
    /// <exception cref="ObjectDisposedException">This control has retired.</exception>
    public void ShowStatus(DocumentText text, string? sourcePath = null)
    {
        SetStatus(text);
        _path.Text = sourcePath ?? "";
        Visibility = Visibility.Visible;
    }

    /// <summary>Changes only the retained binding or failure caption, preserving the source path and active native session.</summary>
    /// <param name="text">Immutable raw or catalog-based display text.</param>
    /// <exception cref="ArgumentNullException">The display text is null.</exception>
    /// <exception cref="InvalidOperationException">The display owner is missing or the dispatcher is wrong.</exception>
    /// <exception cref="ObjectDisposedException">This control has retired.</exception>
    public void SetStatus(DocumentText text)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(text);
        var localization = _localization ??
                           throw new InvalidOperationException(
                               "Initialize the dialogue preview before displaying a binding.");
        localization.Bind(_status, TextBlock.TextProperty, text.Resolve);
    }

    /// <summary>Prepares one verified voice paused through the existing native owner and retains its input ownership.</summary>
    /// <param name="prepare">Produces an owned input; failures release their own partial resources.</param>
    /// <param name="cancellationToken">The selected source's existing lifetime, canceled on source retirement.</param>
    /// <returns>
    ///     Completion after current adoption or canceled/stale input disposal; obsolete failures cannot replace newer
    ///     captions.
    /// </returns>
    /// <exception cref="ArgumentNullException">The input factory is null.</exception>
    /// <exception cref="InvalidOperationException">The display owner is missing or the dispatcher is wrong.</exception>
    /// <exception cref="ObjectDisposedException">This control has retired.</exception>
    public async Task ReplaceAsync(Func<CancellationToken, Task<PreparedMediaInput>> prepare,
        CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(prepare);
        if (_localization is null)
        {
            throw new InvalidOperationException("Initialize the dialogue preview before preparing audio.");
        }

        var binding = ++_binding;
        Visibility = Visibility.Visible;
        Playback.Visibility = Visibility.Visible;
        try
        {
            await _media.ReplaceAsync(prepare, false, cancellationToken);
        }
        catch (Exception error)
        {
            if (!_disposed && binding == _binding && !cancellationToken.IsCancellationRequested)
            {
                SetStatus(DocumentText.Raw(error.Message));
            }

            throw;
        }
    }

    /// <summary>Synchronously hides old captions and playback, then drains native input retirement.</summary>
    /// <returns>The native release operation, or the existing shutdown if the control has retired.</returns>
    /// <exception cref="InvalidOperationException">The method runs off the owning dispatcher.</exception>
    public ValueTask ClearAsync()
    {
        VerifyAccess();
        if (_disposed)
        {
            return _shutdown is null ? ValueTask.CompletedTask : new ValueTask(_shutdown);
        }

        ++_binding;
        Playback.Visibility = Visibility.Collapsed;
        Visibility = Visibility.Collapsed;
        if (_localization is not null)
        {
            _localization.SetRaw(_status, TextBlock.TextProperty, "");
        }
        else
        {
            _status.Text = "";
        }

        _path.Text = "";
        return _media.ClearAsync();
    }

    /// <summary>Attempts each subscription, native input and presentation cleanup before reporting combined failures.</summary>
    /// <param name="completion">The already published shutdown marker for this composite.</param>
    /// <returns>Completion after all owned cleanup attempts; failures are placed on the marker.</returns>
    private async Task DisposeCoreAsync(TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        _media.Failed -= OnMediaFailed;
        try
        {
            if (_localization is not null)
            {
                _localization.SetRaw(_heading, TextBlock.TextProperty, _heading.Text);
                _localization.SetRaw(_status, TextBlock.TextProperty, _status.Text);
            }
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        _localization = null;
        try
        {
            await _media.DisposeAsync();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        try
        {
            Playback.Dispose();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        if (failures.Count > 0)
        {
            completion.TrySetException(new AggregateException("Dialogue preview teardown failed.", failures));
        }
        else
        {
            completion.TrySetResult();
        }
    }

    /// <summary>Shows a current native player's failure without changing its resolved path.</summary>
    /// <param name="sender">The shared session that filters obsolete player notifications.</param>
    /// <param name="message">The native failure or shared localized fallback.</param>
    private void OnMediaFailed(object? sender, string message)
    {
        if (!_disposed)
        {
            SetStatus(DocumentText.Raw(message));
        }
    }

    /// <summary>Rejects off-thread access before mutating native controls or playback owners.</summary>
    /// <exception cref="InvalidOperationException">The caller is not on the owning dispatcher.</exception>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("The dialogue preview must be used on its owning dispatcher.");
        }
    }
}
