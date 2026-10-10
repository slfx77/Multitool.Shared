using System.Numerics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Records actual public cameras and bounded borrowed identities without manufacturing frames or camera results.</summary>
internal sealed class SceneCameraGalleryObservation
{
    private readonly Dictionary<object, int> _identities = new(ReferenceEqualityComparer.Instance);

    /// <summary>Assigns stable evidence labels while retaining exact references for independent in-process comparisons.</summary>
    /// <param name="value">An actual managed/native owner, or null.</param>
    /// <returns>A unique per-window label; zero represents null and never proves identity.</returns>
    internal int Tag(object? value)
    {
        if (value is null) return 0;
        if (_identities.TryGetValue(value, out var tag)) return tag;
        tag = checked(_identities.Count + 1);
        _identities.Add(value, tag);
        return tag;
    }

    /// <summary>Copies current public source/presentation state and real native layout without requiring a UIA panel peer.</summary>
    /// <param name="view">Actual public scene view.</param>
    /// <param name="input">Its actual registered mouse owner.</param>
    /// <returns>Owned JSON observations, distinct from any expected numerical result.</returns>
    internal JsonObject View(NativeSceneView view, NativeSceneCameraInput input)
    {
        var snapshot = view.Snapshot;
        var result = new JsonObject
        {
            ["viewTag"] = Tag(view), ["inputTag"] = Tag(input), ["state"] = snapshot.State.ToString(),
            ["request"] = snapshot.RequestIdentity, ["documentTag"] = Tag(snapshot.Document), ["scene"] = snapshot.SceneIndex,
            ["revision"] = snapshot.SampleRevision, ["presentedRevision"] = snapshot.PresentedRevision,
            ["presentationGeneration"] = snapshot.PresentationGeneration, ["sourceCurrent"] = snapshot.IsSourceCurrent,
            ["canPlay"] = snapshot.CanPlay, ["clip"] = snapshot.ClipIndex, ["position"] = (double)snapshot.Position,
            ["playing"] = snapshot.IsPlaying, ["interval"] = (double?)snapshot.PlaybackIntervalEndSeconds, ["loop"] = snapshot.PlaybackLoop,
            ["failure"] = snapshot.Failure?.ToString(), ["retainedCleanupFailures"] = snapshot.RetainedCleanupFailures,
            ["bound"] = input.IsBound, ["inputFailure"] = input.Failure?.ToString(), ["desired"] = Camera(input.State),
            ["presentedCamera"] = Frame(snapshot.PresentedCamera),
            ["binding"] = SceneBufferProbeReadback.Field<long>(input, "_binding"),
            ["inputCleanupPending"] = input.HasPendingCleanup
        };
        var controller = view.CameraController;
        var retired = SceneBufferProbeReadback.Field<HashSet<NativeSceneCameraInput>>(controller, "_retiredCameraInputs");
        result["controllerRetainsExactInput"] = retired.Contains(input);
        result["controllerTag"] = Tag(controller);
        if (view.Content is not NativeViewport viewport) return result;
        var panel = viewport.Panel;
        var session = viewport.Session;
        result["viewportTag"] = Tag(viewport); result["panelTag"] = Tag(panel);
        result["sessionTag"] = Tag(session); result["surfaceTag"] = Tag(session?.Surface);
        result["mounted"] = viewport.IsMounted; result["active"] = viewport.IsPresentationActive;
        result["dipWidth"] = panel.ActualWidth; result["dipHeight"] = panel.ActualHeight;
        result["scaleX"] = (double)panel.CompositionScaleX; result["scaleY"] = (double)panel.CompositionScaleY;
        result["pixelWidth"] = session?.Surface?.PixelWidth; result["pixelHeight"] = session?.Surface?.PixelHeight;
        result["captures"] = panel.PointerCaptures?.Count ?? 0;
        result["clientDipBounds"] = Bounds(panel);
        if (session?.Graphics is Direct3D12GraphicsLease lease) result["deviceTag"] = Tag(lease.Device);
        if (!snapshot.IsSourceCurrent || snapshot.State is NativeSceneViewState.Preparing or NativeSceneViewState.Faulted) return result;
        var playback = SceneViewProbeCapture.Playback(view);
        result["appearance"] = Appearance(playback.Appearance);
        result["presentedFrames"] = playback.PresentedFrames;
        if (session is null || !session.IsInitialized || session.IsRetired || session.RetirementPending) return result;
        var prepared = SceneBufferProbeReadback.Field<PreparedScene>(playback, "_prepared");
        var samples = prepared.Samples;
        result["sampleOwnerTag"] = Tag(samples); result["poseTag"] = Tag(samples.Pose); result["normalTag"] = Tag(samples.Normals);
        result["poseVersion"] = samples.Pose.Version; result["normalVersion"] = samples.Normals.Version;
        var renderer = SceneBufferProbeReadback.Field<SceneRenderer>(playback, "_renderer");
        var geometry = SceneBufferProbeReadback.Field<SceneGeometryBuffers>(renderer, "_geometry");
        result["geometryTag"] = Tag(geometry);
        result["publishedBank"] = SceneBufferProbeReadback.Field<int>(geometry, "_publishedBank");
        var buffers = new JsonArray();
        if (geometry.HasPose)
            for (var index = 0; index < samples.Pose.Instances.Count; index++)
                buffers.Add(geometry.GetVertexView(index).BufferLocation);
        result["vertexAddresses"] = buffers;
        return result;
    }

