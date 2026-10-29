using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks the shared dialogue surface through real native playback and counted prepared-file ownership.</summary>
/// <remarks>The launcher must enforce a process deadline if native shutdown cannot drain.</remarks>
internal sealed class NativeDialogueProbeWindow : Window, IAsyncDisposable
{
    private const string Prefix = "Probe.Dialogue";
    private const string FirstPath = "dialogue/source {0}/first.wav";
    private const string CurrentPath = "dialogue/source {1}/current.wav";
    private const string ExpectedFailure = "Deliberate stale dialogue preparation failure.";
    private static readonly DocumentText Heading = DocumentText.Resource("Gallery.Waveform");
    private static readonly DocumentText Status = DocumentText.Resource("Gallery.AudioGroups.RowSummary",
        DocumentText.Raw("00:30"), DocumentText.Resource("Gallery.Waveform.Signal"));
    private readonly string _receipt;
    private readonly NativeDialoguePreview _control = new();
    private readonly StructuredDetailsView _details = new() { Height = 620 };
    private readonly InspectionDomain _domain = new(new object(), 0, new object(), new object(), new object(), 2);
    private readonly List<InspectionTarget> _navigation = [];
    private readonly Dictionary<object, int> _visualIdentities = new(ReferenceEqualityComparer.Instance);
    private readonly DisplayLanguage _language = new(GalleryStrings.Create, language: "en-US");
    private readonly LocalizationController _localization;
    private readonly TextBlock _borrowedTarget = new();
    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(24), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly List<TrackedInput> _inputs = [];
    private readonly List<PreparationGate> _gates = [];
    private readonly List<string> _failures = [];
    private readonly WindowLifetime _lifetime;
    private Task? _run;
    private int _checks;
    private bool _completed;
    private bool _released;
    private bool _closing;

    /// <summary>Reserves new JSON-lines evidence and mounts the production control with a borrowed display owner.</summary>
    /// <param name="receipt">A new output path in an existing directory.</param>
    internal NativeDialogueProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _localization = new(_language);
        _localization.Bind(_borrowedTarget, TextBlock.TextProperty, "Gallery.Title");
        _control.Initialize(_localization, Heading, Prefix);
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(_borrowedTarget);
        // Match AWE's initially collapsed dialogue inside its retained workflow StackPanel.
        var workflow = new StackPanel();
        workflow.Children.Add(_control);
        _details.WorkflowContent = workflow;
        _details.SetDocument(CreateDocument(_domain, 0, false), _navigation.Add, _shutdown.Token);
        panel.Children.Add(_details);
        _root.Content = panel;
        Content = _root;
        Title = "Native dialogue ownership probe";
        AppWindow.Resize(new SizeInt32(800, 740));
        _lifetime = new(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
        Record("started", true, new
        {
            processId = Environment.ProcessId,
            galleryAssembly = AssemblyIdentity(typeof(NativeDialogueProbeWindow)),
            sharedAssembly = AssemblyIdentity(typeof(NativeDialoguePreview)),
            nativeOwnerAssembly = AssemblyIdentity(typeof(NativeMediaSession)),
            nativePlayerAssembly = AssemblyIdentity(typeof(MediaPlayer))
        });
    }

