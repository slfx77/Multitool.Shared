using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Real D3D12 readbacks and Windows preparation controls for the trilinear display slice.</summary>
/// <remarks>
///     This bounded front-facing gate does not qualify later anisotropy or grazing-angle world acceptance. Captures
///     carry independent literal checker and coverage expectations; off controls must disagree. Source PNGs, samplers
///     and geometry remain immutable. The existing world probe owns its window; this stage uses no physical input.
/// </remarks>
internal static class WorldViewerProbeSceneSampling
{
    private const int OutputSize = 64;
    private const long Megabyte = 1024 * 1024;

    /// <summary>Runs actual preparation and serialized public capture checks, with exact returned report association.</summary>
    /// <param name="trace">The current new receipt; associated PNG files are also created without overwriting.</param>
    /// <returns>Completion only after capture resources retire.</returns>
    internal static async Task CheckAsync(WorldViewerProbeTrace trace)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = lifetime.Token;
        await CheckPreparationAsync(trace, token);
        await using var capture = new NativeSceneCapture();
        var checker = Document("checker", Image(128, false), SceneAlphaMode.Opaque);
        var original = checker.Images[0].CopyContent();
        // Hold the first source acquisition while it owns the serialization gate, so later calls really are queued.
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var offTask = capture.CaptureWithReportAsync(async acquireToken =>
        {
            entered.SetResult(true);
            await release.Task.WaitAsync(acquireToken);
            return Input(checker);
        }, Request(false), token);
        await entered.Task.WaitAsync(token);
        var onTask = capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)), Request(true), token);
        var queuedAcquired = false;
        var queuedCanceled = false;
        using (var queuedCancellation = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            try
            {
                var canceledTask = capture.CaptureWithReportAsync(_ =>
                {
                    queuedAcquired = true;
                    return Task.FromResult(Input(checker));
                }, Request(true), queuedCancellation.Token);
                await queuedCancellation.CancelAsync();
                try { await canceledTask; }
                catch (OperationCanceledException) { queuedCanceled = true; }
            }
            finally { release.TrySetResult(true); }
        }
        await Task.WhenAll(offTask, onTask);
        var off = await offTask;
        var on = await onTask;
        var onDeviation = MaximumCheckerDeviation(on.Image);
        var offDeviation = MaximumCheckerDeviation(off.Image);
        trace.Check("scene-distance-checker-readback", onDeviation <= 24 && offDeviation > 24,
            $"onWorst={onDeviation}; offWorst={offDeviation}; expectedSrgb=188; bound=24");
        trace.Check("scene-distance-queued-capture-report-identity",
            !off.DisplayFiltering.Filtering.FiltersDistance && on.DisplayFiltering.Filtering.FiltersDistance &&
            on.DisplayFiltering is { FilteredImageCount: 1, IsTextureAdmissionComplete: true },
            JsonSerializer.Serialize(on.DisplayFiltering));
        trace.Check("scene-distance-queued-cancellation-before-acquisition", queuedCanceled && !queuedAcquired);
        await SaveAsync(trace, "checker-off", off.Image, token);
        await SaveAsync(trace, "checker-on", on.Image, token);

        var cutout = Document("cutout", Image(128, true), SceneAlphaMode.Mask);
        var cutoutOff = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(cutout)), Request(false), token);
        var cutoutOn = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(cutout)), Request(true), token);
        var coverage = GreenCoverage(cutoutOn.Image);
        var controlCoverage = GreenCoverage(cutoutOff.Image);
        trace.Check("scene-distance-cutout-readback", Math.Abs(coverage - .25) <= .05 &&
            Math.Abs(controlCoverage - .25) > .05,
            $"onCoverage={coverage}; offCoverage={controlCoverage}; target=0.25; bound=0.05");
        await SaveAsync(trace, "cutout-off", cutoutOff.Image, token);
        await SaveAsync(trace, "cutout-on", cutoutOn.Image, token);

        var enlarged = Document("magnified", Image(2, false), SceneAlphaMode.Opaque);
        var enlargedOff = await capture.CaptureAsync(_ => Task.FromResult(Input(enlarged)), Request(false), token);
        var enlargedOn = await capture.CaptureAsync(_ => Task.FromResult(Input(enlarged)), Request(true), token);
        trace.Check("scene-distance-point-magnification-exact",
            enlargedOff.Pixels.Span.SequenceEqual(enlargedOn.Pixels.Span));
        var pixelFallback = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)),
            Request(true, 128 * 128 * 4), token);
        trace.Check("scene-distance-pixel-budget-fallback", pixelFallback.DisplayFiltering is
            { PixelBudgetImageCount: 1, FilteredImageCount: 0, GeneratedPixelBytes: 0 },
            JsonSerializer.Serialize(pixelFallback.DisplayFiltering));
        var declaredBudget = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)),
            Request(false, textureBytes: 256 * 1024), token);
        // Budget fallback keeps declared levels but still uses the requested filtered sampler. An explicit
        // pixel-capped filtered base-only graph is its pixel oracle; Declared point minification is not.
        var filteredBase = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)),
            Request(true, 128 * 128 * 4, textureBytes: 256 * 1024), token);
        var textureFallback = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)),
            Request(true, textureBytes: 256 * 1024), token);
        trace.Check("scene-distance-native-texture-budget-fallback", textureFallback.DisplayFiltering is
            { TextureBudgetImageCount: 1, FilteredImageCount: 0, ExtraTextureBytes: 0, ExtraStagingBytes: 0 } &&
            !declaredBudget.DisplayFiltering.Filtering.FiltersDistance &&
            declaredBudget.DisplayFiltering.IsTextureAdmissionComplete &&
            filteredBase.DisplayFiltering is { PixelBudgetImageCount: 1, TextureBudgetImageCount: 0, GeneratedPixelBytes: 0 } &&
            filteredBase.Image.Pixels.Span.SequenceEqual(textureFallback.Image.Pixels.Span),
            JsonSerializer.Serialize(textureFallback.DisplayFiltering));

        var borderPixels = Solid(64, 0, 255, 0);
        for (var y = 0; y < 64; y++)
        {
            for (var x = 0; x < 64; x++)
            {
                if (x != 0 && x != 63 && y != 0 && y != 63) continue;
                var offset = (y * 64 + x) * 4;
                borderPixels[offset] = 255;
                borderPixels[offset + 1] = 0;
            }
        }
        var border = new SceneImage("red border", PngExporter.WritePngToMemory(64, 64, borderPixels));
        var windowed = Document("windowed", border, SceneAlphaMode.Opaque, lowUv: 1f / 64, highUv: 62.5f / 64);
        // Explicit identity keeps the same coordinates but conservatively vetoes inference: an independent control.
        var whole = Document("window control", border, SceneAlphaMode.Opaque, lowUv: 1f / 64,
            highUv: 62.5f / 64, identityTransform: true);
        var windowOn = await capture.CaptureAsync(_ => Task.FromResult(Input(windowed)), Request(true, size: 8), token);
        var windowControl = await capture.CaptureAsync(_ => Task.FromResult(Input(whole)), Request(true, size: 8), token);
        var excess = MaximumRed(windowOn);
        var controlExcess = MaximumRed(windowControl);
        trace.Check("scene-distance-inset-border-readback", excess < 4 && controlExcess >= 4,
            $"insetRedExcess={excess}; identityTransformControl={controlExcess}; boundExclusive=4");
        await SaveAsync(trace, "inset-on", windowOn, token);
        await SaveAsync(trace, "inset-control", windowControl, token);
        trace.Check("scene-distance-source-document-unchanged", original.AsSpan().SequenceEqual(checker.Images[0].CopyContent()) &&
            checker.Samplers[0].MinFilter == SceneTextureFilter.Nearest && checker.Images[0].MipLevels.Count == 0);

        var failed = false;
        try
        {
            await capture.CaptureWithReportAsync(_ => Task.FromException<NativeSceneInput>(
                new InvalidDataException("injected D1 source failure")), Request(true), token);
        }
        catch (InvalidDataException exception) when (exception.Message == "injected D1 source failure") { failed = true; }
        var acquired = false;
        var canceled = false;
        using (var cancellation = new CancellationTokenSource())
        {
            await cancellation.CancelAsync();
            try
            {
                await capture.CaptureWithReportAsync(_ =>
                {
                    acquired = true;
                    return Task.FromResult(Input(checker));
                }, Request(true), cancellation.Token);
            }
            catch (OperationCanceledException) { canceled = true; }
        }
        var recovered = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(checker)), Request(false), token);
        trace.Check("scene-distance-failure-pre-cancellation-return-no-stale-report", failed && canceled && !acquired &&
            !recovered.DisplayFiltering.Filtering.FiltersDistance && recovered.Image.Pixels.Span.SequenceEqual(off.Image.Pixels.Span));
        await WorldViewerProbeSceneComponents.CheckAsync(trace, capture, token);
        trace.Skip("scene-distance-anisotropy-acceptance", "Run the separately bounded anisotropy gate; the historical D1 itinerary does not qualify it.");
    }

    /// <summary>Runs only the new anisotropy readbacks in a fresh bounded capture owner, without repeating the older D1 itinerary.</summary>
    /// <param name="trace">The current new receipt; two new point-reference PNGs are bounded evidence.</param>
    /// <returns>Completion only after the capture and every source/native owner retire.</returns>
    internal static async Task CheckAnisotropyAsync(WorldViewerProbeTrace trace)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await using var capture = new NativeSceneCapture();
        await CheckAnisotropyAsync(trace, capture, lifetime.Token);
    }

    /// <summary>Compares actual native anisotropic point fetches against independent hardware point and linear-magnification controls.</summary>
    /// <remarks>These are new source-prepared gates, not a claim that a native capture has run. Full world/frame-cost acceptance stays separate.</remarks>
    private static async Task CheckAnisotropyAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        CancellationToken token)
    {
        var rgba = new byte[4 * 4 * 4];
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                var offset = (y * 4 + x) * 4;
                rgba[offset] = (byte)(x * 61 + 7);
                rgba[offset + 1] = (byte)(y * 59 + 11);
                rgba[offset + 2] = (byte)((x + 3 * y) * 17 + 13);
                rgba[offset + 3] = (byte)(((x + y) & 1) == 0 ? 255 : 64);
            }
        }
        var image = new SceneImage("independent RGBA texels", PngExporter.WritePngToMemory(4, 4, rgba));
        SceneTextureWrap[] wraps = [SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat];
        foreach (var u in wraps)
        {
            foreach (var v in wraps)
            {
                foreach (var neighborhood in new[] { -1, 0, 1 })
                {
                    var source = new SceneSampler(u, v, SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
                    // Negative tiles, texel centers/boundaries and both nearby sides of hardware footprint ties.
                    // The lattice crosses exact binary ties; its shifted copies discriminate member-selection precision.
                    var origin = -2.125f + neighborhood / 65536f;
                    var document = Document("point-addressing", image, SceneAlphaMode.Mask, identityTransform: true,
                        sampler: source, uvExtent: new Vector2(6), uvOrigin: new Vector2(origin));
                    var point = await capture.CaptureAsync(_ => Task.FromResult(Input(document)), AnisotropyRequest(1), token);
                    var actual = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(document)), AnisotropyRequest(16), token);
                    trace.Check($"scene-anisotropy-point-address-{u}-{v}-{neighborhood}", point.Pixels.Span.SequenceEqual(actual.Image.Pixels.Span) &&
                        actual.DisplayFiltering.EffectiveMaximumAnisotropy.TryGetValue(0, out var effective) && effective == 16 &&
                        actual.DisplayFiltering.PointMagnificationFallbackSamplerCount == 0,
                        JsonSerializer.Serialize(actual.DisplayFiltering));
                    if (u == SceneTextureWrap.Repeat && v == SceneTextureWrap.Repeat && neighborhood == 0)
                    {
                        await SaveAsync(trace, "anisotropy-point-reference", point, token);
                        await SaveAsync(trace, "anisotropy-point-actual", actual.Image, token);
                    }
                }
            }
        }

        var checker = Image(8, false);
        foreach (var span in new[] { 7.984375f, 8f, 8.015625f })
        {
            var nearest = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
            var document = Document("threshold", checker, SceneAlphaMode.Opaque, identityTransform: true,
                sampler: nearest, uvExtent: new Vector2(span), uvOrigin: new Vector2(.03125f));
            var actual = await capture.CaptureAsync(_ => Task.FromResult(Input(document)), AnisotropyRequest(16), token);
            var reference = span <= 8f ? document : Document("linear-minification-control", checker,
                SceneAlphaMode.Opaque, identityTransform: true, sampler: nearest with { MagFilter = SceneTextureFilter.Linear },
                uvExtent: new Vector2(span), uvOrigin: new Vector2(.03125f));
            var oracle = await capture.CaptureAsync(_ => Task.FromResult(Input(reference)),
                AnisotropyRequest(span <= 8f ? 1 : 16), token);
            trace.Check($"scene-anisotropy-footprint-{span}", actual.Pixels.Span.SequenceEqual(oracle.Pixels.Span),
                "Unclamped base footprint just below/at/above one; hardware N=1 point or ordinary linear-magnification anisotropic control.");
        }
        foreach (var maximum in new[] { 2, 4, 8, 16 })
        {
            var pointSampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.MirroredRepeat,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
            var pointDocument = Document("mixed-footprint", checker, SceneAlphaMode.Opaque, identityTransform: true,
                sampler: pointSampler, uvExtent: new Vector2(16, .25f));
            var linearDocument = Document("mixed-footprint-hardware-control", checker, SceneAlphaMode.Opaque,
                identityTransform: true, sampler: pointSampler with { MagFilter = SceneTextureFilter.Linear },
                uvExtent: new Vector2(16, .25f));
            var actual = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(pointDocument)), AnisotropyRequest(maximum), token);
            var oracle = await capture.CaptureAsync(_ => Task.FromResult(Input(linearDocument)), AnisotropyRequest(maximum), token);
            trace.Check($"scene-anisotropy-mixed-axis-{maximum}", actual.Image.Pixels.Span.SequenceEqual(oracle.Pixels.Span) &&
                actual.DisplayFiltering.EffectiveMaximumAnisotropy.TryGetValue(0, out var effective) && effective == maximum,
                "The long axis minifies while the short axis magnifies; never select point using anisotropy-adjusted LOD.");
        }
        var precise = Document("anisotropy-precision-fallback", PrecisionImage(token), SceneAlphaMode.Opaque);
        var preciseReference = await capture.CaptureAsync(_ => Task.FromResult(Input(precise)), Request(false), token);
        var preciseActual = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(precise)), AnisotropyRequest(16), token);
        trace.Check("scene-anisotropy-high-precision-keeps-declared", preciseActual.DisplayFiltering.FloatImageCount == 1 &&
            preciseActual.DisplayFiltering.DeclaredSamplerCount == 1 &&
            !preciseActual.DisplayFiltering.EffectiveMaximumAnisotropy.ContainsKey(0) &&
            preciseActual.Image.Pixels.Span.SequenceEqual(preciseReference.Pixels.Span),
            JsonSerializer.Serialize(preciseActual.DisplayFiltering));
        var authored = Document("authored-unspecified", checker, SceneAlphaMode.Opaque, identityTransform: true,
            sampler: new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
                SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear)
                { Anisotropy = new SceneTextureAnisotropy() });
        var authoredActual = await capture.CaptureWithReportAsync(_ => Task.FromResult(Input(authored)), Request(false), token);
        trace.Check("scene-anisotropy-unspecified-source-is-not-authored-sixteen",
            authoredActual.DisplayFiltering.RequestedAuthoredAnisotropy.TryGetValue(0, out var sourceMaximum) && sourceMaximum is null &&
            authoredActual.DisplayFiltering.EffectiveMaximumAnisotropy.TryGetValue(0, out var nativeMaximum) && nativeMaximum == 16,
            JsonSerializer.Serialize(authoredActual.DisplayFiltering));
        trace.Skip("scene-anisotropy-world-frame-cost", "Default-shader component gates do not establish game-world/frame-cost acceptance or custom point-anisotropy parity.");
    }

    /// <summary>Requests only the existing single-sample bounded capture with an explicit implemented display maximum.</summary>
    private static NativeSceneCaptureRequest AnisotropyRequest(int maximum)
    {
        var request = Request(true);
        return new NativeSceneCaptureRequest(request.Width, request.Height, request.Appearance)
        {
            Limits = request.Limits,
            Preparation = new NativeScenePreparationOptions(request.Preparation.MaximumSampleBytes,
                request.Preparation.MaximumEncodedImageBytes, request.Preparation.MaximumPixelBytes)
                { DisplayFiltering = NativeSceneDisplayFiltering.FilteredDistance(maximum) }
        };
    }

    /// <summary>Exercises the public presenter's ownership and synchronous state-change reentrancy without a model/GPU load.</summary>
    /// <param name="graphics">The window-owned graphics retained until every presenter retires.</param>
    /// <param name="trace">The source-bound native probe receipt.</param>
    internal static async Task CheckPresenterOwnershipAsync(Direct3D12Graphics graphics, WorldViewerProbeTrace trace)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = lifetime.Token;
        var firstSource = new GatedMissingContent(token);
        var nextSource = new GatedMissingContent(token);
        nextSource.Release.TrySetResult(true);
        await using (var presenter = new NativeWorldScenePresenter(graphics))
        {
            var first = presenter.SetPresentationAsync(Presentation("old", firstSource), token);
            await firstSource.Entered.Task.WaitAsync(token);
            Task<bool>? reentrant = null;
            // <summary>Requests filtering off during the requested presentation preparation when no reentrant task has yet been recorded.</summary>
            // <param name="sender">The unused event sender.</param>
            // <param name="args">The unused state-change arguments.</param>
            void Reenter(object? sender, EventArgs args)
            {
                if (reentrant is not null || presenter.Presentation?.Entry.Id != "requested" || !presenter.IsPreparing) return;
                reentrant = presenter.SetFilterDistantTexturesAsync(false);
            }
            presenter.StateChanged += Reenter;
            try
            {
                var next = presenter.SetPresentationAsync(Presentation("requested", nextSource), token);
                trace.Check("scene-distance-presenter-replacement-waits-source", !next.IsCompleted && nextSource.Calls == 0);
                firstSource.Release.TrySetResult(true);
                await Task.WhenAll(first, next).WaitAsync(token);
                if (reentrant is not null) await reentrant.WaitAsync(token);
                trace.Check("scene-distance-presenter-reentrant-requested-identity", reentrant is not null &&
                    presenter.Presentation?.Entry.Id == "requested" && !presenter.FilterDistantTextures &&
                    firstSource.Calls == 1 && nextSource.Calls == 1 && firstSource.Active == 0 && nextSource.Active == 0,
                    $"firstCalls={firstSource.Calls}; requestedCalls={nextSource.Calls}; requested={presenter.Presentation?.Entry.Id}");
            }
            finally
            {
                presenter.StateChanged -= Reenter;
                firstSource.Release.TrySetResult(true);
                nextSource.Release.TrySetResult(true);
            }
        }

        var clearSource = new GatedMissingContent(token);
        var disposeSource = new GatedMissingContent(token);
        var owner = new NativeWorldScenePresenter(graphics);
        try
        {
            var first = owner.SetPresentationAsync(Presentation("clear", clearSource), token);
            await clearSource.Entered.Task.WaitAsync(token);
            var clear = owner.ClearAsync();
            trace.Check("scene-distance-presenter-clear-waits-source", !clear.IsCompleted && clearSource.Active == 1);
            clearSource.Release.TrySetResult(true);
            await Task.WhenAll(first, clear).WaitAsync(token);
            trace.Check("scene-distance-presenter-clear-drained", owner.Presentation is null && clearSource.Active == 0);
            var next = owner.SetPresentationAsync(Presentation("dispose", disposeSource), token);
            await disposeSource.Entered.Task.WaitAsync(token);
            var disposal = owner.DisposeAsync().AsTask();
            trace.Check("scene-distance-presenter-dispose-waits-source", !disposal.IsCompleted && disposeSource.Active == 1);
            disposeSource.Release.TrySetResult(true);
            await Task.WhenAll(next, disposal).WaitAsync(token);
            var rejected = false;
            try { await owner.SetFilterDistantTexturesAsync(false); }
            catch (ObjectDisposedException) { rejected = true; }
            trace.Check("scene-distance-presenter-dispose-drained", rejected && disposeSource.Active == 0);
        }
        finally
        {
            clearSource.Release.TrySetResult(true);
            disposeSource.Release.TrySetResult(true);
            await owner.DisposeAsync();
        }
    }

    /// <summary>Checks filtering-limit notes, host status and notification on the window's mounted native presenter.</summary>
    /// <param name="presenter">The adopted, mounted presenter; this stage replaces its presentation.</param>
    /// <param name="trace">The source-bound receipt; no extra capture or PNG is created.</param>
    /// <param name="statusMatches">Reads the actual host status, matching the note or an empty line for null.</param>
    /// <returns>Completion after a clean replacement has presented.</returns>
    internal static async Task CheckPresenterFilteringNotesAsync(NativeWorldScenePresenter presenter,
        WorldViewerProbeTrace trace, Func<WorldSceneNote?, bool> statusMatches)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = lifetime.Token;
        var fallback = new GatedMissingContent(token,
            Document("filtering limitation", PrecisionImage(token), SceneAlphaMode.Opaque));
        var healthy = new GatedMissingContent(token,
            Document("filtering replacement", Image(8, false), SceneAlphaMode.Opaque));
        // <summary>Reads the first current presenter note with the distant-filtering status key.</summary>
        // <returns>The filtering note, or null when that status is absent.</returns>
        WorldSceneNote? CurrentNote() => presenter.Notes.FirstOrDefault(
            static note => note.Key == "WorldScene.DistantFilteringStatus");
        var hadLimitation = CurrentNote() is not null;
        var warningChanges = 0;
        var removalChanges = 0;
        // <summary>Counts transitions between presence and absence of the current filtering note without counting unchanged notifications.</summary>
        // <param name="sender">The unused event sender.</param>
        // <param name="args">The unused state-change arguments.</param>
        void ObserveNotes(object? sender, EventArgs args)
        {
            var hasLimitation = CurrentNote() is not null;
            if (hasLimitation == hadLimitation) return;
            if (hasLimitation) warningChanges++;
            else removalChanges++;
            hadLimitation = hasLimitation;
        }

        // <summary>Polls for a ready current presented scene whose filtering report, note and host status match the requested partial-filtering or cleared state.</summary>
        // <param name="partial">Whether to require the completed float-image filtering warning instead of absent filtering state.</param>
        // <returns>The probe wait result; the captured lifetime token is checked on each poll.</returns>
        Task<bool> WaitForDisplayAsync(bool partial) => WorldViewerProbeWindow.WaitUntilAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            var snapshot = presenter.SceneView.Snapshot;
            var note = CurrentNote();
            return presenter is { IsReady: true, IsPreparing: false } &&
                   snapshot is { State: NativeSceneViewState.Presented, IsSourceCurrent: true, Document: not null } &&
                   (partial
                       ? snapshot.DisplayFiltering is { IsTextureAdmissionComplete: true, FloatImageCount: 1,
                             Filtering: { FiltersDistance: true } } && note is { Kind: WorldSceneNoteKind.Warning } &&
                         statusMatches(note)
                       : snapshot.DisplayFiltering is null && note is null && statusMatches(null));
        });

        presenter.StateChanged += ObserveNotes;
        try
        {
            var loading = presenter.SetPresentationAsync(Presentation("filtering-note-fallback", fallback), token);
            await fallback.Entered.Task.WaitAsync(token);
            // S2 may retain an older host warning during preparation to avoid flicker; only the new Notes are tested here.
            trace.Check("scene-distance-limitation-not-published-during-source-read",
                fallback.Active == 1 && presenter.IsPreparing && CurrentNote() is null && warningChanges == 0);
            fallback.Release.TrySetResult(true);
            var adopted = await loading.WaitAsync(token);
            var shown = await WaitForDisplayAsync(true);
            trace.Check("scene-distance-limitation-current-completed-warning-and-status",
                adopted && shown && presenter.Presentation?.Entry.Id == "filtering-note-fallback" && warningChanges > 0);

            var removalsBefore = removalChanges;
            var off = await presenter.SetFilterDistantTexturesAsync(false).WaitAsync(token);
            var declared = await WaitForDisplayAsync(false);
            trace.Check("scene-distance-limitation-off-clears-note-status-and-notifies",
                off && declared && removalChanges > removalsBefore);

            var warningsBefore = warningChanges;
            var on = await presenter.SetFilterDistantTexturesAsync(true).WaitAsync(token);
            var filtered = await WaitForDisplayAsync(true);
            trace.Check("scene-distance-limitation-on-republishes-note-status-and-notifies",
                on && filtered && warningChanges > warningsBefore);

            removalsBefore = removalChanges;
            await presenter.ClearAsync().WaitAsync(token);
            var cleared = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            {
                token.ThrowIfCancellationRequested();
                return !presenter.IsPreparing && CurrentNote() is null && statusMatches(null);
            });
            trace.Check("scene-distance-limitation-clear-removes-note-status-and-notifies",
                cleared && presenter.Presentation is null && presenter.SceneView.Snapshot.RequestIdentity == 0 &&
                removalChanges > removalsBefore);

            healthy.Release.TrySetResult(true);
            var replaced = await presenter.SetPresentationAsync(Presentation("filtering-note-healthy", healthy), token)
                .WaitAsync(token);
            var clean = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            {
                token.ThrowIfCancellationRequested();
                return presenter is { IsReady: true, IsPreparing: false } &&
                       presenter.SceneView.Snapshot is { State: NativeSceneViewState.Presented, IsSourceCurrent: true,
                           DisplayFiltering: { IsTextureAdmissionComplete: true, FloatImageCount: 0 } } &&
                       CurrentNote() is null && statusMatches(null);
            });
            trace.Check("scene-distance-limitation-clean-replacement-has-no-stale-note",
                replaced && clean && presenter.Presentation?.Entry.Id == "filtering-note-healthy");
        }
        finally
        {
            presenter.StateChanged -= ObserveNotes;
            fallback.Release.TrySetResult(true);
            healthy.Release.TrySetResult(true);
        }
    }

    /// <summary>Separately proves entry-time native clear and superseded clear drainage of an older source read.</summary>
    /// <param name="presenter">The window's already prepared presenter; this control replaces its presentation.</param>
    /// <param name="trace">The source-bound native probe receipt.</param>
    internal static async Task CheckPresenterNativeClearAsync(NativeWorldScenePresenter presenter,
        WorldViewerProbeTrace trace)
    {
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = lifetime.Token;
        var previous = presenter.SceneView.Snapshot;
        if (previous.RequestIdentity == 0 || previous.Document is null || !previous.IsSourceCurrent)
            throw new InvalidOperationException("The native-clear control requires a real prepared scene.");
        var later = new GatedMissingContent(token,
            Document("native clear replacement", Image(8, false), SceneAlphaMode.Opaque));
        var reentrant = new TaskCompletionSource<Task<bool>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reentered = false;
        // <summary>On the first state change with no presentation, records reentry and publishes the task for a later replacement presentation.</summary>
        // <param name="sender">The unused event sender.</param>
        // <param name="args">The unused state-change arguments.</param>
        void ReenterAfterClearCapture(object? sender, EventArgs args)
        {
            if (reentered || presenter.Presentation is not null) return;
            reentered = true;
            reentrant.SetResult(presenter.SetPresentationAsync(Presentation("native-clear-later", later), token));
        }
        presenter.StateChanged += ReenterAfterClearCapture;
        try
        {
            // No replacement has canceled the old source token: Clear itself captures this live native request.
            var clear = presenter.ClearAsync();
            trace.Check("scene-distance-clear-captures-old-native-before-queued-ui",
                previous.IsSourceCurrent && presenter.SceneView.Snapshot.RequestIdentity == 0);
            await clear.WaitAsync(token);
            var next = await reentrant.Task.WaitAsync(token);
            await later.Entered.Task.WaitAsync(token);
            trace.Check("scene-distance-clear-drains-old-native-without-waiting-later-source",
                later.Active == 1 && !next.IsCompleted &&
                presenter.SceneView.Snapshot.RequestIdentity == 0 &&
                presenter.SceneView.Snapshot.RetainedCleanupFailures == 0);
            later.Release.TrySetResult(true);
            var adopted = await next.WaitAsync(token);
            var current = presenter.SceneView.Snapshot;
            trace.Check("scene-distance-obsolete-clear-preserves-new-native-adoption",
                adopted && current.RequestIdentity != 0 && current.RequestIdentity != previous.RequestIdentity &&
                current.IsSourceCurrent && current.Document is not null && current.RetainedCleanupFailures == 0 &&
                presenter.Presentation?.Entry.Id == "native-clear-later");
        }
        finally
        {
            presenter.StateChanged -= ReenterAfterClearCapture;
            later.Release.TrySetResult(true);
        }

        // Replacement may itself retire the graph above. This second case claims only prior-source drainage.
        var earlier = new GatedMissingContent(token);
        var newest = new GatedMissingContent(token);
        try
        {
            var first = presenter.SetPresentationAsync(Presentation("source-clear-earlier", earlier), token);
            await earlier.Entered.Task.WaitAsync(token);
            var clear = presenter.ClearAsync();
            var next = presenter.SetPresentationAsync(Presentation("source-clear-newest", newest), token);
            trace.Check("scene-distance-superseded-clear-waits-prior-source", !clear.IsCompleted && earlier.Active == 1);
            earlier.Release.TrySetResult(true);
            await clear.WaitAsync(token);
            await newest.Entered.Task.WaitAsync(token);
            trace.Check("scene-distance-superseded-clear-excludes-later-source",
                earlier.Active == 0 && newest.Active == 1 && !next.IsCompleted &&
                presenter.Presentation?.Entry.Id == "source-clear-newest");
            newest.Release.TrySetResult(true);
            await Task.WhenAll(first, next).WaitAsync(token);
        }
        finally
        {
            earlier.Release.TrySetResult(true);
            newest.Release.TrySetResult(true);
            await presenter.ClearAsync();
        }
    }

    /// <summary>Declares one genuine composition source read; a missing model avoids layout or native preparation.</summary>
    private static WorldScenePresentation Presentation(string identity, IWorldSceneContentProvider content)
    {
        var document = new WorldSceneDocument(new MapCoordinateSpace(identity, null, "units"), Vector3.UnitZ,
            SceneUnits.Unknown, new Bounds3(new Vector3(-1), new Vector3(1)))
        {
            Instances = [new WorldSceneInstance(1, "gated model", Matrix4x4.Identity)], Content = content
        };
        return new WorldScenePresentation(new WorldEntry(identity, identity, WorldEntryKind.Exterior,
            "ownership", WorldCapabilities.Scene3D, 1), document);
    }

    /// <summary>Ignores request cancellation but remains bounded by the independent probe lifetime.</summary>
    private sealed class GatedMissingContent(CancellationToken lifetime, ModelDocument? model = null) : IWorldSceneContentProvider
    {
        private int _calls;
        private int _active;
        internal TaskCompletionSource<bool> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>Reads the number of model-load calls with volatile visibility.</summary>
        internal int Calls => Volatile.Read(ref _calls);
        /// <summary>Reads the number of model-load calls that have entered but not yet completed their gated wait.</summary>
        internal int Active => Volatile.Read(ref _active);

        /// <summary>Counts and signals entry, then waits for explicit release under the independent probe lifetime before returning the configured model, decrementing active calls on every exit.</summary>
        /// <param name="modelKey">The unused content key; the fixture always returns its configured model.</param>
        /// <param name="cancellationToken">The deliberately ignored request token used to exercise retirement drainage.</param>
        /// <returns>The configured model, or null for the missing-content fixture.</returns>
        public async ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            Interlocked.Increment(ref _active);
            Entered.TrySetResult(true);
            try { await Release.Task.WaitAsync(lifetime); return model; }
            finally { Interlocked.Decrement(ref _active); }
        }

        /// <summary>Returns missing sprite content immediately without entering the model-load gate.</summary>
        /// <param name="spriteKey">The unused sprite key.</param>
        /// <param name="cancellationToken">The unused request token.</param>
        /// <returns>An already completed null sprite result.</returns>
        public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<DecodedImage?>(null);
    }

    /// <summary>Exercises actual Windows decoding and the production display pass before any GPU work.</summary>
    /// <param name="trace">The receipt.</param><param name="token">The bounded stage lifetime.</param>
    private static async Task CheckPreparationAsync(WorldViewerProbeTrace trace, CancellationToken token)
    {
        foreach (var first in new[] { .75f, .25f })
        {
            var image = new SceneImage("threshold witness", PngExporter.WritePngToMemory(2, 1,
                [255, 0, 255, 0, 0, 0, 255, 128]));
            SceneMaterial[] materials =
            [
                new("first", Vector4.One, new SceneTextureBinding(0, 0), alphaMode: SceneAlphaMode.Mask, alphaCutoff: first),
                new("second", Vector4.One, new SceneTextureBinding(0, 0), alphaMode: SceneAlphaMode.Mask, alphaCutoff: 1 - first)
            ];
            var document = Document("multiple cutoffs", image, SceneAlphaMode.Mask, materials: materials);
            await using var prepared = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(document)), Preparation(true), token);
            var hasChain = prepared.Pixels.TryGetDisplayMipLevels(0, out var color, out _);
            trace.Check($"scene-distance-shown-texel-first-cutoff-{first}", hasChain &&
                color[0].Pixels.Span.Slice(4, 4).SequenceEqual(new byte[] { 0, 0, 255, 128 }) &&
                prepared.Pixels.DisplayFilteringReport.MultipleCutoffImageCount == 1);
        }

        var basePixels = Solid(8, 255, 0, 0);
        var authoredPixels = Solid(4, 0, 0, 255);
        var partial = new SceneImage("authored partial", PngExporter.WritePngToMemory(8, 8, basePixels), mipLevels:
            [new SceneImageMipLevel(4, 4, PngExporter.WritePngToMemory(4, 4, authoredPixels))]);
        var partialDocument = Document("partial", partial, SceneAlphaMode.Opaque, mipSampler: true);
        await using (var prepared = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(partialDocument)), Preparation(true), token))
        {
            var hasChain = prepared.Pixels.TryGetDisplayMipLevels(0, out var color, out _);
            trace.Check("scene-distance-authored-prefix-exact", hasChain && color.Count == 4 &&
                color[0].Pixels.Span.SequenceEqual(basePixels) && color[1].Pixels.Span.SequenceEqual(authoredPixels) &&
                color[2].Pixels.Span.SequenceEqual(Solid(2, 0, 0, 255)) &&
                prepared.Pixels.DisplayFilteringReport.CompletedChainImageCount == 1);
        }

        var targetPixels = Solid(4, 0, 255, 0);
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                targetPixels[(y * 4 + x) * 4 + 3] = x is 1 or 2 && y is 1 or 2 ? (byte)255 : (byte)0;
            }
        }
        var targetDocument = Document("original target", new SceneImage("target",
            PngExporter.WritePngToMemory(4, 4, targetPixels)), SceneAlphaMode.Mask, lowUv: .25f, highUv: .749f);
        await using (var prepared = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(targetDocument)), Preparation(true), token))
        {
            var hasChain = prepared.Pixels.TryGetDisplayMipLevels(0, out var color, out _);
            var passing = hasChain ? RgbaDisplayMipChain.CountTexelsAtOrAboveAlpha(
                new DecodedImage(color[1].Width, color[1].Height, color[1].Pixels), 128, token) : -1;
            trace.Check("scene-distance-original-base-coverage-target", hasChain && passing == 1 &&
                prepared.Pixels.DisplayFilteringReport.WindowedImageCount == 1,
                $"originalPassing=4/16; firstGeneratedPassing={passing}/4");
        }

        var floatImage = PrecisionImage(token);
        var preciseDocument = Document("16 bit", floatImage, SceneAlphaMode.Opaque);
        await using var declared = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(preciseDocument)), Preparation(false), token);
        await using var filtered = await PreparedScene.CreateAsync(_ => Task.FromResult(Input(preciseDocument)), Preparation(true), token);
        trace.Check("scene-distance-float-declared-identity", filtered.Pixels.Images[0].IsLinearFloat &&
            filtered.Pixels.GetMipLevels(0, false)[0].Pixels.Span.SequenceEqual(declared.Pixels.GetMipLevels(0, false)[0].Pixels.Span) &&
            filtered.Pixels.FilteringForSampler(0) == NativeSceneDisplayFiltering.Declared &&
            filtered.Pixels.DisplayFilteringReport is { FloatImageCount: 1, FilteredImageCount: 0, GeneratedPixelBytes: 0 });
    }

    /// <summary>Uses the existing two-texel precision witness that retains declared filtering.</summary>
    private static SceneImage PrecisionImage(CancellationToken token)
    {
        byte[] precise = [0, 128, 1, 128, 2, 128, 255, 255, 3, 128, 4, 128, 5, 128, 255, 255];
        return new SceneImage("16 bit", PngExporter.Encode(new Rgba16Image(2, 1, precise), token));
    }

    /// <summary>Uses the public source-coordinate input contract.</summary>
    private static NativeSceneInput Input(ModelDocument document) => NativeSceneInput.CreateInSourceCoordinates(document, 0);

    /// <summary>Retains existing bounded budgets and varies only the explicit display policy.</summary>
    private static NativeScenePreparationOptions Preparation(bool filter, long pixels = 4 * Megabyte) =>
        new(Megabyte, (int)Megabyte, pixels)
            { DisplayFiltering = filter ? NativeSceneDisplayFiltering.Recommended : NativeSceneDisplayFiltering.Declared };

    /// <summary>Uses a literal front-facing orthographic projection and single-sample offscreen capture.</summary>
    private static NativeSceneCaptureRequest Request(bool filter, long pixels = 4 * Megabyte,
        ulong textureBytes = 4 * (ulong)Megabyte, int size = OutputSize) => new(size, size,
        new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, .1f, 10), Vector3.Zero, Vector3.UnitZ, 0, Vector3.Zero))
        { Preparation = Preparation(filter, pixels), Limits = new NativeSceneLimits(4 * (ulong)Megabyte, textureBytes, 4 * (ulong)Megabyte) };

    /// <summary>Authors a one-texel checker or independent quarter-coverage green cutout.</summary>
    private static SceneImage Image(int size, bool cutout)
    {
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var offset = (y * size + x) * 4;
                var value = (byte)(((x + y) & 1) == 0 ? 255 : 0);
                pixels[offset] = cutout ? (byte)0 : value;
                pixels[offset + 1] = cutout ? (byte)255 : value;
                pixels[offset + 2] = cutout ? (byte)0 : value;
                pixels[offset + 3] = cutout && ((x & 1) != 0 || (y & 1) != 0) ? (byte)0 : (byte)255;
            }
        }
        return new SceneImage(cutout ? "quarter cutout" : "checker", PngExporter.WritePngToMemory(size, size, pixels));
    }

    /// <summary>Creates literal solid RGBA witnesses.</summary>
    private static byte[] Solid(int size, byte red, byte green, byte blue)
    {
        var pixels = new byte[size * size * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = red; pixels[index + 1] = green; pixels[index + 2] = blue; pixels[index + 3] = 255;
        }
        return pixels;
    }

    /// <summary>Authors a quad per material and keeps every primitive's full UV domain.</summary>
    private static ModelDocument Document(string id, SceneImage image, SceneAlphaMode alpha, bool mipSampler = false,
        SceneMaterial[]? materials = null, float lowUv = 0, float highUv = 1, bool identityTransform = false,
        SceneSampler? sampler = null, Vector2? uvExtent = null, Vector2? uvOrigin = null)
    {
        var binding = new SceneTextureBinding(0, 0)
            { Transform = identityTransform ? SceneTextureTransform.Identity : null };
        materials ??= [new SceneMaterial(id, Vector4.One, binding, alphaMode: alpha, doubleSided: true)];
        var low = uvOrigin ?? new Vector2(lowUv);
        var high = low + (uvExtent ?? new Vector2(highUv - lowUv));
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, new Vector2(low.X, high.Y)),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, high),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(high.X, low.Y)),
            new(new Vector3(-1, 1, 0), Vector3.UnitZ, Vector4.One, low)
        ];
        var primitives = materials.Select((_, index) => new ScenePrimitive(id, vertices, [0, 1, 2, 0, 2, 3], index));
        return new ModelDocument("display probe", id, [new SceneDefinition(id, [0])],
            [new SceneNode(id, Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh(id, primitives)], materials, [image],
            [sampler ?? new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
                mipSampler ? SceneTextureFilter.LinearMipmapLinear : SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)]);
    }

    /// <summary>The linear-light black/white average encodes to sRGB byte 188, independent of the production generator.</summary>
    private static int MaximumCheckerDeviation(DecodedImage image)
    {
        var pixels = image.Pixels.Span;
        var worst = 0;
        for (var y = 4; y < image.Height - 4; y++)
        {
            for (var x = 4; x < image.Width - 4; x++)
            {
                worst = Math.Max(worst, Math.Abs(pixels[(y * image.Width + x) * 4] - 188));
            }
        }
        return worst;
    }

    /// <summary>Counts visible green against black inside a margin, independent of generated alpha values.</summary>
    private static double GreenCoverage(DecodedImage image)
    {
        var pixels = image.Pixels.Span;
        var green = 0;
        var total = 0;
        for (var y = 4; y < image.Height - 4; y++)
        {
            for (var x = 4; x < image.Width - 4; x++)
            {
                if (pixels[(y * image.Width + x) * 4 + 1] >= 128) green++;
                total++;
            }
        }
        return (double)green / total;
    }

    /// <summary>Measures any forbidden red border contribution over the complete opaque rectangle.</summary>
    private static byte MaximumRed(DecodedImage image)
    {
        byte maximum = 0;
        var pixels = image.Pixels.Span;
        for (var index = 0; index < pixels.Length; index += 4) maximum = Math.Max(maximum, pixels[index]);
        return maximum;
    }

    /// <summary>Saves actual readbacks beside the unique receipt and refuses to replace earlier artifacts.</summary>
    private static Task SaveAsync(WorldViewerProbeTrace trace, string id, DecodedImage image, CancellationToken token)
    {
        var path = Path.ChangeExtension(trace.FullPath, "scene-" + id + ".png");
        return PngExporter.SavePngAsync(image, path, overwrite: false, cancellationToken: token);
    }
}
