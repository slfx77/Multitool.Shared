using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Copies the actual control-owned renderer's submitted target and vertex bank without replacing any renderer.</summary>
internal sealed class SceneViewProbeCapture : IDisposable
{
    private readonly Direct3D12Surface _sibling;
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly RetiredResourceDisposal _cleanup = new();
    private int _captures;

    /// <summary>Retains only borrowed native prerequisites and an owned readback retirement collection.</summary>
    /// <param name="sibling">Actual same-device surface used to submit copies.</param>
    /// <param name="trace">Borrowed evidence sink.</param>
    /// <param name="output">Fresh output directory for immutable byte files.</param>
    internal SceneViewProbeCapture(Direct3D12Surface sibling, NativeViewportProbeTrace trace, string output)
    { _sibling = sibling; _trace = trace; _output = output; }

    /// <summary>Reads the exact control-owned playback adapter through the inventoried read-only session field.</summary>
    /// <param name="view">Actual current public scene control.</param>
    /// <returns>The borrowed production playback adapter.</returns>
    internal static ScenePlaybackRenderer Playback(NativeSceneView view) =>
        (ScenePlaybackRenderer)SceneBufferProbeReadback.Field<INativeViewportRenderer>(Viewport(view).Session!, "_renderer");

    /// <summary>Requires the actual current inner native control.</summary>
    /// <param name="view">Retained public scene control.</param>
    /// <returns>The borrowed native viewport which the production controller mounted.</returns>
    internal static NativeViewport Viewport(NativeSceneView view) => view.Content as NativeViewport ??
        throw new InvalidOperationException("The public control has no current inner native viewport.");

    /// <summary>Reads the actual clock anchor for a deterministic endpoint frame without changing any clock field.</summary>
    /// <param name="view">Actual playing control.</param>
    /// <param name="periods">Whole elapsed seconds, one or two, in the actual frequency domain.</param>
    /// <returns>The checked timestamp from the real retained anchor.</returns>
    internal static long BoundaryTimestamp(NativeSceneView view, int periods)
    {
        if (periods is not (1 or 2) || !view.Snapshot.IsPlaying) throw new InvalidOperationException("Expected an actual bounded play intent.");
        var clock = SceneBufferProbeReadback.Field<ScenePlaybackClock>(Playback(view), "_clock");
        var anchor = SceneBufferProbeReadback.Field<long>(clock, "_anchorTimestamp");
        var frequency = SceneBufferProbeReadback.Field<long>(clock, "_frequency");
        if (frequency != Stopwatch.Frequency) throw new InvalidOperationException("Clock frequency differs from the native timestamp domain.");
        return checked(anchor + checked(frequency * periods));
    }

