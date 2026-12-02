// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Real D3D12 checks of the whole-frame inspection capture beside the color capture of the same request.</summary>
/// <remarks>
///     <para>
///         Two unlit quads, red nearer and blue farther, overlap in the middle third of a square content area that is
///         letterboxed into a 96 by 48 capture. Their edges fall on pixel boundaries, so every content pixel is pure red or
///         pure blue in the resolved color.
///     </para>
///     <para>
///         These checks need the Windows renderer, which the portable NativeSceneInspectionCaptureGpuTests cannot reach:
///         byte-equal color between CaptureWithReportAsync and CaptureWithInspectionAsync, the nearer node in either node
///         order, cleared letterbox bars, target and readback refusals that leave the owner usable, a canceled capture that
///         retires its allocated inspection storage, and agreement with the renderer's own click pass.
///     </para>
/// </remarks>
internal static class WorldViewerProbeSceneInspection
{
    private const int OutputWidth = 96;
    private const int OutputHeight = 48;
    private const int ContentLeft = 24;
    private const int ContentSize = 48;

    /// <summary>The first content column the far quad alone covers; columns before it show the near quad.</summary>
    private const int FarOnly = 36;

    private const long Kibibyte = 1024;

    /// <summary>Gets the front-facing camera on +Z.</summary>
    private static CameraPose Camera => new(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY);

    /// <summary>Gets an orthographic lens two units tall, so the square content spans -1 to 1 on both axes.</summary>
    private static CameraLens Lens => CameraLens.Orthographic(2, .1f, 10);

