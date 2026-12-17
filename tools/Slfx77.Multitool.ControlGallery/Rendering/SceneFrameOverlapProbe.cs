// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Compares serial and overlapping animated stock-renderer submissions using actual native gates and pixels.</summary>
/// <param name="lease">Borrowed graphics domain retained through the probe's caller-proven retirement.</param>
/// <param name="trace">Borrowed evidence sink.</param>
/// <param name="output">Fresh evidence directory shared with the enclosing native suite.</param>
internal sealed class SceneFrameOverlapProbe(Direct3D12GraphicsLease lease, NativeViewportProbeTrace trace, string output) : IDisposable
{
    private const int Megabyte = 1024 * 1024;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly JsonArray _checks = [];
    private readonly JsonArray _captures = [];

    /// <summary>Runs the production pose, selection, target and draw paths without inserting drains between gated frames.</summary>
    internal async Task RunAsync(CancellationToken token)
    {
        var device = lease.Device;
        var document = CreateDocument();
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, Megabyte, token);
        evaluator.EvaluateClip(samples, 0, 0, token);
        var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, Megabyte, Megabyte, token);
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, 2), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 3), 1);
        var renderer = Own(new SceneRenderer(samples, pixels,
            new SceneRenderBudget(8UL * Megabyte, 4UL * Megabyte, 4UL * Megabyte),
            new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 0, Vector3.Zero)), "overlap stock renderer");
        renderer.Initialize(lease);
        renderer.SetSelection(0);
        var target = CreateTarget(64, 64);
        var copies = Enumerable.Range(0, 7).Select(_ => CreateReadback(target)).ToArray();
        var expected = new byte[3][];
        for (var index = 0; index < expected.Length; index++)
        {
            evaluator.EvaluateClip(samples, 0, index * .5f, token);
            renderer.RenderOffscreen(target, copies[index], token);
            expected[index] = copies[index].Read(token);
            CheckLiteralPixels(expected[index], 64, 16 + index * 16);
            Save("serial-" + index, expected[index], 64, 64);
        }
        Require(!expected[0].AsSpan().SequenceEqual(expected[1]) && !expected[1].AsSpan().SequenceEqual(expected[2]),
            "three independent animation samples produce distinct visible positions");
        var geometry = SceneBufferProbeReadback.Field<SceneGeometryBuffers>(renderer, "_geometry");
        var selection = SceneBufferProbeReadback.Field<SceneSelectionOverlay>(renderer, "_selectionOverlay");
        var firstGate = Own(new NativeProbeQueueGate(device), "first scene queue gate");
        var secondGate = Own(new NativeProbeQueueGate(device), "second scene queue gate");
        ulong firstFence = 0, secondFence = 0, thirdFence = 0;
        ulong firstAddress = 0, secondAddress = 0;
        int firstSelection = 0, secondSelection = 0;
        try
        {
            firstGate.Block();
            evaluator.EvaluateClip(samples, 0, 0, token);
            renderer.RenderOffscreen(target, copies[3], token);
            firstFence = device.LastSignaledFence;
            firstAddress = geometry.GetVertexView(0).BufferLocation;
            firstSelection = SceneBufferProbeReadback.Field<int>(selection, "_publishedSlot");
            Require(device.CompletedFenceValue < firstFence && !firstGate.IsOpen && !firstGate.ForcedOpen,
                "first actual animated draw returns before its gated queue submission completes");

            secondGate.Block();
            evaluator.EvaluateClip(samples, 0, .5f, token);
            renderer.RenderOffscreen(target, copies[4], token);
            secondFence = device.LastSignaledFence;
            secondAddress = geometry.GetVertexView(0).BufferLocation;
            secondSelection = SceneBufferProbeReadback.Field<int>(selection, "_publishedSlot");
            Require(secondFence == firstFence + 1 && device.CompletedFenceValue < firstFence &&
                !firstGate.IsOpen && !secondGate.IsOpen && !firstGate.ForcedOpen && !secondGate.ForcedOpen,
                "two real animated frames submit without a global drain or emergency gate release");
            Require(firstAddress != secondAddress && firstSelection != secondSelection,
                "pending scene geometry and selected outline use distinct native storage banks");
            var canceled = new CancellationToken(canceled: true);
            OperationCanceledException? cancellation = null;
            try { renderer.RenderOffscreen(target, copies[6], canceled); }
            catch (OperationCanceledException error) { cancellation = error; }
            Require(cancellation?.CancellationToken == canceled && device.LastSignaledFence == secondFence &&
                geometry.GetVertexView(0).BufferLocation == secondAddress && renderer.State == NativeViewportRenderState.Ready,
                "canceled frame preserves both pending submissions and the published pose bank");

            evaluator.EvaluateClip(samples, 0, 1, token);
            firstGate.OpenAfterDelay();
            renderer.RenderOffscreen(target, copies[5], token);
            thirdFence = device.LastSignaledFence;
            Require(thirdFence == secondFence + 1 && device.CompletedFenceValue >= firstFence &&
                device.CompletedFenceValue < secondFence && !secondGate.IsOpen &&
                !firstGate.ForcedOpen && !secondGate.ForcedOpen,
                "third animated draw reuses only its consumed bank while the second frame remains queued");
            Require(geometry.GetVertexView(0).BufferLocation == firstAddress &&
                SceneBufferProbeReadback.Field<int>(selection, "_publishedSlot") == firstSelection,
                "geometry and selected outline reuse their first retired storage identities");
        }
        finally
        {
            try { firstGate.Open(); }
            finally { secondGate.Open(); }
        }

        for (var index = 0; index < expected.Length; index++)
        {
            var actual = copies[index + 3].Read(token);
            Require(actual.AsSpan().SequenceEqual(expected[index]),
                "gated frame " + index + " pixels including selection exactly match its serial control");
            CheckLiteralPixels(actual, 64, 16 + index * 16);
            Save("overlap-" + index, actual, 64, 64);
        }
        Require(!firstGate.ForcedOpen && !secondGate.ForcedOpen,
            "neither queue watchdog substituted for intended overlap or retirement");

        // Changing the exact target shape exercises production depth/RTV retirement after the pending frames drain.
        var resized = CreateTarget(96, 64);
        var resizedCopy = CreateReadback(resized);
        renderer.RenderOffscreen(resized, resizedCopy, token);
        var resizedPixels = resizedCopy.Read(token);
        CheckLiteralPixels(resizedPixels, 96, 72);
        Save("resized", resizedPixels, 96, 64);
        Require(resizedPixels.Length == 96 * 64 * 4 && renderer.State == NativeViewportRenderState.Ready,
            "stock target preparation remains usable after overlap, cancellation and changed target dimensions");
        Require(device.EstablishRetirement(out var failure) == NativeViewportRetirement.Drained && failure is null,
            "actual final queue retirement precedes every probe resource release");
        var receipt = new JsonObject
        {
            ["passed"] = true, ["checks"] = _checks, ["captures"] = _captures,
            ["firstFence"] = firstFence, ["secondFence"] = secondFence, ["thirdFence"] = thirdFence,
            ["firstVertexAddress"] = firstAddress, ["secondVertexAddress"] = secondAddress,
            ["firstSelectionSlot"] = firstSelection, ["secondSelectionSlot"] = secondSelection,
            ["firstGateForced"] = firstGate.ForcedOpen, ["secondGateForced"] = secondGate.ForcedOpen,
            ["adapter"] = device.Adapter,
            ["scope"] = "Actual stock offscreen RenderTarget path; excludes DXGI Present pacing and application source readers."
        };
        await using var stream = new FileStream(Path.Combine(output, "scene-frame-overlap.json"), FileMode.CreateNew, FileAccess.Write);
        await using var writer = new StreamWriter(stream);
        await writer.WriteLineAsync(receipt.ToJsonString().AsMemory(), token);
        trace.Write("scene-frame-overlap-passed", (JsonObject)receipt.DeepClone());
    }

    /// <summary>Authors a green triangle translated across three disjoint interior pixel samples.</summary>
    private static ModelDocument CreateDocument() => new("native-frame-overlap", "animated selected triangle",
        [new SceneDefinition("one", [0])],
        [new SceneNode("moving triangle", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
        [new SceneMesh("triangle", [new ScenePrimitive("triangle",
            [new SceneVertex(new(-.375f, -.375f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
             new SceneVertex(new(.375f, -.375f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
             new SceneVertex(new(0, .375f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2], 0)])],
        materials: [new SceneMaterial("green", new Vector4(0, 1, 0, 1), doubleSided: true, unlit: true)],
        animations: [new SceneAnimation("translate", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [-.5f, 0, 0, .5f, 0, 0])])]);

    /// <summary>Retains an offscreen target before any native allocation or update admission.</summary>
    private Direct3D12OffscreenTarget CreateTarget(uint width, uint height)
    {
        var target = Own(new Direct3D12OffscreenTarget(lease.Device), "overlap color target");
        target.Initialize(width, height, 4 * Megabyte);
        return target;
    }

    /// <summary>Preallocates one exact-target readback before queue gates prevent allocation-time drains.</summary>
    private Direct3D12TargetReadback CreateReadback(Direct3D12OffscreenTarget target)
    {
        var readback = Own(new Direct3D12TargetReadback(lease.Device), "overlap target readback");
        readback.Initialize(target.CurrentTarget().Buffer, 4 * Megabyte);
        return readback;
    }

    /// <summary>Transfers an uninitialized native owner into already-retained probe cleanup.</summary>
    private T Own<T>(T resource, string label) where T : IDisposable
    {
        _resources.Add(resource, label);
        return resource;
    }

    /// <summary>Checks literal unlit triangle/background pixels away from edges and the selected outline.</summary>
    private void CheckLiteralPixels(byte[] pixels, int width, int centerX)
    {
        Require(pixels.AsSpan((34 * width + centerX) * 4, 4).SequenceEqual(new byte[] { 0, 255, 0, 255 }),
            "literal green interior at " + width + ":" + centerX);
        Require(pixels.AsSpan((4 * width + 4) * 4, 4).SequenceEqual(new byte[] { 0, 0, 0, 255 }),
            "literal opaque black background at width " + width);
    }

    /// <summary>Stores bounded actual BGRA output and its digest without overwriting existing evidence.</summary>
    private void Save(string label, byte[] pixels, int width, int height)
    {
        var name = "frame-overlap-" + label + ".bgra";
        using var stream = new FileStream(Path.Combine(output, name), FileMode.CreateNew, FileAccess.Write);
        stream.Write(pixels);
        _captures.Add(new JsonObject { ["label"] = label, ["path"] = name, ["width"] = width, ["height"] = height,
            ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)), ["bytes"] = pixels.Length });
    }

    /// <summary>Publishes each observed assertion before propagating its failure through the enclosing probe receipt.</summary>
    private void Require(bool condition, string name)
    {
        var check = new JsonObject { ["name"] = name, ["passed"] = condition };
        _checks.Add(check);
        trace.Write("scene-frame-overlap-check", (JsonObject)check.DeepClone());
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Releases resources only after the enclosing suite has proved queue retirement.</summary>
    public void Dispose() => _resources.Dispose();
}