    /// <summary>Retains exact in-process source/native/sample references to check camera isolation without trusting serialized labels.</summary>
    /// <param name="view">A current adopted view.</param>
    /// <param name="includeCamera">Whether desired and acknowledged camera references must also stay unchanged.</param>
    /// <param name="includeSample">Whether camera-only operation must preserve the exact active pair and GPU bank.</param>
    /// <returns>The bounded borrowed reference/value set used only until the development case ends.</returns>
    internal static Dictionary<string, object> Invariants(NativeSceneView view, bool includeCamera, bool includeSample)
    {
        var snapshot = view.Snapshot;
        if (!snapshot.IsSourceCurrent || snapshot.Document is null)
            throw new InvalidOperationException("A camera invariant baseline requires a current adopted source.");
        var viewport = SceneViewProbeCapture.Viewport(view);
        var session = viewport.Session ?? throw new InvalidOperationException("Missing actual native session.");
        var playback = SceneViewProbeCapture.Playback(view);
        var prepared = SceneBufferProbeReadback.Field<PreparedScene>(playback, "_prepared");
        var result = new Dictionary<string, object>
        {
            ["view"] = view, ["document"] = snapshot.Document, ["request"] = snapshot.RequestIdentity,
            ["scene"] = snapshot.SceneIndex!.Value, ["viewport"] = viewport, ["session"] = session,
            ["surface"] = session.Surface ?? throw new InvalidOperationException("Missing actual native surface."),
            ["playback"] = playback, ["prepared"] = prepared,
            ["clip"] = snapshot.ClipIndex ?? -1, ["playing"] = snapshot.IsPlaying,
            ["hasInterval"] = snapshot.PlaybackIntervalEndSeconds.HasValue,
            ["interval"] = snapshot.PlaybackIntervalEndSeconds ?? 0, ["loop"] = snapshot.PlaybackLoop ?? false,
            ["perspective"] = playback.Appearance.Lens.IsPerspective,
            ["near"] = playback.Appearance.Lens.Near, ["far"] = playback.Appearance.Lens.Far,
            ["lightDirection"] = playback.Appearance.LightDirection, ["lightIntensity"] = playback.Appearance.LightIntensity,
            ["ambient"] = playback.Appearance.Ambient, ["background"] = playback.Appearance.Background
        };
        if (playback.Appearance.Lens.IsPerspective) result["fieldOfView"] = playback.Appearance.Lens.VerticalExtent;
        if (includeCamera)
        {
            result["appearance"] = playback.Appearance;
            result["presentedCamera"] = snapshot.PresentedCamera ?? throw new InvalidOperationException("An isolated sibling must have presented.");
        }
        if (includeSample)
        {
            var samples = prepared.Samples;
            var renderer = SceneBufferProbeReadback.Field<SceneRenderer>(playback, "_renderer");
            var geometry = SceneBufferProbeReadback.Field<SceneGeometryBuffers>(renderer, "_geometry");
            var bank = SceneBufferProbeReadback.Field<int>(geometry, "_publishedBank");
            result["samples"] = samples; result["pose"] = samples.Pose; result["normals"] = samples.Normals;
            result["revision"] = samples.Revision; result["poseVersion"] = samples.Pose.Version;
            result["normalVersion"] = samples.Normals.Version; result["geometry"] = geometry; result["bank"] = bank;
            result["clip"] = snapshot.ClipIndex ?? -1; result["position"] = snapshot.Position; result["playing"] = snapshot.IsPlaying;
            for (var index = 0; index < samples.Pose.Instances.Count; index++)
            {
                // The page is compared by reference and its packed range by value, so a camera-only operation must keep
                // both the exact published page and the placement's place in it.
                var (page, range) = geometry.GetVertexStorage(bank, index);
                result["vertex" + index] = page;
                result["vertexRange" + index] = range;
            }
        }
        return result;
    }

