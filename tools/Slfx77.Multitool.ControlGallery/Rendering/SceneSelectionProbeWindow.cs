using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Workflows;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks actual native scene selection, framing and source retirement through the shared presenter.</summary>
/// <remarks>The launcher must retain a process deadline if native shutdown cannot drain.</remarks>
internal sealed class SceneSelectionProbeWindow : Window, IAsyncDisposable
{
    private const string EmptySceneFailure = "The selected scene has no finite native framing bounds.";
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private static readonly string[] RemainingGaps = ["Actual AWE scene-selector interaction",
        "Rendered pixels and game-scene parity", "Native resource-adoption failure injection"];
    private readonly string _reportPath;
    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(16), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly NativeScenePreview _preview = new() { AutomationPrefix = "SceneSelectionProbe" };
    private readonly DisplayLanguage _language = new(GalleryStrings.Create);
    private readonly LocalizationController _localization;
    private readonly BrowserSession _browser = new();
    private readonly Direct3D12Graphics _graphics = new();
    private readonly NativeScenePresenter _presenter;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];
    private readonly List<string> _expectedDiagnostics = [];
    private Task? _run;
    private TaskCompletionSource? _holdEntered;
    private TaskCompletionSource? _holdRelease;
    private CancellationToken _heldToken;
    private bool _holdNext;
    private int _preparations;
    private int _completedHolds;
    private (float Aspect, double Width, double Height) _framedViewport;
    private bool _completed;
    private bool _released;
    private bool _graphicsReleased;

    /// <summary>Reserves one new JSON report and mounts the same native presenter composition used by consumers.</summary>
    /// <param name="reportPath">A fresh report path whose parent directory already exists.</param>
    internal SceneSelectionProbeWindow(string reportPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        using (File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _localization = new LocalizationController(_language);
        var services = new WindowWorkflowServices(this, _localization, _ => { }, (_, _) => { }, OnWorkflowFailure);
        _presenter = new NativeScenePresenter(_preview, _graphics, services);
        _root.Content = _preview;
        Content = _root;
        Title = "Native scene selection probe";
        AppWindow.Resize(new SizeInt32(1200, 820));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once after real mount and requests ordinary pre-close retirement when observations finish.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The actual Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Exercises scene changes through the actual native selector and waits for acknowledged frames.</summary>
    /// <returns>Completion of the bounded observations, with disposal checks left to the window lifetime.</returns>
    private async Task RunAsync()
    {
        try
        {
            var selectionMessage = FindSelectionMessage();
            var original = CreateDocument("first");
            await _browser.ReplaceAsync(new FolderAssetSource(Path.GetTempPath()), _shutdown.Token);
            var firstSource = _browser.Current!;
            await ShowAsync(original);
            await WaitForPresentedAsync(original, 1);
            await CheckRevealFramingAsync(original);
            var initial = _preview.View.Snapshot;
            var initialCamera = _presenter.CaptureCameraState()!.Camera;
            Check("nonzero-default-and-capture-identity", _preview.SceneSelector.SelectedIndex == 1 &&
                _preview.SceneSelector.Items.Count == 3 && original.Scenes[0].Name == original.Scenes[1].Name &&
                _preview.View.CaptureState().SceneIndex == 1);

            _preview.SceneSelector.SelectedIndex = 0;
            await WaitForPresentedAsync(original, 0);
            var alternate = _preview.View.Snapshot;
            var alternateCamera = _presenter.CaptureCameraState()!.Camera;
            Check("duplicate-name-selection-reframes-requested-roots", alternate.RequestIdentity != initial.RequestIdentity &&
                alternateCamera.Pivot.X == -4 && initialCamera.Pivot.X == 4 &&
                _preview.View.CaptureState().SceneIndex == 0 && original.DefaultSceneIndex == 1);

            _preview.SceneSelector.SelectedIndex = 2;
            await WaitForAsync(() => _preview.SceneSelector.IsEnabled && _preview.SceneSelector.SelectedIndex == 0 &&
                selectionMessage.Visibility == Visibility.Visible &&
                selectionMessage.Text.Contains(EmptySceneFailure, StringComparison.Ordinal), "Visible empty-scene failure");
            await WaitForPresentedAsync(original, 0);
            Check("empty-alternate-retains-presented-scene", _preview.View.Snapshot.RequestIdentity == alternate.RequestIdentity &&
                _preview.View.CaptureState().SceneIndex == 0 && _expectedDiagnostics.Count == 1);

            var chosenItem = _preview.SceneSelector.SelectedItem;
            var preparationCount = _preparations;
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            await WaitForPresentedAsync(original, 0);
            Check("language-retains-selection-request-and-camera", ReferenceEquals(chosenItem, _preview.SceneSelector.SelectedItem) &&
                _preview.View.Snapshot.RequestIdentity == alternate.RequestIdentity && _preparations == preparationCount &&
                _presenter.CaptureCameraState()!.Camera.Pivot == alternateCamera.Pivot);

            HoldNextPreparation();
            _preview.SceneSelector.SelectedIndex = 1;
            await WaitForAsync(() => _holdEntered!.Task.IsCompleted, "Held alternate-scene preparation");
            await _browser.ReplaceAsync(new FolderAssetSource(Path.GetTempPath()), _shutdown.Token);
            var replacement = CreateDocument("replacement");
            await ShowAsync(replacement);
            var canceledByReplacement = _heldToken.IsCancellationRequested;
            _holdRelease!.TrySetResult();
            await WaitForAsync(() => _completedHolds == 1, "Retired alternate callback completion");
            await WaitForPresentedAsync(replacement, 1);
            Check("source-replacement-cancels-held-work-without-stale-adoption", canceledByReplacement &&
                firstSource.CancellationToken.IsCancellationRequested && _browser.Current!.Generation != firstSource.Generation &&
                _preview.View.CaptureState().SceneIndex == 1);

            HoldNextPreparation();
            _preview.SceneSelector.SelectedIndex = 0;
            await WaitForAsync(() => _holdEntered!.Task.IsCompleted, "Held preparation before window shutdown");
            _completed = true;
        }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Adopts a source through the real native presenter and existing browser snapshot.</summary>
    /// <param name="document">The exact immutable fixture document to retain through rendering.</param>
    /// <returns>Completion of native adoption, independently of final frame acknowledgement.</returns>
    private async Task ShowAsync(ModelDocument document)
    {
        if (!await _presenter.TryShowAsync(_ => Task.FromResult<NativeScenePresentation?>(Prepare(document, document.DefaultSceneIndex)),
                _browser.Current, cancellationToken: _shutdown.Token))
            throw new InvalidOperationException("The real native presenter rejected the fixture source.");
    }

    /// <summary>Resizes a cleared composition through normal layout before revealing the retained native viewport.</summary>
    /// <param name="document">The same owned fixture to present after both a reveal and a visible replacement.</param>
    /// <returns>Completion after both requests frame the measured viewport and present an acknowledged frame.</returns>
    private async Task CheckRevealFramingAsync(ModelDocument document)
    {
        var wideWidth = _preview.View.ActualWidth;
        var narrowWidth = wideWidth / 2;
        await _presenter.ClearAsync();
        var resized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> layoutUpdated = (_, _) =>
        {
            if (_preview.IsLoaded && Math.Abs(_preview.ActualWidth - narrowWidth) < 1 &&
                _preview.View.Visibility == Visibility.Collapsed)
            {
                resized.TrySetResult();
            }
        };
        _preview.LayoutUpdated += layoutUpdated;
        try
        {
            _preview.Width = narrowWidth;
            await resized.Task.WaitAsync(_shutdown.Token);
        }
        finally
        {
            _preview.LayoutUpdated -= layoutUpdated;
        }

        await ShowAsync(document);
        await WaitForPresentedAsync(document, 1);
        Check("reveal-after-collapsed-parent-resize-frames-current-layout", narrowWidth > 0 &&
            Math.Abs(_framedViewport.Width - narrowWidth) < 1 && _framedViewport.Height > 0 &&
            Math.Abs(_framedViewport.Aspect - _framedViewport.Width / _framedViewport.Height) < 0.0001);

        var revealedRequest = _preview.View.Snapshot.RequestIdentity;
        await ShowAsync(document);
        await WaitForPresentedAsync(document, 1);
        Check("already-visible-same-size-replacement-completes", _preview.View.Snapshot.RequestIdentity != revealedRequest &&
            Math.Abs(_framedViewport.Width - narrowWidth) < 1 && _framedViewport.Height > 0);
    }

    /// <summary>Defers admission and framing to the actual renderer sample without replacing the source document.</summary>
    /// <param name="document">The retained complete source.</param>
    /// <param name="sceneIndex">Its requested original scene ordinal.</param>
    /// <returns>One scene-specific presentation with the same source callback and identity.</returns>
    private NativeScenePresentation Prepare(ModelDocument document, int sceneIndex)
    {
        return new NativeScenePresentation(document, document, Frame, sceneIndex)
        {
            PrepareSceneAsync = (index, token) => PrepareAlternateAsync(document, index, token),
            CreateCaptureCommand = state => "fixture-scene=" + state.SceneIndex
        };
    }

    /// <summary>Holds only an explicitly armed callback, retaining the real cancellation token until its completion.</summary>
    /// <param name="document">The exact document captured before any source replacement.</param>
    /// <param name="sceneIndex">The native selector's original ordinal.</param>
    /// <param name="token">The actual shared scene-selection lifetime.</param>
    /// <returns>The admitted selected roots, or cancellation after a held stale callback is released.</returns>
    private async Task<NativeScenePresentation> PrepareAlternateAsync(ModelDocument document, int sceneIndex, CancellationToken token)
    {
        _preparations++;
        if (_holdNext)
        {
            _holdNext = false;
            _heldToken = token;
            var release = _holdRelease!.Task;
            _holdEntered!.TrySetResult();
            try { await release; token.ThrowIfCancellationRequested(); }
            finally { _completedHolds++; }
        }
        token.ThrowIfCancellationRequested();
        return Prepare(document, sceneIndex);
    }

    /// <summary>Arms one small managed admission latch without altering production scheduling or cancellation.</summary>
    private void HoldNextPreparation()
    {
        _holdEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _holdRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _holdNext = true;
    }

    /// <summary>Finds the real shared diagnostic text by its public automation identity after native mount.</summary>
    /// <returns>The retained text control that displays alternate-scene admission failure.</returns>
    private TextBlock FindSelectionMessage()
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(_preview);
        while (pending.TryPop(out var current))
        {
            if (current is TextBlock text && AutomationProperties.GetAutomationId(text) == "SceneSelectionProbe.SceneSelectionMessage")
                return text;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
                pending.Push(VisualTreeHelper.GetChild(current, index));
        }
        throw new InvalidOperationException("The native scene-selection diagnostic control is absent.");
    }

    /// <summary>Waits for exact source roots to produce a current acknowledged native frame and capturable state.</summary>
    /// <param name="document">The required document reference.</param>
    /// <param name="sceneIndex">The exact requested scene ordinal.</param>
    /// <returns>Completion only when native presentation and selector binding agree.</returns>
    private Task WaitForPresentedAsync(ModelDocument document, int sceneIndex) => WaitForAsync(() =>
        _preview.View.Snapshot is { State: NativeSceneViewState.Presented, CanCapture: true, IsSourceCurrent: true } state &&
        ReferenceEquals(state.Document, document) && state.SceneIndex == sceneIndex &&
        _preview.SceneSelector.SelectedIndex == sceneIndex && _preview.SceneSelector.IsEnabled, "Presented requested scene " + sceneIndex);

    /// <summary>Observes native state with bounded waits while preserving the exact failed condition.</summary>
    /// <param name="ready">A read-only condition on the owning dispatcher.</param>
    /// <param name="description">The condition recorded on timeout.</param>
    /// <returns>Completion when the condition holds.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (_failures.Count != 0) throw new InvalidOperationException(_failures[^1]);
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException(description + "; native state=" + _preview.View.Snapshot.State);
            await Task.Delay(20, _shutdown.Token);
        }
    }

    /// <summary>Creates two distinct triangle placements and one empty scene with duplicate labels and a nonzero default.</summary>
    /// <param name="identity">The source identity retained in each replacement document.</param>
    /// <returns>Small owned geometry requiring no corpus, image or filesystem input.</returns>
    private static ModelDocument CreateDocument(string identity)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("scene-selection-probe", "duplicate",
            [new SceneDefinition("duplicate", [0]), new SceneDefinition("duplicate", [1]), new SceneDefinition("empty", [])],
            [new SceneNode("duplicate", Matrix4x4.CreateTranslation(-4, 0, 0), meshIndex: 0),
             new SceneNode("duplicate", Matrix4x4.CreateTranslation(4, 0, 0), meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], materialIndex: 0)])],
            [new SceneMaterial("unlit", Vector4.One, doubleSided: true)], defaultSceneIndex: 1, sourceIdentity: identity);
    }

    /// <summary>Frames the measured roots using shared camera mathematics and finite navigation limits.</summary>
    /// <param name="bounds">Only the selected scene's measured geometry.</param>
    /// <param name="aspect">The real native viewport aspect.</param>
    /// <returns>An orbit camera whose pivot proves the selected roots were framed.</returns>
    private CameraNavigationState Frame(Bounds3 bounds, float aspect)
    {
        _framedViewport = (aspect, _preview.View.ActualWidth, _preview.View.ActualHeight);
        var camera = CameraFraming.Perspective(bounds, Vector3.UnitZ, Vector3.UnitY, MathF.PI / 3, aspect, minimumRadius: 0.01);
        return new CameraNavigationState(camera.Pose.Position, bounds.Center, Vector3.UnitY, camera.Lens,
            new CameraNavigationLimits(0.01, 1000, 0.01f, 1000));
    }

    /// <summary>Separates deliberate empty-scene admission failure from unexpected production diagnostics.</summary>
    /// <param name="workflow">The existing diagnostic source identifier.</param>
    /// <param name="failure">The exact producer or native failure.</param>
    private void OnWorkflowFailure(string workflow, Exception failure)
    {
        if (failure is NotSupportedException && failure.Message == EmptySceneFailure) _expectedDiagnostics.Add(failure.Message);
        else ReportFailure(new InvalidOperationException(workflow, failure));
    }

    /// <summary>Records one observed invariant alongside its actual native request and scene index.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        var state = _preview.View.Snapshot;
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed, ["requestIdentity"] = state.RequestIdentity,
            ["sceneIndex"] = state.SceneIndex, ["state"] = state.State.ToString(), ["framingAspect"] = _framedViewport.Aspect,
            ["framingWidth"] = _framedViewport.Width, ["framingHeight"] = _framedViewport.Height });
        if (!passed) throw new InvalidOperationException("Native scene-selection probe failed: " + name);
    }

    /// <summary>Retains actual observation or retirement failures without treating cancellation as successful coverage.</summary>
    /// <param name="failure">The original unexpected failure.</param>
    private void ReportFailure(Exception failure) => _failures.Add(failure.ToString());

    /// <summary>Cancels held preparation and drains the presenter before retiring the browser, localization and graphics owner.</summary>
    /// <returns>Complete mounted native retirement, without substituting a timeout for successful cleanup.</returns>
    private async Task ReleaseOwnersAsync()
    {
        var disposal = _presenter.DisposeAsync().AsTask();
        var cancellationObserved = _heldToken.IsCancellationRequested;
        _shutdown.Cancel();
        _holdRelease?.TrySetResult();
        if (_run is not null) await _run;
        await disposal;
        try
        {
            if (_completed) Check("window-disposal-cancels-and-drains-held-preparation", cancellationObserved && _completedHolds == 2);
            Check("native-leases-retire-before-graphics", _preview.View.Snapshot.State == NativeSceneViewState.Disposed && _graphics.LeaseCount == 0);
        }
        catch (Exception failure) { ReportFailure(failure); }
        await _browser.DisposeAsync();
        _graphics.Dispose();
        _graphicsReleased = true;
        _localization.Dispose();
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes the final actual window-closure and cleanup result into the reserved JSON report.</summary>
    /// <param name="sender">The closed native window.</param>
    /// <param name="args">Its real Closed notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        File.WriteAllText(_reportPath, JsonSerializer.Serialize(new
        {
            probe = "native-scene-selection", completed = _completed, released = _released,
            graphicsReleased = _graphicsReleased, windowClosed = true,
            passed = _completed && _released && _failures.Count == 0,
            checks = _checks, preparations = _preparations, completedHolds = _completedHolds,
            expectedDiagnostics = _expectedDiagnostics, failures = _failures,
            remainingGaps = RemainingGaps
        }, ReportOptions));
    }

    /// <summary>Uses the same idempotent production window lifetime for explicit application retirement.</summary>
    /// <returns>The complete mounted cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