    /// <summary>Starts once after native mounting and requests normal coordinated closure after the observations finish.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The real Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Exercises native display, retained workflow mounting, localization, preparation and retirement invariants.</summary>
    /// <returns>Completion of the bounded probe observations.</returns>
    private async Task RunAsync()
    {
        try
        {
            // Row selection reveals the production workflow only after its initially hidden host has mounted.
            _control.ShowStatus(Status, FirstPath);
            _root.UpdateLayout();
            await WaitForAsync(() => _control.IsLoaded, "The production details workflow mounts");
            var status = Find<TextBlock>("AudioStatus");
            var heading = Find<TextBlock>("Heading");
            var path = Find<TextBlock>("AudioPath");
            var playback = Find<NativeMediaPreview>("Playback");
            Check("mounted-layout-selectable-path-and-identities", _control.IsLoaded && _control.XamlRoot is not null
                && AutomationProperties.GetAutomationId(_control) == Prefix
                && status.IsLoaded && path.IsLoaded && status.ActualWidth > 0 && status.ActualHeight > 0
                && heading.ActualHeight > 0 && Top(heading) < Top(status) && Top(status) < Top(path)
                && path.ActualWidth > 0 && path.ActualHeight > 0 && !status.IsTextSelectionEnabled
                && path.IsTextSelectionEnabled && status.Text == Status.Resolve(_language)
                && heading.Text == Heading.Resolve(_language) && path.Text == FirstPath
                && ReferenceEquals(playback, _control.Playback));
            Check("audio-defaults", playback.IsAudioOnly && playback.ShowAudioWaveform
                && playback.Volume == 0.8 && playback.NativeElement.AutoPlay == false && _control.Player is null);

            var first = NewInput();
            await _control.ReplaceAsync(first.PrepareAsync, _shutdown.Token);
            Record("prepared-tone-native-template-before-readiness", true, ObserveStockTemplate(playback));
            await WaitForAsync(IsOpenWithWaveform, "Prepared tone opens with its final real waveform");
            _root.UpdateLayout();
            var retainedPlayer = _control.Player!;
            Check("prepared-tone-is-native-paused", retainedPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && retainedPlayer.PlaybackSession.Position == TimeSpan.Zero && retainedPlayer.Volume == 0.8
                && playback.Visibility == Visibility.Visible && playback.ActualHeight > 0
                && Top(path) + path.ActualHeight <= Top(playback)
                && playback.AudioWaveform.Visibility == Visibility.Visible && first.DisposeCalls == 0);
            CheckWaveformSeekFallback(playback, retainedPlayer);

            RecordRowPhase("before-departure-remount");
            await CheckDepartureAndRemountAsync(retainedPlayer);
            RecordRowPhase("after-departure-remount");

            retainedPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(2);
            await WaitForAsync(() => Math.Abs((retainedPlayer.PlaybackSession.Position - TimeSpan.FromSeconds(2)).TotalMilliseconds) <= 100,
                "Native paused seek");
            playback.Volume = 0.37;
            var retainedPosition = retainedPlayer.PlaybackSession.Position;
            var retainedEnvelope = playback.AudioWaveform.Envelope;
            var retainedElement = playback.NativeElement;
            var retainedTransport = playback.TransportControls;
            await CheckMetadataMountAsync(retainedPlayer);
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            Check("localized-document-retains-playback", status.Text == Status.Resolve(_language)
                && heading.Text == Heading.Resolve(_language) && status.Text.Contains('[')
                && path.Text == FirstPath && ReferenceEquals(retainedPlayer, _control.Player)
                && ReferenceEquals(status, Find<TextBlock>("AudioStatus"))
                && ReferenceEquals(path, Find<TextBlock>("AudioPath"))
                && ReferenceEquals(retainedEnvelope, playback.AudioWaveform.Envelope)
                && ReferenceEquals(retainedElement, playback.NativeElement)
                && ReferenceEquals(retainedTransport, playback.TransportControls)
                && retainedPlayer.PlaybackSession.Position == retainedPosition && retainedPlayer.Volume == 0.37
                && retainedPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused);

            const string rawStatus = "Raw dialogue {0}\nsecond line";
            _control.SetStatus(DocumentText.Raw(rawStatus));
            _language.SetLanguage("en-US");
            Check("raw-status-retains-playback", status.Text == rawStatus && heading.Text == Heading.Resolve(_language)
                && path.Text == FirstPath && ReferenceEquals(retainedPlayer, _control.Player)
                && retainedPlayer.PlaybackSession.Position == retainedPosition && retainedPlayer.Volume == 0.37);

            var staleInput = NewInput();
            var replacementGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held old row"), FirstPath);
            var staleReplacement = _control.ReplaceAsync(token => PrepareHeldAsync(staleInput, replacementGate, token), _shutdown.Token);
            await replacementGate.Entered.Task.WaitAsync(_shutdown.Token);
            _control.ShowStatus(DocumentText.Raw("Current row"), CurrentPath);
            var currentInput = NewInput();
            await _control.ReplaceAsync(currentInput.PrepareAsync, _shutdown.Token);
            await WaitForAsync(IsOpenWithWaveform, "New row opens while its predecessor is held");
            var currentPlayer = _control.Player;
            replacementGate.Release.TrySetResult();
            await staleReplacement;
            Check("held-replacement-retires-once", replacementGate.Cancellation.IsCancellationRequested
                && first.DisposeCalls == 1 && staleInput.DisposeCalls == 1 && currentInput.DisposeCalls == 0
                && !File.Exists(staleInput.FilePath) && ReferenceEquals(currentPlayer, _control.Player)
                && status.Text == "Current row" && path.Text == CurrentPath && playback.Visibility == Visibility.Visible);

            var activeClear = _control.ClearAsync();
            var activeClearedSynchronously = IsCleared(status, path);
            await activeClear;
            var clearInput = NewInput();
            var clearGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held clear row"), FirstPath);
            var pendingClear = _control.ReplaceAsync(token => PrepareHeldAsync(clearInput, clearGate, token), _shutdown.Token);
            await clearGate.Entered.Task.WaitAsync(_shutdown.Token);
            var clear = _control.ClearAsync();
            Check("clear-synchronously-hides-and-clears", activeClearedSynchronously && IsCleared(status, path)
                && clearGate.Cancellation.IsCancellationRequested && currentInput.DisposeCalls == 1);
            clearGate.Release.TrySetResult();
            await clear;
            await pendingClear;
            Check("held-clear-cannot-resurrect", IsCleared(status, path) && clearInput.DisposeCalls == 1
                && !File.Exists(clearInput.FilePath));
            await CheckDocumentRetirementAsync();

            var failureGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Failing old row"), FirstPath);
            var staleFailure = _control.ReplaceAsync(token => PrepareFailureAsync(failureGate, token), _shutdown.Token);
            await failureGate.Entered.Task.WaitAsync(_shutdown.Token);
            _control.ShowStatus(DocumentText.Raw("Successful new row"), CurrentPath);
            var finalInput = NewInput();
            await _control.ReplaceAsync(finalInput.PrepareAsync, _shutdown.Token);
            await WaitForAsync(IsOpenWithWaveform, "Successful row opens before a stale failure");
            currentPlayer = _control.Player;
            failureGate.Release.TrySetResult();
            await staleFailure;
            Check("stale-failure-cannot-clobber-current-row", failureGate.Cancellation.IsCancellationRequested
                && ReferenceEquals(currentPlayer, _control.Player) && status.Text == "Successful new row"
                && path.Text == CurrentPath && finalInput.DisposeCalls == 0);

            var disposeInput = NewInput();
            var disposeGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held shutdown row"), FirstPath);
            var pendingDispose = _control.ReplaceAsync(token => PrepareHeldAsync(disposeInput, disposeGate, token), _shutdown.Token);
            await disposeGate.Entered.Task.WaitAsync(_shutdown.Token);
            var disposal = _control.DisposeAsync().AsTask();
            Check("dispose-detaches-before-held-preparation-drains", _control.Player is null
                && disposeGate.Cancellation.IsCancellationRequested && !disposal.IsCompleted && finalInput.DisposeCalls == 1);
            disposeGate.Release.TrySetResult();
            await pendingDispose;
            await disposal;
            await _control.DisposeAsync();
            Check("every-owned-input-retires-exactly-once", _inputs.Count == 6 && _inputs.All(input =>
                input.PrepareCalls == 1 && input.DisposeCalls == 1 && !File.Exists(input.FilePath)) && _control.Player is null);

            var retiredStatus = status.Text;
            var retiredHeading = heading.Text;
            var retiredPath = path.Text;
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            var afterRetirement = new TextBlock();
            _localization.Bind(afterRetirement, TextBlock.TextProperty, "Gallery.Waveform");
            Check("borrowed-localization-survives-disposal", _borrowedTarget.Text == _language.GetString("Gallery.Title")
                && afterRetirement.Text == Heading.Resolve(_language) && status.Text == retiredStatus
                && heading.Text == retiredHeading && path.Text == retiredPath && _control.Player is null);
            _completed = true;
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Builds one exact occurrence with metadata on both sides of the mounted native workflow.</summary>
    /// <param name="domain">The source/catalog identity used for every target.</param>
    /// <param name="occurrence">The represented occurrence, distinct from its outgoing link.</param>
    /// <param name="evidence">Whether asynchronously resolved facts and a section have arrived.</param>
    /// <param name="linkLabel">Distinct display evidence when the source or represented target changes.</param>
    /// <returns>A bounded copied document whose evidence changes the workflow's ordinal.</returns>
    private static StructuredDocument CreateDocument(InspectionDomain domain, int occurrence, bool evidence,
        string linkLabel = "Probe link") => new(
        domain, DocumentText.Raw("Dialogue line"), new InspectionTarget(domain, occurrence),
        facts: evidence
            ? [new(DocumentText.Raw("Bytes"), DocumentText.Raw("48")),
                new(DocumentText.Raw("Status"), DocumentText.Raw("Matched")),
                new(DocumentText.Raw("Candidates"), DocumentText.Raw("1"))]
            : [new(DocumentText.Raw("Bytes"), DocumentText.Raw("48"))],
        links: [new(DocumentText.Raw(linkLabel), new InspectionTarget(domain, 1 - occurrence))],
        sections: evidence
            ? [new(DocumentText.Raw("Resolved evidence"),
                [new(DocumentText.Raw("Source"), DocumentText.Raw(FirstPath))])]
            : []);

    /// <summary>Requires same-occurrence metadata changes to preserve the actual mounted native workflow and clock.</summary>
    /// <param name="player">The already prepared paused player; no new media owner is created.</param>
    /// <returns>Completion after paused insertion and playing removal have settled through native layout.</returns>
    /// <remarks>The preceding probe observed the outer dialogue's IsLoaded already false before the update,
    /// despite identical visual ancestry/XamlRoot and loaded native children before and after it. Preserve that
    /// diagnostic value; prove retention through exact visual ownership and the functioning native children instead.
    /// Probe four then observed a late Loaded notification with no Unloaded event or ownership/functional change;
    /// Loaded remains diagnostic while every Unloaded notification still fails retention.</remarks>
    private async Task CheckMetadataMountAsync(MediaPlayer player)
    {
        var playback = _control.Playback;
        Record("metadata-native-template-before-caption-readiness", true, ObserveStockTemplate(playback));
        await WaitForAsync(() => FindElement<TextBlock>(playback,
            item => AutomationProperties.GetAutomationId(item) == "Playback.ElapsedAndDuration") is { IsLoaded: true },
            "Stock transport caption mounts before metadata changes");
        var transport = playback.TransportControls;
        var element = playback.NativeElement;
        var envelope = playback.AudioWaveform.Envelope;
        var position = player.PlaybackSession.Position;
        FrameworkElement[] observed = [_control, playback, element, transport];
        var parents = observed.Select(CaptureParents).ToArray();
        var roots = observed.Select(item => item.XamlRoot).ToArray();
        var outerLoadedBefore = _control.IsLoaded;
        var loads = 0;
        var unloads = 0;
        List<object> mountEvents = [];
        RoutedEventHandler onLoad = (sender, args) => { loads++; CaptureMountEvent("Loaded", sender, args); };
        RoutedEventHandler onUnload = (sender, args) => { unloads++; CaptureMountEvent("Unloaded", sender, args); };
        foreach (var item in observed) { item.Loaded += onLoad; item.Unloaded += onUnload; }
        try
        {
            Record("metadata-native-mount-retention-policy", true, new
            {
                requireZeroUnloaded = true, loadedNotificationsAreDiagnostic = true,
                reason = "Probe four observed a late Loaded notification completing the outer flag while the entire visual ancestry, XamlRoot, owners and native presentation remained unchanged."
            });
            Record("metadata-native-mount-before-insertion", SameMount() && NativeChildrenLoaded(), ObserveMount());
            var insertedDocument = CreateDocument(_domain, 0, true);
            RecordRowPhase("before-insertion", insertedDocument);
            _details.SetDocument(insertedDocument, true, _navigation.Add, _shutdown.Token);
            RecordRowPhase("after-insertion-before-layout", insertedDocument);
            _root.UpdateLayout();
            await Task.Delay(100, _shutdown.Token);
            RecordRowPhase("after-insertion-existing-delay", insertedDocument);
            var insertedMetadata = ObserveCurrentMetadataRows("insertion");
            Check("same-target-evidence-insertion-retains-paused-native-mount", IsRetained()
                && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && player.PlaybackSession.Position == position
                && insertedMetadata.StatusPresent && insertedMetadata.SectionPresent);

            player.Play();
            await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing
                && player.PlaybackSession.Position > position, "Native playback advances before metadata removal");
            var playingPosition = player.PlaybackSession.Position;
            Record("metadata-native-mount-before-removal", SameMount() && NativeChildrenLoaded(), ObserveMount());
            var removedDocument = CreateDocument(_domain, 0, false);
            RecordRowPhase("before-removal", removedDocument);
            _details.SetDocument(removedDocument, true, _navigation.Add, _shutdown.Token);
            RecordRowPhase("after-removal-before-layout", removedDocument);
            _root.UpdateLayout();
            await Task.Delay(100, _shutdown.Token);
            RecordRowPhase("after-removal-existing-delay", removedDocument);
            await WaitForAsync(() => player.PlaybackSession.Position > playingPosition,
                "Native clock continues after metadata removal");
            var removedMetadata = ObserveCurrentMetadataRows("removal");
            Check("same-target-evidence-removal-retains-playing-native-mount", IsRetained()
                && player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing
                && player.PlaybackSession.Position > playingPosition
                && !removedMetadata.StatusPresent && !removedMetadata.SectionPresent);
        }
        finally
        {
            player.Pause();
            player.PlaybackSession.Position = position;
            foreach (var item in observed) { item.Loaded -= onLoad; item.Unloaded -= onUnload; }
        }
        await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
            && player.PlaybackSession.Position == position, "Restore the paused native position for existing checks");

        // Requires unchanged visual ownership, live native controls and clock owners without any Unloaded event.
        // A late Loaded notification is recorded but does not establish detachment or replacement.
        // Returns true only when the actual native presentation remains intact.
        // <summary>Checks unchanged visual ownership, loaded native controls and retained player, transport and waveform identities, then records the observation.</summary>
        bool IsRetained()
        {
            var caption = FindElement<TextBlock>(playback,
                item => AutomationProperties.GetAutomationId(item) == "Playback.ElapsedAndDuration");
            var retained = unloads == 0 && SameMount() && NativeChildrenLoaded()
                && playback.IsPresentationActive && element.AreTransportControlsEnabled
                && ReferenceEquals(player, _control.Player) && ReferenceEquals(element, playback.NativeElement)
                && ReferenceEquals(transport, playback.TransportControls)
                && ReferenceEquals(envelope, playback.AudioWaveform.Envelope)
                && caption is { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 };
            Record("metadata-native-mount-observation", retained, ObserveMount());
            return retained;
        }

        // Reports the outer flag separately from the strict native-child and reference-identity gates.
        // Returns the before/after observation, including the previously false outer IsLoaded value.
        // <summary>Captures current mount events, native identities, geometry and playback state without treating the outer loaded flag as proof of retention.</summary>
        object ObserveMount()
        {
            var caption = FindElement<TextBlock>(playback,
                item => AutomationProperties.GetAutomationId(item) == "Playback.ElapsedAndDuration");
            var currentEnvelope = playback.AudioWaveform.Envelope;
            return new
            {
                loads, unloads, zeroMountEvents = loads == 0 && unloads == 0, zeroUnloadedEvents = unloads == 0,
                mountEvents = mountEvents.ToArray(), mountEventsTruncated = loads + unloads > mountEvents.Count,
                loaded = observed.Select(item => item.IsLoaded).ToArray(),
                outerLoadedBefore, outerLoadedNow = _control.IsLoaded,
                sameVisualOwnership = SameMount(), nativeChildrenLoaded = NativeChildrenLoaded(),
                playback.IsPresentationActive, element.AreTransportControlsEnabled,
                samePlayer = ReferenceEquals(player, _control.Player),
                sameElement = ReferenceEquals(element, playback.NativeElement),
                sameTransport = ReferenceEquals(transport, playback.TransportControls),
                sameEnvelope = ReferenceEquals(envelope, currentEnvelope),
                baselineEnvelopeFinal = envelope?.IsFinal, currentEnvelopeFinal = currentEnvelope?.IsFinal,
                baselineEnvelopeFrames = envelope?.ProcessedFrames, currentEnvelopeFrames = currentEnvelope?.ProcessedFrames,
                baselineEnvelopeBins = envelope?.BinCount, currentEnvelopeBins = currentEnvelope?.BinCount,
                captionPresent = caption is not null, captionLoaded = caption?.IsLoaded,
                captionWidth = caption?.ActualWidth, captionHeight = caption?.ActualHeight, captionText = caption?.Text,
                playerState = player.PlaybackSession.PlaybackState.ToString(),
                positionTicks = player.PlaybackSession.Position.Ticks,
                visualAncestry = observed.Select(VisualAncestry).ToArray(),
                stockTemplate = ObserveStockTemplate(playback)
            };
        }

        // Records a bounded event history with the observed owner index and exact sender/original-source relationship.
        // <summary>Appends at most sixteen mount-event observations, retaining sender and original-source identity.</summary>
        void CaptureMountEvent(string kind, object sender, RoutedEventArgs args)
        {
            if (mountEvents.Count == 16) return;
            mountEvents.Add(new
            {
                kind, sender = DescribeSource(sender), originalSource = DescribeSource(args.OriginalSource),
                sameSource = ReferenceEquals(sender, args.OriginalSource)
            });
        }

        // Identifies public event sources without serializing their native object graphs.
        // <summary>Describes the source type, observed owner index and public element identity without serializing its native graph.</summary>
        object DescribeSource(object? source) => new
        {
            type = source?.GetType().Name,
            observedIndex = Array.FindIndex(observed, item => ReferenceEquals(item, source)),
            name = (source as FrameworkElement)?.Name,
            automationId = source is DependencyObject dependency ? AutomationProperties.GetAutomationId(dependency) : null
        };

        // Checks the real preview, media element and stock transport loaded flags.
        // Returns true only when all three native children remain loaded.
        // <summary>Requires the actual preview, media element and transport controls all to remain loaded.</summary>
        bool NativeChildrenLoaded() => playback.IsLoaded && element.IsLoaded && transport.IsLoaded;

        // Compares every visual ancestor by reference and retains a nonnull shared XamlRoot.
        // Returns false on detachment, reparenting, root replacement or an initially detached workflow.
        // <summary>Requires the same nonnull shared root and exact ancestor references, rejecting detachment or reparenting.</summary>
        bool SameMount()
        {
            for (var index = 0; index < observed.Length; index++)
            {
                if (roots[index] is null || !ReferenceEquals(roots[index], _details.XamlRoot)
                    || !ReferenceEquals(roots[index], observed[index].XamlRoot) || parents[index].Length < 2) return false;
                var current = CaptureParents(observed[index]);
                if (current.Length != parents[index].Length) return false;
                for (var ancestor = 0; ancestor < current.Length; ancestor++)
                    if (!ReferenceEquals(current[ancestor], parents[index][ancestor])) return false;
            }
            return true;
        }

        // Captures the actual bounded parent chain, including the retained element itself.
        // element: one native workflow element whose reference identity is preserved.
        // Returns every ancestor through the visual root; an excessive chain fails instead of comparing a prefix.
        // <summary>Captures the element and its visual ancestors by reference, failing instead of truncating a chain longer than thirty-two objects.</summary>
        static DependencyObject[] CaptureParents(FrameworkElement element)
        {
            List<DependencyObject> chain = [];
            for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            {
                if (chain.Count == 32) throw new InvalidOperationException("Native workflow ancestry exceeds the probe bound.");
                chain.Add(current);
            }
            return chain.ToArray();
        }
    }