    /// <summary>Runs the real existing session once and copies its exact resulting frame through a fenced sibling submission.</summary>
    /// <param name="view">Actual public scene control.</param>
    /// <param name="phase">Unique actual evidence name.</param>
    /// <param name="oracleCase">Existing frozen small-scene oracle ID.</param>
    /// <param name="timestamp">Optional exact real-clock endpoint timestamp; otherwise current Stopwatch time.</param>
    /// <param name="pauseAfter">Whether to pause before yielding after a controlled future timestamp.</param>
    /// <returns>Owned metadata and paths for external independent byte validation.</returns>
    internal JsonObject Capture(NativeSceneView view, string phase, string oracleCase, long? timestamp = null, bool pauseAfter = false)
    {
        if (++_captures > 24) throw new InvalidOperationException("The bounded control gate allows at most 24 small captures.");
        var before = view.Snapshot;
        if (timestamp.HasValue && !pauseAfter) throw new InvalidOperationException("Controlled future frames require synchronous pause cleanup.");
        var playback = Playback(view);
        var clock = SceneBufferProbeReadback.Field<ScenePlaybackClock>(playback, "_clock");
        var clockEvidence = new JsonObject
        {
            ["timestamp"] = timestamp ?? Stopwatch.GetTimestamp(),
            ["anchor"] = SceneBufferProbeReadback.Field<long>(clock, "_anchorTimestamp"),
            ["frequency"] = SceneBufferProbeReadback.Field<long>(clock, "_frequency"),
            ["anchorPosition"] = SceneBufferProbeReadback.Field<double>(clock, "_anchorPosition"),
            ["duration"] = SceneBufferProbeReadback.Field<float>(clock, "_duration"),
            ["loop"] = SceneBufferProbeReadback.Field<bool>(clock, "_loop"), ["controlled"] = timestamp.HasValue
        };
        var viewport = Viewport(view);
        var session = viewport.Session!;
        if (!viewport.EnsureSurface() || session.IsOperating || session.IsRetired || session.RetirementPending || session.CleanupPending)
            throw new InvalidOperationException("The actual control session is not usable for a capture.");
        var surface = (Direct3D12Surface)session.Surface!;
        var device = surface.Device;
        if (!ReferenceEquals(device, _sibling.Device) || surface.PixelHeight != 128 || surface.PixelWidth is not (256 or 512))
            throw new InvalidOperationException("Capture source/device/physical dimensions differ from the frozen fixture.");
        var source = surface.CurrentTarget().Buffer;
        var pixels = new ScenePipelineProbeReadback(device);
        _cleanup.Add(pixels, "control presented target readback");
        pixels.Initialize(source);
        NativeSceneViewSnapshot snapshot;
        try
        {
            if (!session.Render(clockEvidence["timestamp"]!.GetValue<long>(), 0)) throw new InvalidOperationException("Actual control renderer did not present.");
            snapshot = view.Snapshot;
            if (snapshot.State != NativeSceneViewState.Presented || snapshot.RequestIdentity != before.RequestIdentity ||
                !ReferenceEquals(snapshot.Document, before.Document) || snapshot.PresentedRevision != snapshot.SampleRevision ||
                snapshot.PresentationGeneration != session.Generation || snapshot.PresentedCamera is null)
                throw new InvalidOperationException("The public control did not acknowledge its exact successful frame.");
        }
        finally
        {
            // The real adapter is retained before rendering, so even a failed public snapshot cannot
            // leave its deliberately advanced clock playing when this synchronous callback yields.
            if (pauseAfter) playback.Pause();
        }
        var renderer = SceneBufferProbeReadback.Field<SceneRenderer>(Playback(view), "_renderer");
        var samples = SceneBufferProbeReadback.Field<SceneSampleWorkspace>(renderer, "_samples");
        var geometry = SceneBufferProbeReadback.Field<SceneGeometryBuffers>(renderer, "_geometry");
        var parameters = SceneBufferProbeReadback.Field<SceneRenderParameters>(renderer, "_parameters");
        if (parameters.ViewProjection != snapshot.PresentedCamera.ViewProjection || samples.Revision != snapshot.SampleRevision ||
            geometry.PoseVersion != snapshot.SampleRevision || !ReferenceEquals(samples.Document, snapshot.Document))
            throw new InvalidOperationException("The captured GPU/camera owner differs from the public snapshot.");
        var bank = SceneBufferProbeReadback.Field<int>(geometry, "_publishedBank");
        if (samples.Pose.Instances.Count != 2) throw new InvalidOperationException("Only the frozen two-placement small source is admitted.");
        var ranges = new[] { geometry.GetVertexStorage(bank, 0), geometry.GetVertexStorage(bank, 1) };
        var copies = new SceneBufferProbeReadback[ranges.Length];
        for (var index = 0; index < ranges.Length; index++)
        {
            var (page, range) = ranges[index];
            var vertex = geometry.GetVertexView(index);
            if (range.Length != 4 * SceneGpuVertex.Stride || vertex.SizeInBytes != 4 * SceneGpuVertex.Stride || vertex.StrideInBytes != SceneGpuVertex.Stride ||
                vertex.BufferLocation != page.GpuAddress + (ulong)range.Offset) throw new InvalidOperationException("Unexpected submitted vertex view.");
            copies[index] = new SceneBufferProbeReadback(device, range.Length);
            _cleanup.Add(copies[index], "control submitted vertex readback");
            copies[index].Initialize();
        }
        var commands = device.BeginFrame(_sibling);
        for (var index = 0; index < copies.Length; index++)
            copies[index].Record(commands, ranges[index].Page.Resource, ranges[index].Range.Offset);
        pixels.Record(commands, source, ResourceStates.Present);
        commands.ClearRenderTargetView(_sibling.CurrentTarget().Target, new Color4(.05f, .1f, .3f, 1));
        device.Present(_sibling);
        var result = Save(phase + ".bgra", pixels.Read());
        var vertices = new JsonArray();
        for (var index = 0; index < copies.Length; index++)
        {
            var item = Save(phase + "-vertices-" + index + ".bin", copies[index].Read());
            item["instance"] = index; item["node"] = samples.Pose.Instances[index].NodeIndex;
            item["mesh"] = samples.Pose.Instances[index].MeshIndex; item["primitive"] = samples.Pose.Instances[index].PrimitiveIndex;
            item["count"] = 4; item["stride"] = SceneGpuVertex.Stride;
            item["address"] = ranges[index].Page.GpuAddress + (ulong)ranges[index].Range.Offset;
            item["indexAddress"] = geometry.GetIndexView(index).BufferLocation;
            vertices.Add(item);
        }
        result["phase"] = phase; result["caseId"] = oracleCase;
        result["resourceFormat"] = source.Description.Format.ToString();
        // SceneFrameTargets.Prepare owns this frozen descriptor choice; it is not inferred from pixels.
        result["viewFormat"] = "B8G8R8A8_UNorm_SRgb";
        result["rowPitch"] = pixels.RowPitch; result["offset"] = pixels.Offset;
        result["size"] = new JsonArray(JsonValue.Create(pixels.Width), JsonValue.Create(pixels.Height));
        result["vertices"] = vertices; result["request"] = snapshot.RequestIdentity;
        result["revision"] = snapshot.SampleRevision; result["presentedRevision"] = snapshot.PresentedRevision;
        result["generation"] = snapshot.PresentationGeneration; result["position"] = snapshot.Position;
        result["playingAtPresent"] = snapshot.IsPlaying; result["bank"] = bank;
        result["clock"] = clockEvidence;
        result["cameraAspect"] = snapshot.PresentedCamera.AspectRatio;
        result["geometryRevision"] = geometry.PoseVersion;
        result["poseVersion"] = samples.Pose.Version; result["normalVersion"] = samples.Normals.Version;
        result["normalPoseVersion"] = samples.Normals.PoseVersion;
        result["fenceTarget"] = device.LastSignaledFence; result["fenceCompleted"] = device.LastCompletedFence;
        _trace.Write("control-capture", (JsonObject)result.DeepClone());
        return result;
    }

    /// <summary>Writes actual fenced bytes once without reading expected files.</summary>
    /// <param name="name">Unique filename under the fresh owned output directory.</param>
    /// <param name="bytes">Complete native output, including row padding.</param>
    /// <returns>Owned path/checksum metadata.</returns>
    private JsonObject Save(string name, byte[] bytes)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        stream.Write(bytes);
        return new JsonObject { ["path"] = name, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)), ["bytes"] = bytes.Length };
    }

    /// <summary>Releases registered readback resources only after the containing fixture proves retirement.</summary>
    public void Dispose() => _cleanup.Dispose();
}