    /// <summary>Checks actual references for owners and exact equality for scalar/value fields.</summary>
    /// <param name="expected">Captured borrowed identity set.</param>
    /// <param name="actual">Fresh current set from the same source view.</param>
    internal static void RequireSame(Dictionary<string, object> expected, Dictionary<string, object> actual)
    {
        if (expected.Count != actual.Count) throw new InvalidOperationException("Camera invariant shape changed.");
        foreach (var pair in expected)
        {
            if (!actual.TryGetValue(pair.Key, out var value) ||
                (pair.Value.GetType().IsValueType ? !pair.Value.Equals(value) : !ReferenceEquals(pair.Value, value)))
                throw new InvalidOperationException("An actual camera/source invariant changed: " + pair.Key);
        }
    }

    /// <summary>Copies complete desired navigation fields into the independent oracle's observation schema.</summary>
    /// <param name="state">Actual input state, or null when revoked.</param>
    /// <returns>Observed camera values; no expected orbit or pan formula is evaluated here.</returns>
    internal static JsonObject? Camera(CameraNavigationState? state) => state is null ? null : new JsonObject
    {
        ["eye"] = Vector(state.Pose.Position), ["pivot"] = Vector(state.Pivot), ["forward"] = Vector(state.Pose.Forward),
        ["right"] = Vector(state.Pose.Right), ["up"] = Vector(state.Pose.Up), ["distance"] = state.Distance, ["lens"] = Lens(state.Lens)
    };

    /// <summary>Copies an actual acknowledged frame, including its real allocated aspect.</summary>
    /// <param name="frame">The production acknowledgement or null while invalidated.</param>
    /// <returns>Observed pose/lens/aspect fields.</returns>
    internal static JsonObject? Frame(CameraFrame? frame) => frame is null ? null : new JsonObject
    {
        ["eye"] = Vector(frame.Pose.Position), ["forward"] = Vector(frame.Pose.Forward), ["right"] = Vector(frame.Pose.Right),
        ["up"] = Vector(frame.Pose.Up), ["lens"] = Lens(frame.Lens), ["aspect"] = (double)frame.AspectRatio
    };

    /// <summary>Copies current immutable camera and exact stored lighting for no-renormalization checks.</summary>
    /// <param name="appearance">Actual renderer appearance.</param>
    /// <returns>The actual camera and lighting components.</returns>
    internal static JsonObject Appearance(NativeSceneAppearance appearance) => new()
    {
        ["eye"] = Vector(appearance.Camera.Position), ["forward"] = Vector(appearance.Camera.Forward),
        ["right"] = Vector(appearance.Camera.Right), ["up"] = Vector(appearance.Camera.Up), ["lens"] = Lens(appearance.Lens),
        ["background"] = Vector(appearance.Background), ["lightDirection"] = Vector(appearance.LightDirection),
        ["lightIntensity"] = (double)appearance.LightIntensity, ["ambient"] = Vector(appearance.Ambient)
    };

    /// <summary>Copies exact lens fields without recomputing Float32 constants.</summary>
    /// <param name="lens">Actual immutable lens.</param>
    /// <returns>The independent numeric checker schema.</returns>
    private static JsonObject Lens(CameraLens lens) => new()
    {
        ["projection"] = lens.IsPerspective ? "perspective" : "orthographic", ["verticalExtent"] = (double)lens.VerticalExtent,
        ["near"] = (double)lens.Near, ["far"] = (double)lens.Far
    };

    /// <summary>Copies a real ray created from an accepted public click packet's acknowledged camera.</summary>
    /// <param name="ray">The actual Core result to compare against independently derived expectations.</param>
    /// <returns>Observed origin, direction and clipping distances.</returns>
    internal static JsonObject Ray(CameraRay ray) => new()
    {
        ["origin"] = Vector(ray.Origin), ["direction"] = Vector(ray.Direction),
        ["nearDistance"] = ray.MinimumDistance, ["farDistance"] = ray.MaximumDistance
    };

    /// <summary>Copies one finite actual vector.</summary>
    /// <param name="value">Observed vector.</param>
    /// <returns>Three numeric components.</returns>
    internal static JsonArray Vector(Vector3 value) => new((double)value.X, (double)value.Y, (double)value.Z);

    /// <summary>Records actual root-client DIP bounds for native input mapping independently of UIA ContentControl peers.</summary>
    /// <param name="element">Actual mounted panel.</param>
    /// <returns>Observed x/y/width/height, or null while unmounted.</returns>
    private static JsonArray? Bounds(FrameworkElement element)
    {
        if (element.XamlRoot is null) return null;
        var rect = element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        return new JsonArray(rect.X, rect.Y, rect.Width, rect.Height);
    }
}
