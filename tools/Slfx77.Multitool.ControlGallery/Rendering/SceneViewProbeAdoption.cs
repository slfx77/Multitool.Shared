// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Adopts the same content twice in one actual view and checks the reuse and timing a host can read.</summary>
/// <remarks>
///     The main view has already adopted the same fixture on the window's device, so this view's first adoption, ordinal
///     1, must already be warm, and its second must compile no shader and create no pipeline. Shared's passes read their
///     bytecode from the <c>neutral</c> pack and never ask the compiler, so each adoption must show its bytecode as pack
///     entries served and fail none, and the second must read no pack again. Both adoptions must be reported once
///     each, in order, with phases that add up to the request-to-present span, and the view's frame statistics, kept
///     across the two viewports, must count frames for both.
/// </remarks>
internal sealed class SceneViewProbeAdoption
{
    private readonly SceneViewProbe _probe;
    private readonly List<NativeSceneAdoptionTiming> _timings = [];

    /// <summary>Borrows the explicit owner without acquiring another native or source lifetime.</summary>
    /// <param name="probe">Existing window-owned probe context.</param>
    internal SceneViewProbeAdoption(SceneViewProbe probe)
    {
        _probe = probe;
    }

    /// <summary>Runs both adoptions in a fresh view and records every observation before asserting it.</summary>
    /// <param name="holder">Actual secondary view slot.</param>
    internal async Task RunAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        view.AdoptionTimed += OnAdoptionTimed;
        try
        {
            var first = _probe.NewSource("adoption-first");
            _probe.Require(await _probe.OpenAsync(view, first), "first adoption attached");
            await _probe.SizeAsync(view, 256);
            await _probe.PresentedAsync(view, first);
            await _probe.WaitAsync(() => _timings.Count >= 1, "first adoption reported");
            var shaders = ShaderCompiler.CacheStatistics;
            var pipelines = _probe.PipelineLibraryStatistics;
            var second = _probe.NewSource("adoption-second");
            _probe.Require(await _probe.OpenAsync(view, second), "second adoption attached");
            await _probe.SizeAsync(view, 256);
            await _probe.PresentedAsync(view, second);
            await _probe.WaitAsync(() => _timings.Count >= 2, "second adoption reported");
            var shadersAfter = ShaderCompiler.CacheStatistics;
            var pipelinesAfter = _probe.PipelineLibraryStatistics;
            var frames = view.FrameStatistics.Read();
            WriteEvidence(frames);
            CheckReports(view);
            _probe.Require(_timings[0].ShaderCompilations == 0,
                "ordinal 1 of a second view on a used device compiles no shader");
            _probe.Require(shadersAfter.Compilations == shaders.Compilations && _timings[1].ShaderCompilations == 0,
                "second adoption compiles no shader");
            _probe.Require(_timings.TrueForAll(static timing => timing.ShaderPackEntriesServed > 0 &&
                                                                timing.ShaderPackFailures == 0),
                "both adoptions take their bytecode from shader packs without a failure");
            _probe.Require(_timings[1].ShaderPacksRead == 0, "second adoption reads no pack again");
            _probe.Require(pipelinesAfter.Pipelines == pipelines.Pipelines &&
                           pipelinesAfter.PipelineHits > pipelines.PipelineHits && _timings[1].PipelinesCreated == 0 &&
                           _timings[1].PipelinesReused > 0, "second adoption reuses the device's pipelines");
            _probe.Require(frames.FrameCount >= 2 && frames.RecordedFrameCount >= 2 &&
                           frames.InputLatencyCount == 0, "view frame statistics count frames of both adoptions");
        }
        finally
        {
            view.AdoptionTimed -= OnAdoptionTimed;
        }
    }

    /// <summary>Requires exactly two ordered reports whose contiguous phases add up to their request-to-present span.</summary>
    /// <param name="view">The view whose current request is the second adoption.</param>
    private void CheckReports(NativeSceneView view)
    {
        _probe.Require(_timings.Count == 2 && _timings[0].Ordinal == 1 && _timings[1].Ordinal == 2 &&
                       _timings[0].RequestIdentity != _timings[1].RequestIdentity &&
                       _timings[1].RequestIdentity == view.Snapshot.RequestIdentity,
            "each adoption reported once, in order, for its own request");
        foreach (var timing in _timings)
        {
            double[] phases =
            [
                timing.AdmissionMilliseconds, timing.RetirementMilliseconds, timing.PreparationMilliseconds,
                timing.FramingMilliseconds, timing.LoadMilliseconds, timing.DeviceResourcesMilliseconds,
                timing.FirstFrameMilliseconds
            ];
            var span = (timing.PresentedTimestamp - timing.RequestedTimestamp) * 1000d / Stopwatch.Frequency;
            _probe.Require(timing.RequestedTimestamp > 0 && timing.PresentedTimestamp >= timing.RequestedTimestamp &&
                           phases.All(static phase => double.IsFinite(phase) && phase >= 0) &&
                           Math.Abs(timing.TotalMilliseconds - span) < 0.001,
                "adoption " + timing.Ordinal + " phases are contiguous and non-negative");
        }
    }

    /// <summary>Writes both reports and the view's frame window to the trace before any assertion can stop the run.</summary>
    /// <param name="frames">The view's frame statistics after the second adoption presented.</param>
    private void WriteEvidence(NativeViewportFrameStatisticsSnapshot frames)
    {
        foreach (var timing in _timings)
        {
            _probe.Trace.Write("adoption-timing", new JsonObject
            {
                ["ordinal"] = timing.Ordinal, ["request"] = timing.RequestIdentity,
                ["totalMilliseconds"] = timing.TotalMilliseconds,
                ["deviceResourcesMilliseconds"] = timing.DeviceResourcesMilliseconds,
                ["firstFrameMilliseconds"] = timing.FirstFrameMilliseconds,
                ["shaderCompilations"] = timing.ShaderCompilations, ["shaderCacheHits"] = timing.ShaderCacheHits,
                ["shaderPacksRead"] = timing.ShaderPacksRead,
                ["shaderPackEntriesServed"] = timing.ShaderPackEntriesServed,
                ["shaderPackFailures"] = timing.ShaderPackFailures,
                ["pipelinesCreated"] = timing.PipelinesCreated, ["pipelinesReused"] = timing.PipelinesReused
            });
        }

        _probe.Trace.Write("adoption-frames", new JsonObject
        {
            ["frames"] = frames.FrameCount, ["recorded"] = frames.RecordedFrameCount,
            ["longestIntervalMilliseconds"] = frames.LongestIntervalMilliseconds, ["stalls"] = frames.StallCount
        });
    }

    /// <summary>Collects a report; assertions run outside the view's contained observer callback.</summary>
    /// <param name="sender">The observed view.</param>
    /// <param name="timing">The completed adoption.</param>
    private void OnAdoptionTimed(object? sender, NativeSceneAdoptionTiming timing)
    {
        _timings.Add(timing);
    }
}