    /// <summary>Runs every check on one capture owner, then the click comparison on its own offscreen renderer.</summary>
    /// <param name="trace">The current receipt.</param>
    /// <returns>Completion after every capture and native owner retires.</returns>
    internal static async Task CheckAsync(WorldViewerProbeTrace trace)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = lifetime.Token;
        await using var capture = new NativeSceneCapture();
        NativeSceneInspectionCaptureResult? reference = null;
        foreach (var nearFirst in new[] { true, false })
        {
            var document = Document(nearFirst);
            var color = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(document)), Request(), token);
            var inspected = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(Input(document)), Request(),
                token);
            reference ??= inspected;
            var order = nearFirst ? "near-first" : "far-first";
            var nearWord = nearFirst ? 1u : 2u;
            var image = inspected.Inspection;
            trace.Check($"scene-inspection-color-equal-{order}",
                color.Image.Pixels.Span.SequenceEqual(inspected.Color.Image.Pixels.Span) &&
                image.Width == OutputWidth && image.Height == OutputHeight);
            var (ids, colors, bars) = Compare(inspected, nearWord);
            trace.Check($"scene-inspection-nearest-{order}", ids == 0 && colors == 0,
                $"idMismatches={ids}; colorMismatches={colors}; nearWord={nearWord}");
            trace.Check($"scene-inspection-letterbox-cleared-{order}", bars == 0, $"barMismatches={bars}");
            trace.Check($"scene-inspection-instance-table-{order}", image.Instances.Count == 2 &&
                image.Instances[(int)nearWord - 1].NodeIndex == (nearFirst ? 0 : 1));
        }

        var nearDocument = Document(true);
        var targetRefusal = await RefusalAsync(capture, nearDocument, Request(targetBytes: 96 * Kibibyte), token);
        var readbackRefusal = await RefusalAsync(capture, nearDocument, Request(readbackBytes: 128 * Kibibyte),
            token);
        var recovered = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(Input(nearDocument)), Request(),
            token);
        trace.Check("scene-inspection-budget-refused-before-color-change",
            targetRefusal.Parameter == "maximumTargetBytes" && readbackRefusal.Parameter == "maximumReadbackBytes" &&
            Same(targetRefusal.Color, reference!.Color) && Same(readbackRefusal.Color, reference.Color) &&
            Same(recovered, reference),
            $"target={targetRefusal.Parameter}; readback={readbackRefusal.Parameter}");

        var canceled = false;
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            // The camera callback cancels before any target exists. The token is next checked as the color frame
            // starts, after the inspection storage is allocated, so the retirement that follows covers it.
            var canceling = new NativeSceneCaptureRequest(OutputWidth, OutputHeight, Appearance())
            {
                FrameCamera = (_, aspect) =>
                {
                    cancellation.Cancel();
                    return new CameraFrame(Camera, Lens, aspect);
                }
            };
            try
            {
                await capture.CaptureWithInspectionAsync(_ => Task.FromResult(Input(nearDocument)), canceling,
                    cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }
        }

        var afterCancel = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(Input(nearDocument)),
            Request(), token);
        trace.Check("scene-inspection-cancel-retires", canceled && Same(afterCancel, reference));
        await CheckClickAgreementAsync(trace, token);
    }

    /// <summary>Compares the renderer's click pass with the whole-frame ids at sampled pixels of one frame.</summary>
    /// <param name="trace">The current receipt.</param>
    /// <param name="token">The stage lifetime.</param>
    /// <returns>Completion after the renderer, its targets and its device retire.</returns>
    /// <remarks>
    ///     The click pass draws each candidate node with fresh depth; its nearest hit at a pixel must be the frame's id.
    ///     The near quad is drawn first, so a frame pass that did not share depth would name the far quad in the overlap.
    /// </remarks>
    [SuppressMessage("Reliability", "CA2000", Justification =
        "Each native owner transfers to the retirement collection before native initialization. The finally block releases that collection and the device only after GPU retirement is proven; uncertain retirement retains them, as the capture owner does.")]
    private static async Task CheckClickAgreementAsync(WorldViewerProbeTrace trace, CancellationToken token)
    {
        var document = Document(true);
        var request = Request();
        await using var prepared = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(document)),
            request.Preparation, token);
        var device = new Direct3D12Device(new Direct3D12Trace(null));
        var owners = new RetiredResourceDisposal();
        var initialized = false;
        try
        {
            device.Initialize();
            initialized = true;
            var renderer = Own(owners, new SceneRenderer(prepared.Samples, prepared.Pixels, request.Limits.Budget,
                request.Appearance.CreateParameters(request.Appearance.CreateFrame(OutputWidth, OutputHeight)), 4,
                prepared.DrawRouteFactory, prepared.ColorDomain, prepared.DrawSchedule, prepared.DepthFormat,
                prepared.DisplayBlends), 2);
            var target = Own(owners, new Direct3D12OffscreenTarget(device), 1);
            var readback = Own(owners, new Direct3D12TargetReadback(device), 0);
            var frame = Own(owners, new SceneInspectionFrameTargets(device, prepared.DepthFormat), 0);
            renderer.InitializeOffscreen(device);
            target.Initialize(OutputWidth, OutputHeight, request.MaximumTargetBytes, prepared.ColorDomain);
            readback.Initialize(target.CurrentTarget().Buffer, request.MaximumReadbackBytes);
            frame.Prepare(OutputWidth, OutputHeight, (ulong)request.MaximumTargetBytes,
                (ulong)request.MaximumReadbackBytes);
            renderer.RenderOffscreen(target, readback, token);
            _ = readback.Read(token);
            renderer.RenderOffscreenInspection(frame, token);
            var image = frame.Read(prepared.Samples.Pose.Instances, token);
            SceneInspectionCandidate[] candidates = [new(0, 0, 0, 1, false), new(1, 1, 1, 1, false)];
            var sampled = 0;
            var disagreements = 0;
            for (var x = ContentLeft; x < ContentLeft + ContentSize; x += 3)
            {
                var location = new SceneInspectionLocation(new Vector2((x + .5f) / OutputWidth, .5f), OutputWidth,
                    OutputHeight, 1);
                var nearest = renderer.Inspect(candidates, location, InspectionTriangleFaces.Both, token)
                    .Where(static hit => hit.InstancePlusOne != 0).OrderBy(static hit => hit.RasterDepth)
                    .FirstOrDefault();
                var index = location.PixelY * OutputWidth + location.PixelX;
                sampled++;
                if (nearest.InstancePlusOne != image.InstancePlusOne[index] ||
                    nearest.TrianglePlusOne != image.TrianglePlusOne[index])
                {
                    disagreements++;
                }
            }

            trace.Check("scene-inspection-click-agreement", sampled == ContentSize / 3 && disagreements == 0,
                $"sampled={sampled}; disagreements={disagreements}");
        }
        finally
        {
            // A failed submission can leave the device no longer initialized; its work must still be proven retired.
            if (initialized && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
            {
                throw new InvalidOperationException("The click comparison could not prove GPU retirement.", failure);
            }

            owners.Dispose();
            device.Dispose();
        }
    }

    /// <summary>Registers one native owner for staged retirement and returns it.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="owners">The retirement collection.</param>
    /// <param name="owner">The owner, registered before its native initialization.</param>
    /// <param name="stage">Readers first: zero, then the target, then the renderer.</param>
    /// <returns>The owner.</returns>
    private static T Own<T>(RetiredResourceDisposal owners, T owner, int stage) where T : IDisposable
    {
        owners.Add(owner, typeof(T).Name, stage);
        return owner;
    }

    /// <summary>Captures color, then requests an inspection that the limits must refuse.</summary>
    /// <param name="capture">The shared owner.</param>
    /// <param name="document">The scene.</param>
    /// <param name="request">A request whose color fits and whose inspection does not.</param>
    /// <param name="token">The stage lifetime.</param>
    /// <returns>The color result and the refused parameter's name, or null when nothing was refused.</returns>
    private static async Task<(NativeSceneCaptureResult Color, string? Parameter)> RefusalAsync(
        NativeSceneCapture capture, ModelDocument document, NativeSceneCaptureRequest request, CancellationToken token)
    {
        var color = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(document)), request, token);
        try
        {
            await capture.CaptureWithInspectionAsync(_ => Task.FromResult(Input(document)), request, token);
            return (color, null);
        }
        catch (ArgumentOutOfRangeException refused)
        {
            return (color, refused.ParamName);
        }
    }

    /// <summary>Counts id, color and bar mismatches against the two quads' literal layout.</summary>
    /// <param name="result">The inspection capture.</param>
    /// <param name="nearWord">The near quad's instance word.</param>
    /// <returns>Content pixels with a wrong id, content pixels with a wrong color, and bar pixels not cleared or black.</returns>
    private static (int Ids, int Colors, int Bars) Compare(NativeSceneInspectionCaptureResult result, uint nearWord)
    {
        var image = result.Inspection;
        var pixels = result.Color.Image.Pixels.Span;
        var farWord = 3 - nearWord;
        var (ids, colors, bars) = (0, 0, 0);
        for (var y = 0; y < OutputHeight; y++)
        {
            for (var x = 0; x < OutputWidth; x++)
            {
                var index = y * OutputWidth + x;
                var rgba = pixels.Slice(index * 4, 4);
                if (x < ContentLeft || x >= ContentLeft + ContentSize)
                {
                    var cleared = image.InstancePlusOne[index] == 0 && image.TrianglePlusOne[index] == 0 &&
                                  image.Depth[index] == 0;
                    if (!cleared || !rgba.SequenceEqual(new byte[] { 0, 0, 0, 255 }))
                    {
                        bars++;
                    }

                    continue;
                }

                var near = x - ContentLeft < FarOnly;
                if (image.InstancePlusOne[index] != (near ? nearWord : farWord) || image.TrianglePlusOne[index] == 0)
                {
                    ids++;
                }

                if (!rgba.SequenceEqual(near ? new byte[] { 255, 0, 0, 255 } : new byte[] { 0, 0, 255, 255 }))
                {
                    colors++;
                }
            }
        }

        return (ids, colors, bars);
    }

    /// <summary>Whether two color results hold the same pixels.</summary>
    /// <param name="left">One result.</param>
    /// <param name="right">The other.</param>
    /// <returns>True for byte-equal images of equal size.</returns>
    private static bool Same(NativeSceneCaptureResult left, NativeSceneCaptureResult right)
    {
        return left.Image.Width == right.Image.Width && left.Image.Height == right.Image.Height &&
               left.Image.Pixels.Span.SequenceEqual(right.Image.Pixels.Span);
    }

    /// <summary>Whether two inspection captures hold the same color and the same ids and depths.</summary>
    /// <param name="left">One result.</param>
    /// <param name="right">The other.</param>
    /// <returns>True when every byte and value is equal.</returns>
    private static bool Same(NativeSceneInspectionCaptureResult left, NativeSceneInspectionCaptureResult right)
    {
        return Same(left.Color, right.Color) &&
               left.Inspection.InstancePlusOne.AsSpan().SequenceEqual(right.Inspection.InstancePlusOne) &&
               left.Inspection.TrianglePlusOne.AsSpan().SequenceEqual(right.Inspection.TrianglePlusOne) &&
               left.Inspection.Depth.AsSpan().SequenceEqual(right.Inspection.Depth);
    }

    /// <summary>The unlit black-background appearance, contained at aspect one inside the wider capture.</summary>
    /// <returns>The appearance.</returns>
    private static NativeSceneAppearance Appearance()
    {
        return new NativeSceneAppearance(Camera, Lens, Vector3.Zero, Vector3.UnitZ, 0, Vector3.Zero)
            .WithPreferredAspectRatio(1);
    }

    /// <summary>A capture of the fixed size with the default budgets, or a reduced target or readback limit.</summary>
    /// <param name="targetBytes">The color and inspection target limit.</param>
    /// <param name="readbackBytes">The color and inspection readback limit.</param>
    /// <returns>The request.</returns>
    private static NativeSceneCaptureRequest Request(long targetBytes = 256 * Kibibyte * Kibibyte,
        long readbackBytes = 512 * Kibibyte * Kibibyte)
    {
        return new NativeSceneCaptureRequest(OutputWidth, OutputHeight, Appearance())
        {
            MaximumTargetBytes = targetBytes, MaximumReadbackBytes = readbackBytes
        };
    }

    /// <summary>Uses the public source-coordinate input contract.</summary>
    /// <param name="document">The scene.</param>
    /// <returns>The input.</returns>
    private static NativeSceneInput Input(ModelDocument document)
    {
        return NativeSceneInput.CreateInSourceCoordinates(document, 0);
    }

    /// <summary>
    ///     The near red quad spans x from -1 to 0.5 at z 0.5 and the far blue quad x from -0.5 to 1 at z -0.5; both span y
    ///     from -1 to 1. Each is its own node with one primitive, in the requested node order.
    /// </summary>
    /// <param name="nearFirst">Whether the near node is node zero.</param>
    /// <returns>The document.</returns>
    private static ModelDocument Document(bool nearFirst)
    {
        SceneMaterial[] materials =
        [
            new("near", new Vector4(1, 0, 0, 1), doubleSided: true),
            new("far", new Vector4(0, 0, 1, 1), doubleSided: true)
        ];
        SceneMesh[] meshes = [new("near", [Quad("near", -1, .5f, .5f, 0)]), new("far", [Quad("far", -.5f, 1, -.5f, 1)])];
        SceneNode[] nodes = nearFirst
            ? [new("near", Matrix4x4.Identity, meshIndex: 0), new("far", Matrix4x4.Identity, meshIndex: 1)]
            : [new("far", Matrix4x4.Identity, meshIndex: 1), new("near", Matrix4x4.Identity, meshIndex: 0)];
        return new ModelDocument("inspection probe", nearFirst ? "near first" : "far first",
            [new SceneDefinition("scene", [0, 1])], nodes, meshes, materials, [], []);
    }

    /// <summary>One unit-tall quad facing +Z between two x values at one depth.</summary>
    /// <param name="id">The primitive name.</param>
    /// <param name="left">The left x.</param>
    /// <param name="right">The right x.</param>
    /// <param name="z">The depth coordinate.</param>
    /// <param name="material">The material index.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Quad(string id, float left, float right, float z, int material)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(left, -1, z), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(right, -1, z), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(right, 1, z), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(left, 1, z), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        return new ScenePrimitive(id, vertices, [0, 1, 2, 0, 2, 3], material);
    }
}
