using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Launches the development gallery using the same shared controls that applications reference.</summary>
public sealed partial class App : Application, IAsyncDisposable
{
    private Window? _window;
    private Task? _headlessRun;

    /// <summary>Reports terminal exceptions, optionally disables fail-fast, then loads shared resources.</summary>
    /// <remarks>Development diagnostics only. Both handlers observe without marking the exception handled
    /// and without intercepting termination, so the runtime's own failure path is unchanged.</remarks>
    public App()
    {
        UnhandledException += OnWinUiUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        // A WinUI fail-fast bypasses both handlers above, which is why their silence is itself evidence.
        // Setting MULTITOOL_GALLERY_FAILFAST_OFF converts those into ordinary managed exceptions so the
        // originating stack becomes observable. It changes platform error policy and is never used for
        // acceptance runs; the switch is read once here so no ordinary route is affected.
        if (IsEnabled("MULTITOOL_GALLERY_FAILFAST_OFF")) DebugSettings.FailFastOnErrors = false;
        InitializeComponent();
    }

    /// <summary>Reports whether a development switch is explicitly enabled.</summary>
    /// <param name="name">Environment variable naming one development-only behavior.</param>
    /// <returns>True only for the exact value "1".</returns>
    internal static bool IsEnabled(string name) =>
        string.Equals(Environment.GetEnvironmentVariable(name), "1", StringComparison.Ordinal);