    /// <summary>Marks exact probe boundaries and observes bounded current row/item ownership without changing layout.</summary>
    /// <param name="phase">The existing operation boundary; no additional wait or restoration is introduced.</param>
    /// <param name="document">The exact document proposed or just published at this boundary.</param>
    /// <remarks>Visits at most 1024 visuals, 16 rows and 32 ancestors per row; diagnostic hashes do not prove equality.</remarks>
    private void RecordRowPhase(string phase, StructuredDocument? document = null)
    {
        List<object> rows = [];
        var visited = 0;
        var pending = new Stack<DependencyObject>();
        pending.Push(_details);
        while (pending.Count > 0 && visited < 1024 && rows.Count < 16)
        {
            var node = pending.Pop();
            visited++;
            if (node is StructuredDetailsRowView row)
            {
                ListViewItem? container = null;
                ListView? list = null;
                DependencyObject? ancestor = row;
                for (var depth = 0; ancestor is not null && depth < 32; depth++)
                {
                    container ??= ancestor as ListViewItem;
                    if (ancestor is ListView owner) { list = owner; break; }
                    ancestor = VisualTreeHelper.GetParent(ancestor);
                }
                var index = container is null || list is null ? -1 : list.IndexFromContainer(container);
                var item = container is null || list is null ? null : list.ItemFromContainer(container);
                rows.Add(new
                {
                    rowHash = RuntimeHash(row), row.IsLoaded, automationId = AutomationProperties.GetAutomationId(row),
                    parentHash = RuntimeHash(VisualTreeHelper.GetParent(row)), contextHash = RuntimeHash(row.DataContext),
                    containerHash = RuntimeHash(container), itemHash = RuntimeHash(item), index,
                    currentContainer = list is not null && index >= 0 && index < list.Items.Count
                        && ReferenceEquals(list.ContainerFromIndex(index), container),
                    currentItem = list is not null && index >= 0 && index < list.Items.Count
                        && ReferenceEquals(item, list.Items[index]),
                    currentRowContext = item is not null && ReferenceEquals(row.DataContext, item)
                });
            }
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        var workflow = _details.WorkflowContent;
        Record("row-lifecycle-phase", true, new
        {
            phase, documentHash = RuntimeHash(document), visited, truncated = pending.Count > 0, rows,
            workflowHash = RuntimeHash(workflow),
            workflowParentHash = RuntimeHash(workflow is null ? null : VisualTreeHelper.GetParent(workflow)),
            dialogueParentHash = RuntimeHash(VisualTreeHelper.GetParent(_control)),
            dialogueLoaded = _control.IsLoaded, playbackLoaded = _control.Playback.IsLoaded
        });
        if (Environment.GetEnvironmentVariable("MULTITOOL_STRUCTURED_ROW_TRACE") == "1")
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"STRUCTURED_ROW_PHASE phase={phase} documentHash={RuntimeHash(document)}"));
    }

    /// <summary>Correlates borrowed objects with the opt-in row trace without accessing private state.</summary>
    /// <param name="value">The observed object, or null.</param>
    /// <returns>Zero for null; otherwise a runtime hash used only as a diagnostic label.</returns>
    private static int RuntimeHash(object? value) => value is null ? 0 : RuntimeHelpers.GetHashCode(value);

    /// <summary>Checks metadata only in the current list's admitted, visibly parented native row containers.</summary>
    /// <param name="stage">The metadata mutation whose complete bounded observation is being recorded.</param>
    /// <returns>Whether each exact authored label is present in the current native presentation.</returns>
    /// <remarks>A visual descendant alone may be hidden or recycled. This records such matches without assuming
    /// that pooling caused the earlier probe failure, which did not capture container admission.</remarks>
    private (bool StatusPresent, bool SectionPresent) ObserveCurrentMetadataRows(string stage)
    {
        var list = FindElement<ListView>(_details,
            item => AutomationProperties.GetAutomationId(item) == "StructuredDetails.List")
            ?? throw new InvalidOperationException("The production details list is absent.");
        var statusPresent = false;
        var sectionPresent = false;
        var visited = 0;
        List<object> matches = [];
        var pending = new Stack<DependencyObject>();
        pending.Push(_details);
        while (pending.TryPop(out var node))
        {
            if (++visited > 1024) throw new InvalidOperationException("Metadata visual scan exceeds the probe bound.");
            if (node is TextBlock text && text.Text is "Status: Matched" or "Resolved evidence")
            {
                if (matches.Count == 32) throw new InvalidOperationException("Metadata text matches exceed the probe bound.");
                ListViewItem? container = null;
                StructuredDetailsRowView? rowView = null;
                var visibleAncestry = true;
                var containsList = false;
                List<object> ancestry = [];
                for (DependencyObject? current = text; current is not null; current = VisualTreeHelper.GetParent(current))
                {
                    if (ancestry.Count == 32) throw new InvalidOperationException("Metadata ancestry exceeds the probe bound.");
                    container ??= current as ListViewItem;
                    rowView ??= current as StructuredDetailsRowView;
                    containsList |= ReferenceEquals(current, list);
                    if (current is UIElement visual)
                        visibleAncestry &= visual.Visibility == Visibility.Visible && visual.Opacity > 0;
                    ancestry.Add(new
                    {
                        type = current.GetType().Name, automationId = AutomationProperties.GetAutomationId(current),
                        loaded = (current as FrameworkElement)?.IsLoaded,
                        visibility = (current as UIElement)?.Visibility.ToString(), opacity = (current as UIElement)?.Opacity
                    });
                }
                var index = container is null ? -1 : list.IndexFromContainer(container);
                var currentContainer = index >= 0 && index < list.Items.Count
                    && ReferenceEquals(list.ContainerFromIndex(index), container);
                var containerItem = container is null ? null : list.ItemFromContainer(container);
                var currentItem = currentContainer && ReferenceEquals(containerItem, list.Items[index]);
                var currentRowContext = rowView is not null && containerItem is not null
                    && ReferenceEquals(rowView.DataContext, containerItem);
                var currentOwner = container is not null
                    && ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(container), list);
                var sameRoot = text.XamlRoot is not null && ReferenceEquals(text.XamlRoot, list.XamlRoot);
                var admitted = currentContainer && currentItem && currentRowContext && currentOwner && containsList
                    && sameRoot && visibleAncestry && text.IsLoaded;
                if (admitted && text.Text == "Status: Matched") statusPresent = true;
                if (admitted && text.Text == "Resolved evidence") sectionPresent = true;
                matches.Add(new
                {
                    text = text.Text, automationId = AutomationProperties.GetAutomationId(text), text.IsLoaded,
                    text.ActualWidth, text.ActualHeight, containerIndex = index,
                    containerId = container is null ? null : AutomationProperties.GetAutomationId(container),
                    currentContainer, currentItem, currentRowContext, currentOwner, containsList, sameRoot,
                    visibleAncestry, admitted, ancestry
                });
            }
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        Record("metadata-current-row-observation", true, new
        {
            stage, itemCount = list.Items.Count, visited, matchCount = matches.Count,
            statusPresent, sectionPresent, matches
        });
        return (statusPresent, sectionPresent);
    }

    /// <summary>Records public stock-template layout and visual states without changing presentation or playback.</summary>
    /// <param name="playback">The mounted production preview whose native descendants are inspected.</param>
    /// <returns>Named native parts, their measured layout and the stock transport's current state groups.</returns>
    private static object ObserveStockTemplate(NativeMediaPreview playback)
    {
        var transportRoot = FindElement<FrameworkElement>(playback.TransportControls, item => item.Name == "RootGrid");
        return new
        {
            playerState = playback.NativeElement.MediaPlayer?.PlaybackSession.PlaybackState.ToString(),
            positionTicks = playback.NativeElement.MediaPlayer?.PlaybackSession.Position.Ticks,
            playback.IsPresentationActive, playback.NativeElement.AreTransportControlsEnabled,
            parts = new[]
            {
                ObservePart("ControlPanelGrid"), ObservePart("ControlPanel_ControlPanelVisibilityStates_Border"),
                ObservePart("MediaControlsCommandBar"), ObservePart("ProgressSlider"),
                ObservePart("TransportControlsPresenter"), ObservePart("RootGrid", playback.TransportControls)
            },
            visualStates = transportRoot is null ? null : VisualStateManager.GetVisualStateGroups(transportRoot)
                .Select(group => new { group.Name, currentState = group.CurrentState?.Name }).ToArray()
        };

        // Reads only public visual-tree properties; missing parts remain explicit instead of fabricating geometry.
        // <summary>Reports a named public visual part and its geometry, clipping and availability without fabricating missing template parts.</summary>
        object ObservePart(string name, FrameworkElement? scope = null)
        {
            var item = FindElement<FrameworkElement>(scope ?? playback.NativeElement, candidate => candidate.Name == name);
            var rectangleClip = item?.Clip as RectangleGeometry;
            return new
            {
                name, present = item is not null, type = item?.GetType().Name,
                automationId = item is null ? null : AutomationProperties.GetAutomationId(item),
                loaded = item?.IsLoaded, visibility = item?.Visibility.ToString(), opacity = item?.Opacity,
                width = item?.ActualWidth, height = item?.ActualHeight,
                clipType = item?.Clip?.GetType().Name,
                clipX = rectangleClip?.Rect.X, clipY = rectangleClip?.Rect.Y,
                clipWidth = rectangleClip?.Rect.Width, clipHeight = rectangleClip?.Rect.Height
            };
        }
    }

    /// <summary>Replaces visible native link authorization on target/source changes and removes it on explicit clear.</summary>
    /// <returns>Completion after the original document is restored for the existing preparation/ownership checks.</returns>
    private async Task CheckDocumentRetirementAsync()
    {
        LinkPeer("Probe link").Invoke();
        await WaitForAsync(() => _navigation.Count == 1, "Current native reference invokes its admitted target");
        if (!_navigation[0].Equals(new InspectionTarget(_domain, 1)))
            throw new InvalidOperationException("Native reference selected the wrong original occurrence.");
        _details.SetDocument(CreateDocument(_domain, 1, false, "Target replacement link"), true, _navigation.Add, _shutdown.Token);
        _root.UpdateLayout();
        await WaitForAsync(() => Link("Target replacement link") is { IsLoaded: true }, "Replacement target link mounts");
        LinkPeer("Target replacement link").Invoke();
        await WaitForAsync(() => _navigation.Count == 2, "Replacement target link invokes");
        Check("different-target-retires-native-reference", Link("Probe link") is null
            && _navigation[1].Equals(new InspectionTarget(_domain, 0)));
        var replacement = new InspectionDomain(new object(), 0, new object(), new object(), new object(), 2);
        _details.SetDocument(CreateDocument(replacement, 1, false, "Source replacement link"), true, _navigation.Add, _shutdown.Token);
        _root.UpdateLayout();
        await WaitForAsync(() => Link("Source replacement link") is { IsLoaded: true }, "Replacement source link mounts");
        LinkPeer("Source replacement link").Invoke();
        await WaitForAsync(() => _navigation.Count == 3, "Replacement source link invokes");
        Check("different-source-retires-native-reference", Link("Target replacement link") is null
            && _navigation[2].Equals(new InspectionTarget(replacement, 0)));
        _details.Clear();
        _root.UpdateLayout();
        await Task.Delay(75, _shutdown.Token);
        Check("cleared-document-retires-native-reference", Link("Source replacement link") is null
            && FindElement<HyperlinkButton>(_details, IsCurrentLink) is null && _navigation.Count == 3);
        _details.SetDocument(CreateDocument(_domain, 0, false), _navigation.Add, _shutdown.Token);
        _control.ShowStatus(Status, FirstPath);
        _root.UpdateLayout();
        await WaitForAsync(() => _control.XamlRoot is not null && ReferenceEquals(_control.XamlRoot, _details.XamlRoot)
            && VisualTreeHelper.GetParent(_control) is not null
            && FindElement<NativeDialoguePreview>(_details, item => ReferenceEquals(item, _control)) is not null,
            "Workflow rejoins its actual details parent/root after deliberate retirement");

        // Finds the currently realized reference by its distinct authored display label.
        // label: the exact label for this document generation.
        // Returns the current native link, or null when that presentation has retired.
        // <summary>Finds the currently realized reference by its exact display label and current list-item ownership.</summary>
        HyperlinkButton? Link(string label) => FindElement<HyperlinkButton>(_details,
            item => AutomationProperties.GetName(item) == label && IsCurrentLink(item));

        // Admits the actual visible reference row rather than a pooled template retaining an old label.
        // button: a native HyperlinkButton found in the bounded probe's details subtree.
        // Returns true only for the current list item and its exact template data context, within 32 ancestors.
        // <summary>Admits a visible reference only when its root, realized container, data context and list item still belong to the current details presentation.</summary>
        bool IsCurrentLink(HyperlinkButton button)
        {
            if (button.XamlRoot is null || !ReferenceEquals(button.XamlRoot, _details.XamlRoot)) return false;
            StructuredDetailsRowView? row = null;
            ListViewItem? container = null;
            ListView? list = null;
            var containsDetails = false;
            DependencyObject? current = button;
            for (var depth = 0; current is not null && depth < 32; depth++)
            {
                if (current is FrameworkElement { IsLoaded: false } ||
                    current is UIElement visual && (visual.Visibility != Visibility.Visible || visual.Opacity <= 0))
                    return false;
                row ??= current as StructuredDetailsRowView;
                container ??= current as ListViewItem;
                list ??= current as ListView;
                containsDetails |= ReferenceEquals(current, _details);
                current = VisualTreeHelper.GetParent(current);
            }
            if (current is not null || !containsDetails || row is null || container is null || list is null ||
                !ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(container), list)) return false;
            var index = list.IndexFromContainer(container);
            if (index < 0 || index >= list.Items.Count || !ReferenceEquals(list.ContainerFromIndex(index), container))
                return false;
            var item = list.ItemFromContainer(container);
            return item is not null && ReferenceEquals(item, list.Items[index]) && ReferenceEquals(row.DataContext, item);
        }

        // Uses the real native Invoke provider for the currently admitted reference.
        // label: the exact current link label.
        // Returns the provider belonging to the realized native HyperlinkButton.
        // <summary>Updates layout and returns the native Invoke provider for the currently admitted reference, failing when the link or provider is absent.</summary>
        IInvokeProvider LinkPeer(string label)
        {
            _root.UpdateLayout();
            var button = Link(label)
                ?? throw new InvalidOperationException("Expected the realized native reference.");
            return new HyperlinkButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke) as IInvokeProvider
                ?? throw new InvalidOperationException("Native reference has no Invoke provider.");
        }
    }

    /// <summary>Records bounded real visual-parent chains with collision-free process-local reference identities.</summary>
    /// <param name="element">One of the four retained native workflow elements.</param>
    /// <returns>Public loaded/visibility/automation metadata; no native addresses or private template fields.</returns>
    private object VisualAncestry(FrameworkElement element)
    {
        List<object> ancestors = [];
        DependencyObject? current = element;
        while (current is not null && ancestors.Count < 32)
        {
            var parent = VisualTreeHelper.GetParent(current);
            var xamlRoot = (current as FrameworkElement)?.XamlRoot;
            ancestors.Add(new
            {
                identity = Identity(current), parentIdentity = parent is null ? (int?)null : Identity(parent),
                xamlRootIdentity = xamlRoot is null ? (int?)null : Identity(xamlRoot),
                type = current.GetType().Name, automationId = AutomationProperties.GetAutomationId(current),
                name = (current as FrameworkElement)?.Name, loaded = (current as FrameworkElement)?.IsLoaded,
                visibility = (current as UIElement)?.Visibility.ToString()
            });
            current = parent;
        }
        return new { ancestors, truncated = current is not null };

        // Assigns a stable process-local ID by exact reference identity, without exposing native addresses.
        // value: an observed visual object or XamlRoot.
        // Returns the same collision-free ID on subsequent observations of that object.
        // <summary>Assigns a stable process-local integer by exact reference identity without exposing native addresses.</summary>
        int Identity(object value)
        {
            if (!_visualIdentities.TryGetValue(value, out var identity))
            {
                identity = _visualIdentities.Count + 1;
                _visualIdentities.Add(value, identity);
            }
            return identity;
        }
    }

    /// <summary>Allocates one counted file owner using the gallery's existing PCM fixture.</summary>
    /// <returns>The owner whose preparation and native-session retirement are recorded.</returns>
    private TrackedInput NewInput()
    {
        var input = new TrackedInput();
        _inputs.Add(input);
        return input;
    }

    /// <summary>Retains a controlled preparation gate so window shutdown can always release it.</summary>
    /// <returns>A gate with asynchronous continuations on its entered and release notifications.</returns>
    private PreparationGate NewGate()
    {
        var gate = new PreparationGate();
        _gates.Add(gate);
        return gate;
    }

    /// <summary>Returns a real prepared input after its source was invalidated, deliberately ignoring factory cancellation.</summary>
    /// <param name="input">The exact counted file owner transferred by this factory.</param>
    /// <param name="gate">Controls the adversarial late completion.</param>
    /// <param name="cancellationToken">The actual native session's cancellation token, retained for observation.</param>
    /// <returns>The independently owned prepared input.</returns>
    private static async Task<PreparedMediaInput> PrepareHeldAsync(TrackedInput input, PreparationGate gate,
        CancellationToken cancellationToken)
    {
        gate.Cancellation = cancellationToken;
        var prepared = await input.PrepareAsync(CancellationToken.None);
        gate.Entered.TrySetResult();
        await gate.Release.Task;
        return prepared;
    }

    /// <summary>Throws a controlled old factory failure only after a later row can become current.</summary>
    /// <param name="gate">The entered and release notifications for this preparation.</param>
    /// <param name="cancellationToken">The native session's cancellation token observed after replacement.</param>
    /// <returns>A task faulted with the deliberate stale failure.</returns>
    private static async Task<PreparedMediaInput> PrepareFailureAsync(PreparationGate gate, CancellationToken cancellationToken)
    {
        gate.Cancellation = cancellationToken;
        gate.Entered.TrySetResult();
        await gate.Release.Task;
        throw new InvalidOperationException(ExpectedFailure);
    }

    /// <summary>Checks real playing departures before restoration, preserving the prepared native player.</summary>
    /// <param name="player">The current prepared player retained across both presentation changes.</param>
    /// <returns>Completion after detachment, ancestor collapse, and hidden reparenting pause and reset playback.</returns>
    private async Task CheckDepartureAndRemountAsync(MediaPlayer player)
    {
        var playback = _control.Playback;
        var element = playback.NativeElement;
        var transport = playback.TransportControls;
        var content = _root.Content;
        var visibility = _details.Visibility;
        var hiddenHost = new Grid { Visibility = Visibility.Collapsed };
        try
        {
            player.PlaybackSession.Position = TimeSpan.FromSeconds(2);
            player.Play();
            await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing
                && player.PlaybackSession.Position >= TimeSpan.FromSeconds(2), "Native playback starts before detachment");
            _root.Content = null;
            _root.UpdateLayout();
            await Task.Yield();
            await WaitForAsync(() => !_control.IsLoaded && !playback.IsLoaded && !playback.IsPresentationActive
                && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && player.PlaybackSession.Position == TimeSpan.Zero, "Detached playback pauses and resets before reattachment");
            Record("playing-departure-detached-before-restore", true, new
            {
                playback.IsLoaded, playback.IsPresentationActive, player.PlaybackSession.PlaybackState,
                positionTicks = player.PlaybackSession.Position.Ticks, samePlayer = ReferenceEquals(player, _control.Player)
            });

            _root.Content = content;
            _root.UpdateLayout();
            await WaitForAsync(() => _control.IsLoaded && playback.IsLoaded && playback.IsPresentationActive
                && element.AreTransportControlsEnabled && ReferenceEquals(player, _control.Player)
                && IsOpenWithWaveform() && player.PlaybackSession.Position == TimeSpan.Zero,
                "The same paused player remounts with enabled controls");

            player.PlaybackSession.Position = TimeSpan.FromSeconds(2);
            player.Play();
            await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing
                && player.PlaybackSession.Position >= TimeSpan.FromSeconds(2), "Native playback starts before ancestor collapse");
            _details.Visibility = Visibility.Collapsed;
            _root.UpdateLayout();
            await WaitForAsync(() => _control.IsLoaded && playback.IsLoaded && !playback.IsPresentationActive
                && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && player.PlaybackSession.Position == TimeSpan.Zero, "Loaded hidden playback pauses and resets before restoration");
            Record("playing-departure-collapsed-before-restore", true, new
            {
                playback.IsLoaded, playback.IsPresentationActive, player.PlaybackSession.PlaybackState,
                positionTicks = player.PlaybackSession.Position.Ticks, ancestorVisibility = _details.Visibility
            });

            _details.Visibility = visibility;
            _root.UpdateLayout();
            await WaitForAsync(() => playback.IsPresentationActive && element.AreTransportControlsEnabled
                && IsOpenWithWaveform(), "Collapsed playback restores its enabled controls without autoplay");
            player.PlaybackSession.Position = TimeSpan.FromSeconds(2);
            player.Play();
            await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing
                && player.PlaybackSession.Position >= TimeSpan.FromSeconds(2), "Native playback starts before hidden reparenting");
            // Reparent in one dispatch and require stop/reset while hidden, regardless of SDK mount-event ordering.
            _root.Content = null;
            hiddenHost.Children.Add((UIElement)content);
            _root.Content = hiddenHost;
            _root.UpdateLayout();
            await Task.Yield();
            Record("hidden-remount-current-tree", true, new
            {
                ownerIsLoaded = _control.IsLoaded, playback.IsLoaded, playback.IsPresentationActive,
                player.PlaybackSession.PlaybackState, positionTicks = player.PlaybackSession.Position.Ticks
            });
            await WaitForAsync(() => ReferenceEquals(hiddenHost, _root.Content)
                && hiddenHost.Visibility == Visibility.Collapsed && !playback.IsPresentationActive
                && ReferenceEquals(player, _control.Player)
                && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && player.PlaybackSession.Position == TimeSpan.Zero, "Hidden reparenting pauses and resets before restoration");
            Record("playing-departure-hidden-remount-before-restore", true, new
            {
                ownerIsLoaded = _control.IsLoaded, playback.IsLoaded, playback.IsPresentationActive,
                player.PlaybackSession.PlaybackState, positionTicks = player.PlaybackSession.Position.Ticks,
                ancestorVisibility = hiddenHost.Visibility, samePlayer = ReferenceEquals(player, _control.Player),
                loadedRemountBranchQualification = "not-established"
            });

            _root.Content = null;
            hiddenHost.Children.Clear();
            _root.Content = content;
            _root.UpdateLayout();
            await WaitForAsync(() => _control.IsLoaded && playback.IsLoaded && playback.IsPresentationActive
                && element.AreTransportControlsEnabled && ReferenceEquals(player, _control.Player)
                && IsOpenWithWaveform() && player.PlaybackSession.Position == TimeSpan.Zero,
                "Hidden remount restores the same paused player with enabled controls");
            Check("playing-departures-reset-before-remount", ReferenceEquals(player, _control.Player)
                && ReferenceEquals(element, playback.NativeElement) && ReferenceEquals(transport, playback.TransportControls)
                && playback.IsLoaded && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && player.PlaybackSession.Position == TimeSpan.Zero);
        }
        finally
        {
            hiddenHost.Children.Clear();
            _root.Content = content;
            _details.Visibility = visibility;
            _root.UpdateLayout();
        }
    }

    /// <summary>Reads real native metadata and the envelope produced by the existing gallery PCM decoder.</summary>
    /// <returns>True only after the current native player and its final immutable waveform snapshot are ready.</returns>
    private bool IsOpenWithWaveform() => _control.Player is { } player && player.PlaybackSession.CanSeek
        && player.PlaybackSession.NaturalDuration == TimeSpan.FromSeconds(30)
        && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
        && _control.Playback.AudioWaveform.Envelope is { IsFinal: true, BinCount: > 0 };

    /// <summary>Exercises seek-overlay availability on the real paused session without replacing its source or clock.</summary>
    /// <param name="playback">The mounted production dialogue preview with its completed waveform.</param>
    /// <param name="player">The retained native player whose duration and seek capability are already established.</param>
    private void CheckWaveformSeekFallback(NativeMediaPreview playback, MediaPlayer player)
    {
        var waveform = playback.AudioWaveform;
        var envelope = waveform.Envelope!;
        var slider = FindElement<Slider>(waveform, element =>
            AutomationProperties.GetAutomationId(element) == "Playback.Waveform.Position")
            ?? throw new InvalidOperationException("Missing waveform seek overlay.");
        var position = player.PlaybackSession.Position;
        var changes = 0;
        EventHandler changed = (_, _) => changes++;
        // <summary>Requires an available, visible and enabled waveform overlay with the stock transport seek bar hidden.</summary>
        bool OnlyOverlay() => waveform.IsSeekOverlayAvailable && slider.Visibility == Visibility.Visible &&
                              slider.IsEnabled && !playback.TransportControls.IsSeekBarVisible;
        // <summary>Requires the unavailable overlay to be hidden and disabled while the stock transport seek bar is visible.</summary>
        bool OnlyNative() => !waveform.IsSeekOverlayAvailable && slider.Visibility == Visibility.Collapsed &&
                             !slider.IsEnabled && playback.TransportControls.IsSeekBarVisible;
        waveform.SeekOverlayAvailabilityChanged += changed;
        try
        {
            Check("waveform-ready-replaces-native-seek", OnlyOverlay());
            var progressive = new AudioWaveformEnvelope(envelope.SampleRate, envelope.Channels,
                envelope.TotalFrames, 1, 1, false, 0, 0, new AudioWaveformPeak[envelope.Channels]);
            waveform.SetEnvelope(progressive);
            Check("progressive-waveform-retains-single-seek", OnlyOverlay() && changes == 0);
            waveform.SetFailure("Deliberate optional waveform failure after a valid envelope.");
            Check("waveform-failure-restores-native-seek", OnlyNative() &&
                ReferenceEquals(progressive, waveform.Envelope) && changes == 1);
            waveform.SetFailure("Deliberate repeated optional waveform failure.");
            Check("waveform-unchanged-capability-does-not-notify", OnlyNative() && changes == 1);
            waveform.SetEnvelope(envelope);
            Check("waveform-recovery-replaces-native-seek", OnlyOverlay() && changes == 2);

            waveform.SetEnvelope(new AudioWaveformEnvelope(envelope.SampleRate, envelope.Channels,
                0, 0, 1, true, 0, 0, []));
            Check("empty-waveform-keeps-native-seek", OnlyNative());
            waveform.SetAvailable(false);
            waveform.SetEnvelope(envelope);
            Check("unavailable-waveform-keeps-native-seek", OnlyNative());
            waveform.SetAvailable(true);
            Check("available-waveform-restores-overlay", OnlyOverlay());

            playback.ShowAudioWaveform = false;
            Check("hidden-waveform-restores-native-seek", playback.TransportControls.IsSeekBarVisible &&
                waveform.Visibility == Visibility.Collapsed);
            playback.ShowAudioWaveform = true;
            playback.IsAudioOnly = false;
            Check("video-presentation-restores-native-seek", playback.TransportControls.IsSeekBarVisible &&
                waveform.Visibility == Visibility.Collapsed);
            playback.IsAudioOnly = true;
            Check("audio-presentation-restores-waveform-seek", OnlyOverlay());

            waveform.SetSession(null);
            Check("detached-waveform-restores-native-seek", OnlyNative() && waveform.Envelope is null);
            waveform.SetSession(player.PlaybackSession);
            waveform.SetAvailable(true);
            Check("pending-waveform-keeps-native-seek", OnlyNative() && waveform.Envelope is null);
            waveform.SetEnvelope(envelope);
            playback.ShowAudioWaveform = false;
            playback.TransportControls.IsSeekBarVisible = false;
            playback.ShowAudioWaveform = true;
            waveform.SetFailure("Deliberate failure with consumer-hidden native seek.");
            Check("waveform-fallback-preserves-consumer-hidden-seek", !waveform.IsSeekOverlayAvailable &&
                slider.Visibility == Visibility.Collapsed && !playback.TransportControls.IsSeekBarVisible);
        }
        finally
        {
            waveform.SeekOverlayAvailabilityChanged -= changed;
            playback.ShowAudioWaveform = false;
            playback.IsAudioOnly = true;
            playback.TransportControls.IsSeekBarVisible = true;
            waveform.SetSession(player.PlaybackSession);
            waveform.SetAvailable(true);
            waveform.SetEnvelope(envelope);
            playback.ShowAudioWaveform = true;
        }
        Check("seek-fallback-retains-native-session-and-clock", OnlyOverlay() &&
            ReferenceEquals(player, _control.Player) && ReferenceEquals(envelope, waveform.Envelope) &&
            player.PlaybackSession.Position == position &&
            player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused);
    }

    /// <summary>Checks immediate native detachment and caption retirement without waiting for layout or preparation.</summary>
    /// <param name="status">The retained native status target.</param>
    /// <param name="path">The retained native source-path target.</param>
    /// <returns>True when the previous row cannot remain presented.</returns>
    private bool IsCleared(TextBlock status, TextBlock path) => _control.Player is null
        && _control.Playback.Visibility == Visibility.Collapsed && status.Text.Length == 0 && path.Text.Length == 0;

    /// <summary>Reads a realized descendant's position in the actual dialogue layout.</summary>
    /// <param name="element">A mounted caption or the native playback control.</param>
    /// <returns>The top edge in dialogue-relative device-independent pixels.</returns>
    private double Top(UIElement element) => element.TransformToVisual(_control)
        .TransformPoint(new Windows.Foundation.Point(0, 0)).Y;

    /// <summary>Waits on actual native state, using a bounded event-loop poll without inventing playback time.</summary>
    /// <param name="ready">A read-only native-state predicate.</param>
    /// <param name="description">The requested condition recorded on timeout.</param>
    /// <returns>Completion when the real state satisfies the condition.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"{description}; state={_control.Player?.PlaybackSession.PlaybackState}, " +
                    $"duration={_control.Player?.PlaybackSession.NaturalDuration}, position={_control.Player?.PlaybackSession.Position}");
            await Task.Delay(25, _shutdown.Token);
        }
        _shutdown.Token.ThrowIfCancellationRequested();
    }

    /// <summary>Finds the production descendant through its public automation identity.</summary>
    /// <typeparam name="T">The expected native control type.</typeparam>
    /// <param name="suffix">One documented dialogue automation suffix.</param>
    /// <returns>The actual descendant in the mounted XAML tree.</returns>
    /// <exception cref="InvalidOperationException">The expected native descendant is absent.</exception>
    private T Find<T>(string suffix) where T : FrameworkElement
    {
        return FindElement<T>(_control, target => AutomationProperties.GetAutomationId(target) == Prefix + "." + suffix)
            ?? throw new InvalidOperationException("Missing native dialogue descendant: " + suffix);
    }

    /// <summary>Finds an actual mounted control without inspecting private template state.</summary>
    /// <typeparam name="T">The expected native type.</typeparam>
    /// <param name="root">The owned visual subtree.</param>
    /// <param name="matches">The public identity predicate.</param>
    /// <returns>The matching control, or null before it mounts.</returns>
    private static T? FindElement<T>(DependencyObject root, Func<T, bool> matches) where T : FrameworkElement
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (node is T target && matches(target)) return target;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        return null;
    }

    /// <summary>Records and enforces one focused observation with the real native position and owner counts.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">Whether the observed invariant holds.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed, new { positionTicks = _control.Player?.PlaybackSession.Position.Ticks,
            inputRetirements = _inputs.Select(input => input.DisposeCalls).ToArray() });
        if (!passed) throw new InvalidOperationException("Native dialogue probe failed: " + name);
    }

    /// <summary>Retains the exact unexpected failure and marks the process unsuccessful without bypassing cleanup.</summary>
    /// <param name="error">The observed assertion, native-state or cleanup failure.</param>
    private void ReportFailure(Exception error)
    {
        Environment.ExitCode = 1;
        _failures.Add(error.ToString());
        Record("failure", false, error.ToString());
    }

    /// <summary>Appends evidence to the receipt reserved for this run without replacing earlier check records.</summary>
    /// <param name="name">The check or lifecycle stage.</param>
    /// <param name="passed">The observed outcome.</param>
    /// <param name="detail">Optional bounded diagnostic or assembly evidence.</param>
    private void Record(string name, bool passed, object? detail = null) => File.AppendAllText(_receipt,
        JsonSerializer.Serialize(new { probe = "native-dialogue", name, passed, detail }) + Environment.NewLine);

    /// <summary>Identifies the actual loaded binary, including its module identity and physical location.</summary>
    /// <param name="type">A type used by the mounted native probe.</param>
    /// <returns>Assembly evidence for the receipt.</returns>
    private static object AssemblyIdentity(Type type) => new
    {
        name = type.Assembly.FullName, location = type.Assembly.Location,
        moduleVersionId = type.Assembly.ManifestModule.ModuleVersionId
    };

    /// <summary>Releases all held factories and drains the dialogue owner before disposing its borrowed localization service.</summary>
    /// <returns>Completion of native shutdown with every independent cleanup attempted.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _shutdown.Cancel();
        foreach (var gate in _gates) gate.Release.TrySetResult();
        if (_run is not null) await _run;
        List<Exception> errors = [];
        try { await _control.DisposeAsync(); }
        catch (Exception error) { errors.Add(error); }
        try { _details.Dispose(); }
        catch (Exception error) { errors.Add(error); }
        try { _localization.Dispose(); }
        catch (Exception error) { errors.Add(error); }
        try { _root.Content = null; }
        catch (Exception error) { errors.Add(error); }
        _shutdown.Dispose();
        _released = errors.Count == 0;
        if (!_completed) errors.Add(new InvalidOperationException("Native dialogue probe closed before all checks completed."));
        if (errors.Count > 0) throw new AggregateException(errors);
    }

    /// <summary>Records terminal success only after the actual native window closes following ownership drain.</summary>
    /// <param name="sender">The native probe window.</param>
    /// <param name="args">Its final close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        Record("completed", _completed && _released && _failures.Count == 0 && _checks == 33,
            new { checks = _checks, completed = _completed, released = _released, windowClosed = true, failures = _failures });
    }

    /// <summary>Uses the same idempotent production window lifetime for explicit application disposal.</summary>
    /// <returns>The coordinated native ownership drain.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();

    /// <summary>Controls only factory completion; playback and position remain exclusively native.</summary>
    private sealed class PreparationGate
    {
        /// <summary>Signals that the real input exists, or that the controlled failure factory has started.</summary>
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>Releases the late result or failure, including during normal window shutdown.</summary>
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>The real source token supplied by the shared native owner.</summary>
        internal CancellationToken Cancellation { get; set; }
    }

    /// <summary>Counts native prepared-input retirement while delegating exact file deletion to the existing gallery owner.</summary>
    private sealed class TrackedInput : IAsyncDisposable
    {
        private readonly WaveformGalleryFile _file;
        private int _disposeCalls;

        /// <summary>Allocates one unique fixture path without opening any application source.</summary>
        internal TrackedInput()
        {
            FilePath = Path.Combine(Path.GetTempPath(), "Multitool.NativeDialogueProbe." + Guid.NewGuid().ToString("N") + ".wav");
            _file = new(FilePath);
        }

        /// <summary>The exact generated path owned by the prepared native source.</summary>
        internal string FilePath { get; }
        /// <summary>The number of real factory invocations for this owner.</summary>
        internal int PrepareCalls { get; private set; }
        /// <summary>The number of retirement calls made by the production prepared-input owner.</summary>
        internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

        /// <summary>Exports the existing bounded gallery PCM source and transfers this counted file owner to native playback.</summary>
        /// <param name="cancellationToken">Cancels only actual file preparation before ownership transfer.</param>
        /// <returns>An input with the same independent waveform decoder as its generated native WAVE bytes.</returns>
        internal async Task<PreparedMediaInput> PrepareAsync(CancellationToken cancellationToken)
        {
            PrepareCalls++;
            PreparedMediaInput? prepared = null;
            try
            {
                await Task.Run(async () =>
                {
                    await using var source = new WaveformGallerySource(false, false, false);
                    await using var output = new FileStream(FilePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                        65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await WaveExporter.ExportAsync(source, output, cancellationToken).ConfigureAwait(false);
                }, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                prepared = PreparedMediaInput.FromFile(FilePath, this);
                return prepared.WithWaveformSource(_ => ValueTask.FromResult<IAudioSource>(new WaveformGallerySource(false, false, false)));
            }
            catch
            {
                if (prepared is not null) await prepared.DisposeAsync();
                else await DisposeAsync();
                throw;
            }
        }

        /// <summary>Counts every owner release so a repeated retirement cannot be hidden by the fixture itself.</summary>
        /// <returns>Completion of deletion of this owner's exact generated file.</returns>
        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _disposeCalls);
            return _file.DisposeAsync();
        }
    }
}
