using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Launches the development gallery using the same shared controls that applications reference.</summary>
public sealed partial class App : Application, IAsyncDisposable
{
    private Window? _window;

    /// <summary>Loads the shared theme resources before constructing gallery controls.</summary>
    public App() => InitializeComponent();

    /// <summary>Opens one gallery window using generated fixtures and the platform's WAV playback support.</summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var arguments = Environment.GetCommandLineArgs();
            _window = arguments.Length == 3 && arguments[1] == "--scene-inspection-gallery"
                ? new Rendering.SceneCameraGalleryWindow(arguments[2], inspection: true)
                : arguments.Length == 3 && arguments[1] == "--scene-camera-gallery"
                ? new Rendering.SceneCameraGalleryWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--scene-animation-gallery"
                ? new Rendering.SceneAnimationGalleryWindow(arguments[2])
                : arguments.Length == 4 && arguments[1] == "--native-scene-view-probe"
                ? new Rendering.SceneViewProbeWindow(arguments[2], arguments[3])
                : arguments.Length == 3 && arguments[1] == "--native-viewport-lifecycle-probe"
                ? new Rendering.NativeViewportLifecycleProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-atomic-probe"
                ? new Rendering.SceneAtomicProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-pipeline-probe"
                ? new Rendering.ScenePipelineProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-scene-buffer-probe"
                ? new Rendering.SceneBufferProbeWindow(arguments[2])
                : arguments.Length == 3 && arguments[1] == "--native-viewport-device-removal-probe"
                ? new Rendering.NativeViewportProbeWindow(arguments[2], removalProbe: true)
                : arguments.Length == 3 && arguments[1] == "--native-viewport-probe"
                ? new Rendering.NativeViewportProbeWindow(arguments[2])
                : arguments.Length == 4 && arguments[1] == "--window-lifetime-probe"
                ? new WindowLifetimeProbe(arguments[2], arguments[3])
                : new GalleryWindow();
            _window.Activate();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            throw;
        }
    }

    /// <summary>Drains the owned window's shared settings and preview lifetime when the gallery is retired.</summary>
    public ValueTask DisposeAsync() => (_window as IAsyncDisposable)?.DisposeAsync() ?? ValueTask.CompletedTask;
}