    /// <summary>Writes the actual deferred WinUI exception without changing its handled state or termination.</summary>
    /// <param name="sender">The actual application reporting the exception.</param>
    /// <param name="args">Actual WinUI exception and platform diagnostic message.</param>
    private static void OnWinUiUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        try
        {
            var error = args.Exception;
            Console.Error.WriteLine($"WINUI_UNHANDLED HResult=0x{error.HResult:X8}");
            Console.Error.WriteLine(error.ToString());
            Console.Error.WriteLine("WinUI message: " + args.Message);
            Console.Error.Flush();
        }
        catch
        {
            // Only diagnostic failure is contained; the original exception remains unhandled.
        }
    }

    /// <summary>Writes a terminal managed exception if the runtime reports it, without intercepting termination.</summary>
    /// <param name="sender">Actual reporting application domain.</param>
    /// <param name="args">Actual exception object and runtime termination indication.</param>
    private static void OnDomainUnhandledException(object sender, System.UnhandledExceptionEventArgs args)
    {
        try
        {
            Console.Error.WriteLine($"APPDOMAIN_UNHANDLED IsTerminating={args.IsTerminating}");
            if (args.ExceptionObject is Exception error)
            {
                Console.Error.WriteLine($"HResult=0x{error.HResult:X8}");
                Console.Error.WriteLine(error.ToString());
            }
            else Console.Error.WriteLine("Non-Exception object: " + args.ExceptionObject);
            Console.Error.Flush();
        }
        catch
        {
            // Logging cannot replace the runtime's original failure or termination policy.
        }
    }

    /// <summary>Runs an explicit headless check or opens one gallery window using generated fixtures.</summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var arguments = Environment.GetCommandLineArgs();
            if (arguments.Length > 1 && arguments[1] == "--headless-gba-terrain")
            {
                if (arguments.Length != 4)
                {
                    Console.Error.WriteLine("Usage: --headless-gba-terrain <new-report.jsonl> <neversoft-gba-directory>");
                    Environment.ExitCode = 1;
                    Exit();
                    return;
                }
                _headlessRun = RunTerrainChecksAsync(arguments[2], arguments[3]);
                return;
            }
            if (arguments.Length > 1 && arguments[1] == "--headless-win2d-probe")
            {
                if (arguments.Length != 3)
                {
                    Console.Error.WriteLine("Usage: --headless-win2d-probe <new-report.jsonl>");
                    Environment.ExitCode = 1;
                    Exit();
                    return;
                }
                _headlessRun = RunHeadlessWin2DAsync(arguments[2]);
                return;
            }
            if (arguments.Length > 1 && arguments[1] is "--headless-media-admission" or "--headless-media-final-decline")
            {
                if (arguments.Length != 4)
                {
                    Console.Error.WriteLine("Usage: " + arguments[1] + " <new-report.json> <existing-fixture-directory>");
                    Environment.ExitCode = 1;
                    Exit();
                    return;
                }
                _headlessRun = RunHeadlessMediaAdmissionAsync(arguments[2], arguments[3], arguments[1]);
                return;
            }
            if (arguments.Length > 1 && arguments[1] == WorkspaceOptions.Command)
            {
                var options = WorkspaceOptions.Parse(arguments);
                SampleNames.Read(options.Site);
                var workspace = new WorkspaceWindow(options);
                _window = workspace;
                workspace.Open();
                return;
            }
            Window? worldViewerProbe = null;
            if (arguments.Length >= 3 && arguments[1] == "--world-viewer-probe" &&
                Worlds.WorldViewerProbeWindow.TryParseOptions(arguments, out var worldProbeRunAndClose,
                    out var worldProbeShapeList))
            {
                worldViewerProbe = new Worlds.WorldViewerProbeWindow(arguments[2], worldProbeRunAndClose,
                    worldProbeShapeList);
            }
            _window = arguments.Length == 3 && arguments[1] == "--native-dialogue-probe"
                ? new NativeDialogueProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--layer-selection-probe"
                ? new LayerSelectionProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--browser-type-filter-probe"
                ? new BrowserTypeFilterProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--thumbnail-check-probe"
                ? new ThumbnailCheckProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--thumbnail-cache-probe"
                ? new ThumbnailCacheProbeWindow(arguments[2])
                : arguments.Length is 3 or 4 && arguments[1] == "--decoded-media-probe"
                ? new DecodedMediaProbeWindow(arguments[2], arguments.Length == 4 ? arguments[3] : null)
                : arguments.Length is 5 or 6 && arguments[1] == "--media-track-selection-probe"
                ? new MediaTrackSelectionProbeWindow(arguments[2], arguments[3], arguments[4],
                    arguments.Length == 6 ? arguments[5] : null)
                : arguments.Length == 3 && arguments[1] == "--decoded-presentation-probe"
                ? new DecodedPresentationProbeWindow(arguments[2])
                : arguments.Length == 4 && arguments[1] == "--native-file-media-probe"
                ? new NativeFileMediaProbeWindow(arguments[2], arguments[3])
                : arguments.Length == 4 && arguments[1] == "--native-audio-artwork-probe"
                ? new NativeFileMediaProbeWindow(arguments[2], arguments[3], audioArtworkOnly: true)
                : arguments.Length == 3 && arguments[1] == "--typed-export-probe"
                ? new TypedExportProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--scene-inspection-gallery"
                ? new Rendering.SceneCameraGalleryWindow(arguments[2], inspection: true)
                : arguments.Length == 3 && arguments[1] == "--scene-camera-gallery"
                ? new Rendering.SceneCameraGalleryWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--scene-animation-gallery"
                ? new Rendering.SceneAnimationGalleryWindow(arguments[2])
                : arguments.Length is 4 or 5 && arguments[1] == "--native-scene-view-probe" &&
                    (arguments.Length == 4 || arguments[4] == "--run-and-close")
                ? new Rendering.SceneViewProbeWindow(arguments[2], arguments[3], arguments.Length == 5)
                : arguments.Length == 3 && arguments[1] == "--native-scene-selection-probe"
                ? new Rendering.SceneSelectionProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-picture-layout-probe"
                ? new Rendering.SceneSelectionProbeWindow(arguments[2], pictureLayoutOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-viewport-visibility-probe"
                ? new Rendering.NativeViewportLifecycleProbeWindow(arguments[2], visibilityOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-viewport-lifecycle-probe"
                ? new Rendering.NativeViewportLifecycleProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-atomic-probe"
                ? new Rendering.SceneAtomicProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-pipeline-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-transmission-probe"
                ? new Rendering.SceneTransmissionProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-multisample-probe"
                ? new Rendering.SceneMultisampleProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-recording-probe"
                ? new Rendering.Direct3D12RecordingProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-additive-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], additiveOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-uv-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], textureCoordinatesOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-mip-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], mipmapsOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-authored-mip-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], authoredMipmapsOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-png16-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], png16Only: true, autoRun: true)
                : arguments.Length == 3 && arguments[1] == "--scene-pipeline-ior"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], iorOnly: true, autoRun: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-specular-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], specularOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-emissive-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], emissiveOnly: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-derivative-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], derivativeOnly: true, autoRun: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-flat-normal-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], flatNormalsOnly: true, autoRun: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-raster-inspection-probe"
                    ? new Rendering.SceneRasterInspectionProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-texture-transform-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2], textureTransformsOnly: true, autoRun: true)
                : arguments.Length == 3 && arguments[1] == "--native-scene-buffer-probe"
                ? new Rendering.SceneBufferProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-viewport-device-removal-probe"
                ? new Rendering.NativeViewportProbeWindow(arguments[2], removalProbe: true)
                : arguments.Length == 3 && arguments[1] == "--native-viewport-probe"
                ? new Rendering.NativeViewportProbeWindow(arguments[2])
                : arguments.Length == 4 && arguments[1] == "--window-lifetime-probe"
                ? new WindowLifetimeProbe(arguments[2], arguments[3])
                : arguments.Length == 3 && arguments[1] == "--thumbnail-retirement-probe"
                ? new ThumbnailRetirementProbe(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--thumbnail-failure-probe"
                ? new ThumbnailFailureProbe(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--deferred-localization-probe"
                ? new DeferredLocalizationProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--explore-registration-probe"
                ? new ExploreRegistrationProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--collapsible-panel-probe"
                ? new CollapsiblePanelProbeWindow(arguments[2])
                : arguments.Length is 3 or 4 && arguments[1] == "--gallery-context-probe" &&
                    (arguments.Length == 3 || arguments[3] == "--physical-input")
                ? new GalleryContextProbeWindow(arguments[2], arguments.Length == 4)
                : worldViewerProbe ?? new GalleryWindow();
            _window.Activate();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            throw;
        }
    }

    private async Task RunTerrainChecksAsync(string reportPath, string directory)
    {
        try
        {
            await Task.Run(() => AdvanceTerrainChecks.Run(reportPath, directory));
            Environment.ExitCode = 0;
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            await Console.Error.WriteLineAsync(error.ToString());
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Runs only the existing bounded offscreen sampling and bitmap ownership checks, then exits.</summary>
    /// <param name="reportPath">A new JSON-lines receipt in an existing directory.</param>
    /// <returns>Completion after native resources retire and the receipt closes, without creating a window.</returns>
    private async Task RunHeadlessWin2DAsync(string reportPath)
    {
        // Publish _headlessRun before native work or report creation can reenter application retirement.
        await Task.Yield();
        try
        {
            using var trace = new Worlds.WorldViewerProbeTrace(reportPath);
            var completed = false;
            try
            {
                await Worlds.WorldViewerProbeSampling.CheckOffscreenAsync(trace);
                Worlds.WorldViewerProbeTiles.CheckUploadPoisonReuse(trace);
                completed = true;
            }
            catch (Exception error)
            {
                trace.Fail("headless-win2d", error);
            }
            trace.Complete(completed, released: completed);
            Environment.ExitCode = completed && trace.Failures == 0 && trace.WriteFailures == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            Console.Error.WriteLine(error);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Retains the windowless operation before native work begins and exits only after its report and drain finish.</summary>
    /// <param name="reportPath">The fresh report path supplied by the explicit headless command.</param>
    /// <param name="fixtureDirectory">The existing owned media fixture directory.</param>
    /// <returns>Completion after the actual admission operation reports a result and requests application exit.</returns>
    /// <param name="command">The explicit admission or request-level final-decline diagnostic route.</param>
    private async Task RunHeadlessMediaAdmissionAsync(string reportPath, string fixtureDirectory, string command)
    {
        // Publish _headlessRun before report creation or native callbacks can reenter application retirement.
        await Task.Yield();
        try
        {
            var probe = new HeadlessMediaAdmissionProbe(reportPath, fixtureDirectory);
            Environment.ExitCode = await (command == "--headless-media-final-decline"
                ? probe.RunFinalDeclineAsync() : probe.RunAsync());
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            Console.Error.WriteLine(error);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Drains the accepted headless operation or the original window's preview/settings lifetime.</summary>
    /// <returns>The existing operation's completion without creating another shutdown owner.</returns>
    public ValueTask DisposeAsync()
    {
        if (_headlessRun is { } run) return new ValueTask(run);
        return (_window as IAsyncDisposable)?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
