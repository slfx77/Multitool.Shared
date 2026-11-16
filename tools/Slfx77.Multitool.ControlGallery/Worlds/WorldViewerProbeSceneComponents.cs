// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Bounded native original-component, sampler and allocation witnesses in the existing capture owner.</summary>
/// <remarks>
///     The sampling helper owns its capture, cancellation and terminal cleanup. The declared-mip witness is invoked
///     separately with a live capture owner; it is not part of <see cref="CheckAsync" />'s established itinerary.
/// </remarks>
internal static class WorldViewerProbeSceneComponents
{
    private const int Size = 64;
    private const long Megabyte = 1024 * 1024;
    private static readonly JsonSerializerOptions FingerprintOptions = new() { IncludeFields = true };
    private enum Output { Load, LiteralBytes, FloatBytes, Sample, DeclaredMipViews }
    private enum Fault { None, Initialize, Record, DisposeOnce }
    private enum Sharing { Primary, Data, Separate }

    /// <summary>Retains the existing sampling deadline and runs terminal capture disposal failure last.</summary>
    internal static async Task CheckAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture, CancellationToken token)
    {
        await CheckLiteralAndFloatAsync(trace, capture, token);
        foreach (var sharing in Enum.GetValues<Sharing>())
        {
            var document = SharingDocument(sharing);
            await CheckPreparedIdentityAsync(trace, document, sharing, token);
            var result = await CaptureAsync(trace, capture, document, Output.Load, true,
                "share-" + sharing, token);
            // Display aliases share physical descriptions; Primary also shares its declared component.
            // Three complete role tables remain distinct: fallback, base color, and base color plus occlusion.
            CheckCounts(trace, result, sharing == Sharing.Separate ? 4 : 3, 56,
                sharing == Sharing.Primary ? 36 : 37);
            Require(trace, "component-original-" + sharing, Pixel(result.Result.Image, 12, 28, 255, 0, 0),
                "Load(0,0) must retain the red original; generated display window is green.");
            Require(trace, "component-stock-window-" + sharing, Pixel(result.Result.Image, 44, 28, 0, 255, 0));
        }
        await CheckBudgetAsync(trace, capture, token);
        await CheckSamplingAsync(trace, capture, token);
        await CheckDescriptorCapAsync(trace, capture, token);
        await CheckBackgroundBudgetAsync(trace, capture, token);
        await CheckCleanupAsync(trace, capture, token);
    }

    /// <summary>Separately invokes exactly one capture/PNG for ordinary and material color/data mip visibility.</summary>
    /// <remarks>
    /// Uses a live capture owner before CheckAsync's terminal cleanup, or a fresh owner. This is not part of the
    /// established CheckAsync itinerary. Explicit LOD one isolates exposed levels; the existing mixed-filter witness
    /// independently tests minification filter selection. Saturated authored colors permit exact pixel assertions.
    /// </remarks>
    internal static async Task CheckDeclaredMipViewsAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        CancellationToken token)
    {
        var document = DeclaredMipViewsDocument();
        var crossPair = new SceneTextureBinding(1, 0);
        Require(trace, "declared-mip-cross-pair-is-not-authored", document.Materials.All(material =>
            material.Texture != crossPair && material.OcclusionTexture != crossPair));
        var source = Fingerprint(document);
        int textureCount, viewCount, samplerCount;
        await using (var prepared = await PreparedScene.CreateAsync(
            _ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0)), Preparation(false), token))
        {
            var pixels = prepared.Pixels;
            var materials = pixels.Pose.Instances.Select(instance =>
                document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex ?? -1).ToHashSet();
            materials.Add(-1);
            var samplers = materials.Where(index => index >= 0).SelectMany(index => new[]
            {
                document.Materials[index].Texture!.Value.SamplerIndex,
                document.Materials[index].OcclusionTexture!.Value.SamplerIndex
            }).ToHashSet();
            Require(trace, "declared-mip-prepared-domain", materials.SetEquals([-1, 0, 1, 2])
                && samplers.SetEquals([0, 1]) && pixels.Images.Keys.ToHashSet().SetEquals([0, 1])
                && !pixels.DisplayFiltering.FiltersDistance);
            var aliases = 0;
            foreach (var imageIndex in pixels.Images.Keys)
            {
                token.ThrowIfCancellationRequested();
                var color = pixels.GetMipLevels(imageIndex, false);
                var data = pixels.GetMipLevels(imageIndex, true);
                Require(trace, "declared-mip-authored-shared-resource-" + imageIndex,
                    color.Count == 2 && ReferenceEquals(color, data)
                    && color[0].Width == 2 && color[0].Height == 2 && color[1].Width == 1 && color[1].Height == 1);
                aliases = checked(aliases + (color.Count > 1 ? 1 : 0) + (data.Count > 1 ? 1 : 0));
            }
            var tuples = materials.Select(index => SamplerTuple(index < 0 ? null : document.Materials[index])).Distinct().Count();
            var defaultDescription = SceneDisplaySampler.Create(
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat), pixels.FilteringForSampler(-1));
            var levelZeroDescription = SceneDisplaySampler.Create(document.Samplers[0], pixels.FilteringForSampler(0));
            var mipDescription = SceneDisplaySampler.Create(document.Samplers[1], pixels.FilteringForSampler(1));
            Require(trace, "declared-mip-physical-sampler-identities", tuples == 3
                && levelZeroDescription.Equals(mipDescription) && !defaultDescription.Equals(levelZeroDescription),
                "Nearest and NearestMipmapNearest share a descriptor; their separate SRVs still expose different mip counts.");
            textureCount = checked(pixels.Images.Count + 1);
            viewCount = checked(textureCount * 3 + aliases + materials.Count * NativeSceneMaterialLayout.TextureCount
                + SceneTextureResources.OpaqueDescriptorCount);
            samplerCount = checked(2 + 2 * NativeSceneMaterialLayout.SamplerCount);
        }
        Require(trace, "declared-mip-preparation-preserves-source", source == Fingerprint(document));
        var actual = await CaptureAsync(trace, capture, document, Output.DeclaredMipViews, false,
            "declared-mip-views", token);
        // White plus two shared authored color/data resources; nine original image slots, four aliases,
        // four eleven-role texture tables and seventeen opaque slots. Two physical sampler descriptions and two tables.
        CheckCounts(trace, actual, textureCount, viewCount, samplerCount);
        (byte R, byte G, byte B)[] expected =
        [
            (255, 255, 255), (255, 255, 255), (0, 0, 255), (0, 0, 255),
            (255, 255, 255), (255, 255, 255), (255, 0, 0), (255, 0, 0)
        ];
        string[] names =
        [
            "ordinary-cross-color-level-zero", "ordinary-cross-data-level-zero", "ordinary-color-mip", "ordinary-data-mip",
            "material-color-level-zero", "material-data-level-zero", "material-color-mip", "material-data-mip"
        ];
        for (var panel = 0; panel < expected.Length; panel++)
        {
            token.ThrowIfCancellationRequested();
            var color = expected[panel];
            Require(trace, "declared-mip-" + names[panel],
                Pixel(actual.Result.Image, panel * 8 + 4, 28, color.R, color.G, color.B),
                "SampleLevel(1): level-zero views are white; authored lower levels are blue for ordinary pairs and red for material tables.");
        }
    }

    /// <summary>Fails immediately when a required predicate is absent, without relabeling branch coverage.</summary>
    private static void Require(WorldViewerProbeTrace trace, string name, bool passed, string? detail = null)
    {
        if (!trace.Check(name, passed, detail)) throw new InvalidOperationException("Component probe failed: " + name);
    }

    /// <summary>Runs one fresh input/route and saves only its actually returned retired image and report.</summary>
    private static Task<Observed> CaptureAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        ModelDocument document, Output output, bool filtered, string id, CancellationToken token) =>
        CaptureAsync(trace, capture, document, output, filtered, id, 4 * (ulong)Megabyte, token);

    /// <summary>Captures under an explicit graph budget with the attempt token last.</summary>
    private static Task<Observed> CaptureAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        ModelDocument document, Output output, bool filtered, string id, ulong budget, CancellationToken token) =>
        CaptureAsync(trace, capture, document, output, filtered, id, budget, null, null, token);

    /// <summary>Adds an explicit background and source owner without changing any existing capture defaults.</summary>
    private static async Task<Observed> CaptureAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        ModelDocument document, Output output, bool filtered, string id, ulong budget, SolidBackground? background,
        Ownership? ownership, CancellationToken token)
    {
        var source = Fingerprint(document);
        Route? route = null;
        var result = await capture.CaptureWithReportAsync(_ => Task.FromResult(
            NativeSceneInput.CreateInSourceCoordinates(document, () => route = new Route(document, output, ownership: ownership),
                0, ownership is null ? null : new MediaInputOwner(new SourceEnd(ownership)))),
            background is null ? Request(filtered, budget) : Request(filtered, budget, background), token);
        Require(trace, "component-return-" + id, route is
            { IsDisposed: true, ColorDraws: > 0, Snapshot: not null, ScreenBackgroundAllocationBytes: not null }
            && source == Fingerprint(document), "Fresh route retired; source PNGs/mips/samplers/geometry unchanged.");
        var snapshot = route!.Snapshot!.Value;
        var backgroundBytes = route.ScreenBackgroundAllocationBytes!.Value;
        if (background is not null)
            Require(trace, "component-background-retired-" + id, route.ColorDraws == 1 && ownership is
                { NativeReleased: true, SourceReleases: 1, DisposeCalls: 1 });
        Require(trace, "component-report-" + id, result.DisplayFiltering.IsTextureAdmissionComplete
            && result.DisplayFiltering.Filtering.FiltersDistance == filtered,
            JsonSerializer.Serialize(new { snapshot, backgroundBytes, report = result.DisplayFiltering }));
        await PngExporter.SavePngAsync(result.Image, Path.ChangeExtension(trace.FullPath, "component-" + id + ".png"),
            overwrite: false, cancellationToken: token);
        return new Observed(result, snapshot, backgroundBytes);
    }

    /// <summary>Exact graph counts include white/default resources and deduplicated physical eleven-role sampler tables.</summary>
    private static void CheckCounts(WorldViewerProbeTrace trace, Observed observed, int textures, int views, int samplers)
    {
        var s = observed.Snapshot;
        Require(trace, "component-native-counts", s.TextureCount == textures && s.TextureCapacity == views
            && s.TextureDescriptors == views && s.SamplerCapacity == samplers && s.SamplerDescriptors == samplers
            && s.UploadPageCount > 0 && s.TotalBytes == checked(s.TextureBytes + s.StagingBytes),
            JsonSerializer.Serialize(s));
    }

    /// <summary>Proves production authored-prefix and rewritten-base object identity before native branch credit.</summary>
    private static async Task CheckPreparedIdentityAsync(WorldViewerProbeTrace trace, ModelDocument document,
        Sharing sharing, CancellationToken token)
    {
        var source = Fingerprint(document);
        await using var prepared = await PreparedScene.CreateAsync(
            _ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0)), Preparation(true), token);
        var pixels = prepared.Pixels;
        Require(trace, "component-selected-roles-" + sharing, ReferenceEquals(prepared.Document, document)
            && pixels.Pose.Instances.Count == 2 && pixels.Images.Count == 1 && pixels.Images.ContainsKey(0)
            && document.Images.Count == 1 && document.Samplers.Count == 2 && document.Materials.Count == 2
            && document.Materials[0].Texture == new SceneTextureBinding(0, 0)
            && document.Materials[1].Texture == new SceneTextureBinding(0, 0)
            && document.Materials[1].OcclusionTexture == new SceneTextureBinding(0, 1)
            && document.Materials[1].OcclusionStrength.Equals(0f) && !document.Materials[1].Unlit);
        CheckSamplerDescriptions(trace, "default-" + sharing,
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat), pixels.FilteringForSampler(-1),
            Filter.MinMagLinearMipPoint);
        CheckSamplerDescriptions(trace, "color-" + sharing, document.Samplers[0], pixels.FilteringForSampler(0),
            sharing == Sharing.Primary ? Filter.MinLinearMagPointMipLinear : Filter.MinMagMipPoint);
        CheckSamplerDescriptions(trace, "data-" + sharing, document.Samplers[1], pixels.FilteringForSampler(1),
            sharing == Sharing.Data ? Filter.MinLinearMagPointMipLinear : Filter.MinMagMipPoint);
        var original = pixels.GetMipLevels(0, false)[0];
        Require(trace, "component-display-present-" + sharing,
            pixels.TryGetDisplayMipLevels(0, out var color, out var data));
        var windows = SceneTexelWindows.Infer(document, [(0, 0), (0, 1)],
            new Dictionary<int, (int Width, int Height)> { [0] = (8, 8) }, token);
        Require(trace, "component-window-" + sharing, windows.TryGetValue(0, out var window)
            && window == new SceneTexelWindows.Window(2, 2, 6, 6));
        var colorOriginal = ReferenceEquals(original, color[0]);
        var dataOriginal = ReferenceEquals(original, data[0]);
        Require(trace, "component-prepared-identity-" + sharing, color.Count == 4 && data.Count == 4
            && colorOriginal == (sharing == Sharing.Primary) && dataOriginal == (sharing == Sharing.Data)
            && original.Pixels.Span[0] == 255 && original.Pixels.Span[1] == 0
            && (colorOriginal || color[0].Pixels.Span[0] == 0 && color[0].Pixels.Span[1] == 255)
            && (dataOriginal || data[0].Pixels.Span[0] == 0 && data[0].Pixels.Span[1] == 255)
            && !ReferenceEquals(color, data));
        if (sharing != Sharing.Separate)
        {
            var declared = pixels.GetMipLevels(0, sharing == Sharing.Data);
            var completed = sharing == Sharing.Data ? data : color;
            Require(trace, "component-authored-prefix-" + sharing, declared.Count == 2
                && ReferenceEquals(declared[0], completed[0]) && ReferenceEquals(declared[1], completed[1])
                && declared[1].Pixels.Span[2] == 255 && declared[1].Pixels.Span[0] == 0);
        }
        Require(trace, "component-preparation-source-" + sharing, source == Fingerprint(document));
    }

    /// <summary>Checks every native field against the fixture's explicit declared and filtered descriptions.</summary>
    private static void CheckSamplerDescriptions(WorldViewerProbeTrace trace, string id, SceneSampler source,
        NativeSceneDisplayFiltering effective, Filter declaredFilter)
    {
        var expected = new SamplerDescription
        {
            Filter = declaredFilter, AddressU = Address(source.WrapU), AddressV = Address(source.WrapV),
            AddressW = TextureAddressMode.Clamp, MipLODBias = 0, MaxAnisotropy = 1,
            ComparisonFunction = ComparisonFunction.Never, MinLOD = 0, MaxLOD = float.MaxValue
        };
        var declared = SceneDisplaySampler.Create(source, NativeSceneDisplayFiltering.Declared);
        Require(trace, "component-declared-description-" + id, declared.Equals(expected));
        var component = declared;
        component.MaxLOD = float.MaxValue;
        expected.Filter = source.MagFilter == SceneTextureFilter.Nearest ? Filter.MinLinearMagPointMipLinear : Filter.MinMagMipLinear;
        expected.MaxLOD = float.MaxValue;
        var display = SceneDisplaySampler.Create(source, effective);
        Require(trace, "component-effective-description-" + id, effective.FiltersDistance && display.Equals(expected)
            && SceneDisplaySampler.NeedsDeclaredComponentSampler(source, effective) == !component.Equals(display));
    }

    /// <summary>Maps the three supported scene wrap declarations to their Direct3D texture-address modes and rejects unknown values.</summary>
    /// <param name="wrap">The source sampler wrap declaration.</param>
    /// <returns>The corresponding Wrap, Clamp or Mirror address mode.</returns>
    private static TextureAddressMode Address(SceneTextureWrap wrap) => wrap switch
    {
        SceneTextureWrap.Repeat => TextureAddressMode.Wrap,
        SceneTextureWrap.ClampToEdge => TextureAddressMode.Clamp,
        SceneTextureWrap.MirroredRepeat => TextureAddressMode.Mirror,
        _ => throw new ArgumentOutOfRangeException(nameof(wrap))
    };

    /// <summary>Qualifies opaque byte transport, then compares GPU float bits with this source's prepared float bits.</summary>
    private static async Task CheckLiteralAndFloatAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        CancellationToken token)
    {
        var literal = await CaptureAsync(trace, capture, Pair("literal", Image(1, [255, 255, 255, 255]),
            new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)), Output.LiteralBytes,
            true, "literal-byte-transport", token);
        for (var value = 0; value < 256; value++)
            Require(trace, "component-literal-byte-" + value, Pixel(literal.Result.Image,
                value % 16 * 2 + 1, value / 16 * 4 + 2, (byte)value, (byte)value, (byte)value));
        Require(trace, "component-literal-negative", !Pixel(literal.Result.Image, 1, 2, 1, 1, 1));
        ushort[] values = [1000, 1001, 32768, 65535, 1002, 1003, 65534, 40000];
        var integers = new byte[values.Length * 2];
        for (var index = 0; index < values.Length; index++) BinaryPrimitives.WriteUInt16LittleEndian(integers.AsSpan(index * 2), values[index]);
        var encoded = PngExporter.Encode(new Rgba16Image(2, 1, integers), token);
        var document = Pair("float-bits", new SceneImage("RGBA16", encoded),
            new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest));
        byte[] expected;
        await using (var prepared = await PreparedScene.CreateAsync(
            _ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0)), Preparation(true), token))
        {
            var level = prepared.Pixels.GetMipLevels(0, false)[0];
            Require(trace, "component-float-prepared", level.IsLinearFloat && level.Pixels.Length == 32
                && !prepared.Pixels.FilteringForSampler(0).FiltersDistance
                && !prepared.Pixels.TryGetDisplayMipLevels(0, out _, out _));
            expected = level.Pixels.ToArray();
        }
        var actual = await CaptureAsync(trace, capture, document, Output.FloatBytes, true, "float-bits", token);
        for (var index = 0; index < expected.Length; index++)
            Require(trace, "component-float-byte-" + index, Pixel(actual.Result.Image,
                index % 16 * 2 + 1, index / 16 * 4 + 2, expected[index], expected[index], expected[index]));
        Require(trace, "component-float-negative", Enumerable.Range(0, expected.Length).All(index =>
            !Pixel(actual.Result.Image, index % 16 * 2 + 1, index / 16 * 4 + 2,
                (byte)(expected[index] ^ 1), (byte)(expected[index] ^ 1), (byte)(expected[index] ^ 1))));
        CheckCounts(trace, actual, 2, 56, 25);
        trace.Check("component-float-claim-scope", true,
            "GPU loaded prepared float bits exactly; independent PNG decode/color conversion remains a separate oracle.");
    }

    /// <summary>Measures the actual adapter's declared/full graph and asserts F-1, F and D-1 boundaries.</summary>
    private static async Task CheckBudgetAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture, CancellationToken token)
    {
        var document = SharingDocument(Sharing.Separate);
        await CheckPreparedIdentityAsync(trace, document, Sharing.Separate, token);
        var declared = await CaptureAsync(trace, capture, document, Output.Load, false, "budget-declared", token);
        var full = await CaptureAsync(trace, capture, document, Output.Load, true, "budget-full-measure", token);
        CheckCounts(trace, declared, 2, 56, 35);
        CheckCounts(trace, full, 4, 56, 37);
        var d = declared.Snapshot.TotalBytes; var f = full.Snapshot.TotalBytes;
        Require(trace, "component-budget-thresholds", d > 0 && f > d, $"D={d}; F={f}");
        RequireGeneration(trace, full.Result.DisplayFiltering, true);
        var low = await CaptureAsync(trace, capture, document, Output.Load, true, "budget-F-minus-1", f - 1, token);
        RequireGeneration(trace, low.Result.DisplayFiltering, false);
        CheckCounts(trace, low, 2, 56, 37);
        Require(trace, "component-budget-fallback", low.Snapshot.TotalBytes == d && low.Snapshot.TextureCount == 2
            && low.Result.DisplayFiltering.ExtraTextureBytes == 0 && low.Result.DisplayFiltering.ExtraStagingBytes == 0
            && Pixel(low.Result.Image, 12, 28, 255, 0, 0));
        var exact = await CaptureAsync(trace, capture, document, Output.Load, true, "budget-F", f, token);
        RequireGeneration(trace, exact.Result.DisplayFiltering, true);
        Require(trace, "component-budget-exact-full", exact.Snapshot == full.Snapshot && exact.Snapshot.TextureCount == 4
            && exact.Result.DisplayFiltering.ExtraTextureBytes == Difference(full.Snapshot.TextureBytes, declared.Snapshot.TextureBytes)
            && exact.Result.DisplayFiltering.ExtraStagingBytes == Difference(full.Snapshot.StagingBytes, declared.Snapshot.StagingBytes)
            && Pixel(exact.Result.Image, 12, 28, 255, 0, 0) && Pixel(exact.Result.Image, 44, 28, 0, 255, 0));
        Route? refused = null; Exception? budgetFailure = null; var source = Fingerprint(document);
        try
        {
            await capture.CaptureWithReportAsync(_ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document,
                () => refused = new Route(document, Output.Load), 0)), Request(true, d - 1), token);
        }
        catch (ArgumentOutOfRangeException exception) when (exception.ParamName == "budget") { budgetFailure = exception; }
        Require(trace, "component-budget-D-minus-1-refused", budgetFailure is not null && refused is { IsDisposed: true, ColorDraws: 0 }
            && source == Fingerprint(document), budgetFailure?.ToString());
    }

    /// <summary>Checks completed CPU generation separately from actual native admission.</summary>
    private static void RequireGeneration(WorldViewerProbeTrace trace, NativeSceneDisplayFilteringReport r, bool admitted)
    {
        Require(trace, "component-generated-and-admitted", r.ImageCount == 1 && r.PixelBudgetImageCount == 0
            && r.FloatImageCount == 0 && r.SamplerFallbackImageCount == 0 && r.PartiallyFilteredImageCount == 0
            && r.GeneratedPixelBytes > 0 && r.WindowedImageCount == 1 && r.PlainImageCount == 1
            && r.IsTextureAdmissionComplete && r.FilteredImageCount == (admitted ? 1 : 0)
            && r.TextureBudgetImageCount == (admitted ? 0 : 1), JsonSerializer.Serialize(r));
    }

    /// <summary>Computes a nonnegative allocation increase without unsigned underflow when the current count is below the baseline.</summary>
    /// <param name="current">The observed allocation count.</param>
    /// <param name="baseline">The earlier allocation count.</param>
    /// <returns>The increase, or zero if the count did not grow.</returns>
    private static ulong Difference(ulong current, ulong baseline) => current > baseline ? current - baseline : 0;
    /// <summary>Groups one capture result with the native texture-allocation snapshot and background allocation observed by its draw route.</summary>
    /// <param name="Result">The completed capture result.</param>
    /// <param name="Snapshot">The texture allocation snapshot recorded during drawing.</param>
    /// <param name="ScreenBackgroundAllocationBytes">The background allocation recorded during drawing.</param>
    private sealed record Observed(NativeSceneCaptureResult Result, SceneTextureResources.AllocationSnapshot Snapshot,
        ulong ScreenBackgroundAllocationBytes);

    /// <summary>Measures actual first-frame graph/background coexistence, then pins the combined required budget.</summary>
    private static async Task CheckBackgroundBudgetAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        CancellationToken token)
    {
        var document = SharingDocument(Sharing.Separate);
        var source = Fingerprint(document);
        var declaredBackground = new SolidBackground();
        var declared = await CaptureAsync(trace, capture, document, Output.Load, false, "background-budget-declared",
            4 * (ulong)Megabyte, declaredBackground, new Ownership(), token);
        CheckCounts(trace, declared, 2, 57, 35);
        CheckBackgroundFrame(trace, declared, declaredBackground, "declared");
        var fullBackground = new SolidBackground();
        var full = await CaptureAsync(trace, capture, document, Output.Load, true, "background-budget-full",
            4 * (ulong)Megabyte, fullBackground, new Ownership(), token);
        CheckCounts(trace, full, 4, 57, 37);
        CheckBackgroundFrame(trace, full, fullBackground, "full");
        RequireGeneration(trace, full.Result.DisplayFiltering, true);
        var d = declared.Snapshot.TotalBytes;
        var b = declared.ScreenBackgroundAllocationBytes;
        var f = full.Snapshot.TotalBytes;
        var combined = checked(d + b);
        Require(trace, "component-background-budget-discriminates", d > 0 && b > 0 && f > d && f < combined
            && full.ScreenBackgroundAllocationBytes == b, $"D={d}; B={b}; F={f}; D+B={combined}");

        var lowBackground = new SolidBackground();
        var low = await CaptureAsync(trace, capture, document, Output.Load, true, "background-budget-D-plus-B",
            combined, lowBackground, new Ownership(), token);
        CheckCounts(trace, low, 2, 57, 37);
        CheckBackgroundFrame(trace, low, lowBackground, "D-plus-B");
        RequireGeneration(trace, low.Result.DisplayFiltering, false);
        Require(trace, "component-background-budget-required-storage-wins", low.Snapshot.TotalBytes == d
            && low.ScreenBackgroundAllocationBytes == b
            && checked(low.Snapshot.TotalBytes + low.ScreenBackgroundAllocationBytes) == combined
            && low.Result.DisplayFiltering.ExtraTextureBytes == 0 && low.Result.DisplayFiltering.ExtraStagingBytes == 0,
            JsonSerializer.Serialize(new { d, b, f, graph = low.Snapshot, low.ScreenBackgroundAllocationBytes }));

        var failedBackground = new SolidBackground();
        var ownership = new Ownership();
        Route? refused = null;
        NativeSceneCaptureResult? returned = null;
        Exception? failure = null;
        var forbiddenPng = Path.ChangeExtension(trace.FullPath, "component-background-budget-D-plus-B-minus-1.png");
        Require(trace, "component-background-budget-failure-path-fresh", !File.Exists(forbiddenPng));
        try
        {
            returned = await capture.CaptureWithReportAsync(_ => Task.FromResult(
                NativeSceneInput.CreateInSourceCoordinates(document,
                    () => refused = new Route(document, Output.Load, ownership: ownership), 0,
                    new MediaInputOwner(new SourceEnd(ownership)))), Request(true, combined - 1, failedBackground), token);
        }
        catch (Exception exception) { failure = exception; }
        Exception[] leaves = failure is null ? [] : Leaves(failure).ToArray();
        Require(trace, "component-background-budget-D-plus-B-minus-1-refused", returned is null && leaves.Length == 1
            && leaves[0] is ArgumentOutOfRangeException { ParamName: "budget" } budgetFailure
            && budgetFailure.Message.Contains("The complete texture/upload graph exceeds its aligned resource budget.",
                StringComparison.Ordinal)
            && refused is { IsDisposed: true, ColorDraws: 0, Snapshot: null, ScreenBackgroundAllocationBytes: null }
            && ownership is { NativeReleased: true, SourceReleases: 1, DisposeCalls: 1 }
            && failedBackground.DescribeCalls == 1 && failedBackground.FillCalls == 0
            && !File.Exists(forbiddenPng) && source == Fingerprint(document), failure?.ToString());
    }

    /// <summary>Checks one first frame's independent raw, sampled and visible background pixels and source observations.</summary>
    private static void CheckBackgroundFrame(WorldViewerProbeTrace trace, Observed observed,
        SolidBackground background, string id)
    {
        Require(trace, "component-background-first-frame-" + id, observed.ScreenBackgroundAllocationBytes > 0
            && background.DescribeCalls == 1 && background.FillCalls == 1
            && Pixel(observed.Result.Image, 12, 28, 255, 0, 0)
            && Pixel(observed.Result.Image, 44, 28, 0, 255, 0)
            && Pixel(observed.Result.Image, 2, 2, 0, 0, 255)
            && Pixel(observed.Result.Image, 61, 61, 0, 0, 255),
            $"backgroundBytes={observed.ScreenBackgroundAllocationBytes}; describe={background.DescribeCalls}; fill={background.FillCalls}");
    }

    /// <summary>Immutable render content with thread-safe observations; counters never affect its description or pixels.</summary>
    private sealed class SolidBackground : IScreenBackgroundSource
    {
        private readonly ScreenBackgroundImage _image = new(8, 8, 0xD1B60001);
        private int _describeCalls;
        private int _fillCalls;
        /// <summary>Declares a static background by reporting zero frames per second.</summary>
        public double FramesPerSecond => 0;
        /// <summary>Declares frame zero as the fixed background frame.</summary>
        public long FirstFrame => 0;
        /// <summary>Reads the description-call counter with volatile visibility.</summary>
        internal int DescribeCalls => Volatile.Read(ref _describeCalls);
        /// <summary>Reads the successful fill-admission counter with volatile visibility.</summary>
        internal int FillCalls => Volatile.Read(ref _fillCalls);

        /// <summary>Atomically counts the request and returns the same fixed eight-by-eight background description.</summary>
        /// <param name="request">The unused frame request; this source is static.</param>
        /// <returns>The retained immutable image description.</returns>
        public ScreenBackgroundImage Describe(in ScreenBackgroundRequest request)
        {
            Interlocked.Increment(ref _describeCalls);
            return _image;
        }

        /// <summary>Validates the exact described image and pixel dimensions, counts the fill, and writes opaque blue to every row.</summary>
        /// <param name="request">The unused frame request.</param>
        /// <param name="image">The description that must match the source image.</param>
        /// <param name="pixels">The writable rows to fill.</param>
        public void Fill(in ScreenBackgroundRequest request, in ScreenBackgroundImage image, ScreenBackgroundPixels pixels)
        {
            if (image != _image || pixels.Width != image.Width || pixels.Height != image.Height)
                throw new InvalidOperationException("The fixed background requires its exact described rows.");
            Interlocked.Increment(ref _fillCalls);
            for (var row = 0; row < pixels.Height; row++) pixels.Row(row).Fill(ScreenBackgroundPixels.Pack(0, 0, 255));
        }
    }

    /// <summary>Uses actual varying-UV minification and asymmetric wraps, independently of the Load witness.</summary>
    private static async Task CheckSamplingAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture, CancellationToken token)
    {
        var checker = new byte[8 * 8 * 4];
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                var value = (byte)(((x + y) & 1) == 0 ? 255 : 0);
                checker.AsSpan((y * 8 + x) * 4, 4).Fill(value); checker[(y * 8 + x) * 4 + 3] = 255;
            }
        }
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Linear);
        var pointDoc = Pair("minification", Image(8, checker), sampler, new Vector2(1f / 32 - 6.25f, 1f / 16), new Vector2(16, 0));
        await CheckSamplingPolicyAsync(trace, pointDoc, Filter.MinPointMagLinearMipPoint, token);
        var point = await CaptureAsync(trace, capture, pointDoc, Output.Sample, true, "min-point", token);
        Require(trace, "component-minification-point", Pixel(point.Result.Image, 12, 2, 0, 255, 0)
            && Pixel(point.Result.Image, 12, 28, 255, 255, 255)
            && PixelNear(point.Result.Image, 44, 28, 188, 188, 188, 2),
            "Actual rho>=4; custom point255 versus stock filtered188 in the same draw.");
        var linearDoc = Pair("minification-control", Image(8, checker), sampler with { MinFilter = SceneTextureFilter.Linear },
            new Vector2(1f / 32 - 6.25f, 1f / 16), new Vector2(16, 0));
        await CheckSamplingPolicyAsync(trace, linearDoc, Filter.MinMagLinearMipPoint, token);
        var linear = await CaptureAsync(trace, capture, linearDoc, Output.Sample, true, "min-linear-control", token);
        Require(trace, "component-minification-negative", Pixel(linear.Result.Image, 12, 2, 0, 255, 0)
            && PixelNear(linear.Result.Image, 12, 28, 225, 225, 225, 1)
            && !Pixel(linear.Result.Image, 12, 28, 255, 255, 255),
            "Linear L0 averages 0.75 at the quarter-texel phase, sRGB225; preserved MagLinear is not the point oracle.");
        var wraps = new[] { SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat };
        int[][] expectedColumns = [[6, 0, 1], [1, 7, 6]];
        for (var axis = 0; axis < 2; axis++)
        {
            for (var side = 0; side < 2; side++)
            {
                for (var mode = 0; mode < wraps.Length; mode++)
                {
                    var pixels = new byte[8 * 8 * 4];
                    for (var y = 0; y < 8; y++)
                    {
                        for (var x = 0; x < 8; x++)
                        {
                            var color = Stripe(axis == 0 ? x : y);
                            var offset = (y * 8 + x) * 4;
                            pixels[offset] = color.R; pixels[offset + 1] = color.G; pixels[offset + 2] = color.B; pixels[offset + 3] = 255;
                        }
                    }
                    var target = side == 0 ? -3f / 16 : 1 + 3f / 16;
                    // U changes across 32 custom pixels; V changes across 64 output pixels. Both are four texels/pixel.
                    var origin = axis == 0 ? new Vector2(target - 6.25f, .5f) : new Vector2(.5f, target - 14.25f);
                    var span = axis == 0 ? new Vector2(16, 0) : new Vector2(0, 32);
                    var sourceSampler = new SceneSampler(axis == 0 ? wraps[mode] : SceneTextureWrap.ClampToEdge,
                        axis == 1 ? wraps[mode] : SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest, SceneTextureFilter.Linear);
                    var document = Pair("wrap", Image(8, pixels), sourceSampler, origin, span);
                    await CheckSamplingPolicyAsync(trace, document, Filter.MinPointMagLinearMipPoint, token);
                    var actual = await CaptureAsync(trace, capture, document, Output.Sample, true,
                        $"wrap-{axis}-{side}-{mode}", token);
                    var expected = Stripe(expectedColumns[side][mode]);
                    Require(trace, "component-wrap", Pixel(actual.Result.Image, 12, 2, 0, 255, 0)
                        && Pixel(actual.Result.Image, 12, 28, expected.R, expected.G, expected.B),
                        $"axis={axis}; coordinate={target}; wrap={wraps[mode]}; column={expectedColumns[side][mode]}");
                }
            }
        }
    }

    /// <summary>Binds the exact source sampler and production effective policy before the separate GPU Sample witness.</summary>
    private static async Task CheckSamplingPolicyAsync(WorldViewerProbeTrace trace, ModelDocument document,
        Filter declaredFilter, CancellationToken token)
    {
        var source = Fingerprint(document);
        await using var prepared = await PreparedScene.CreateAsync(
            _ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0)), Preparation(true), token);
        Require(trace, "component-sample-prepared", prepared.Pixels.Images.Count == 1 && prepared.Pixels.Images.ContainsKey(0)
            && prepared.Pixels.Pose.Instances.Count == 2 && document.Samplers.Count == 1);
        CheckSamplerDescriptions(trace, document.Name, document.Samplers[0], prepared.Pixels.FilteringForSampler(0), declaredFilter);
        Require(trace, "component-sample-source-unchanged", source == Fingerprint(document));
    }

    /// <summary>Returns the literal RGB stripe colors at indices zero, one, six and seven, with black elsewhere.</summary>
    /// <param name="index">The stripe index.</param>
    /// <returns>The independent expected RGB tuple.</returns>
    private static (byte R, byte G, byte B) Stripe(int index) => index switch
    {
        0 => (255, 0, 0), 1 => (0, 255, 0), 6 => (0, 0, 255), 7 => (255, 255, 0), _ => (0, 0, 0)
    };

    /// <summary>Crosses the real sampler cap using bounded geometry and one single-texel image.</summary>
    private static async Task CheckDescriptorCapAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture,
        CancellationToken token)
    {
        var allowed = CapDocument(false);
        await CheckCapPredicatesAsync(trace, allowed, false, token);
        var captured = await CaptureAsync(trace, capture, allowed, Output.Load, true, "samplers-2048", token);
        CheckCounts(trace, captured, 2, 2058, 2048);
        var rejected = CapDocument(true);
        await CheckCapPredicatesAsync(trace, rejected, true, token);
        Route? route = null; Exception? capFailure = null; var source = Fingerprint(rejected);
        try
        {
            await capture.CaptureWithReportAsync(_ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(rejected,
                () => route = new Route(rejected, Output.Load), 0)), Request(true), token);
        }
        catch (InvalidOperationException exception) when (exception.Message == "The scene exceeds the shader-visible texture or sampler descriptor cap.")
        { capFailure = exception; }
        Require(trace, "component-samplers-2049-refused", capFailure is not null && route is { IsDisposed: true, ColorDraws: 0 }
            && source == Fingerprint(rejected), capFailure?.ToString());
        trace.Skip("component-million-texture-scene", "Native sampler boundary is covered; million-texture scene allocation is not performed. Source/managed texture-cap qualification remains separate.");
    }

    /// <summary>Independently pins distinct effective descriptions and ordered role tuples before native cap admission.</summary>
    private static async Task CheckCapPredicatesAsync(WorldViewerProbeTrace trace, ModelDocument document,
        bool overflow, CancellationToken token)
    {
        await using var prepared = await PreparedScene.CreateAsync(
            _ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0)), Preparation(true), token);
        var defaultSampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        CheckSamplerDescriptions(trace, "cap-default", defaultSampler, prepared.Pixels.FilteringForSampler(-1), Filter.MinMagLinearMipPoint);
        var displayDescriptions = new HashSet<SamplerDescription>
        {
            SceneDisplaySampler.Create(defaultSampler, prepared.Pixels.FilteringForSampler(-1))
        };
        var physicalDescriptions = new HashSet<SamplerDescription>(displayDescriptions)
        {
            SceneDisplaySampler.CreateComponentView(defaultSampler)
        };
        for (var index = 0; index < document.Samplers.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var sampler = document.Samplers[index];
            var declaredFilter = sampler.MagFilter == SceneTextureFilter.Nearest
                ? Filter.MinLinearMagPointMipLinear : Filter.MinMagMipLinear;
            if (overflow && index == 10)
            {
                declaredFilter = Filter.MinMagLinearMipPoint;
            }
            CheckSamplerDescriptions(trace, "cap-" + index, sampler,
                prepared.Pixels.FilteringForSampler(index), declaredFilter);
            var display = SceneDisplaySampler.Create(sampler, prepared.Pixels.FilteringForSampler(index));
            displayDescriptions.Add(display);
            physicalDescriptions.Add(display);
            physicalDescriptions.Add(SceneDisplaySampler.CreateComponentView(sampler));
        }
        var materials = prepared.Pixels.Pose.Instances.Select(instance =>
            document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex!.Value).ToHashSet();
        var indices = materials.Select(index => document.Materials[index].Texture)
            .Where(binding => binding.HasValue).Select(binding => binding!.Value.SamplerIndex).ToHashSet();
        var tuples = materials.Select(index => SamplerTuple(document.Materials[index])).Append(SamplerTuple(null)).Distinct().Count();
        var expectedDescriptions = overflow ? 14 : 13;
        // Each nondefault display description is distinct, so these source-index tuples are also distinct physical tables.
        // Only the last sampler's declared component changes in the rejected fixture; every display table stays identical.
        Require(trace, "component-cap-identities", materials.SetEquals(Enumerable.Range(0, 184))
            && indices.SetEquals(Enumerable.Range(0, 11)) && tuples == 185
            && document.Materials.Count == 184 && document.Samplers.Count == 11
            && displayDescriptions.Count == 12 && physicalDescriptions.Count == expectedDescriptions
            && prepared.Pixels.Images.Count == 1 && prepared.Pixels.DisplayFilteringReport.FloatImageCount == 0,
            $"display=12; physical={expectedDescriptions}; role tables=185; total={expectedDescriptions + 185 * 11}");
    }

    /// <summary>Enumerates all eleven source sampler identities, including the absent-material tuple.</summary>
    private static string SamplerTuple(SceneMaterial? material) => string.Join(",", new[]
    {
        material?.Texture?.SamplerIndex ?? -1, material?.NormalTexture?.SamplerIndex ?? -1,
        material?.OcclusionTexture?.SamplerIndex ?? -1, material?.MetallicRoughnessTexture?.SamplerIndex ?? -1,
        material?.SpecularTexture?.SamplerIndex ?? -1, material?.EmissiveTexture?.SamplerIndex ?? -1,
        material?.SpecularColorTexture?.SamplerIndex ?? -1, material?.TransmissionTexture?.SamplerIndex ?? -1,
        material?.ClearcoatTexture?.SamplerIndex ?? -1, material?.ClearcoatRoughnessTexture?.SamplerIndex ?? -1,
        material?.ClearcoatNormalTexture?.SamplerIndex ?? -1
    });

    /// <summary>Uses existing retained ownership, including a terminal post-readback cleanup failure.</summary>
    private static async Task CheckCleanupAsync(WorldViewerProbeTrace trace, NativeSceneCapture capture, CancellationToken token)
    {
        var document = SharingDocument(Sharing.Separate);
        var source = Fingerprint(document);
        foreach (var fault in new[] { Fault.Initialize, Fault.Record })
        {
            var state = new Ownership(); Route? route = null; Exception? observed = null;
            try
            {
                await capture.CaptureWithReportAsync(_ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document,
                    () => route = new Route(document, Output.Load, fault, state), 0,
                    new MediaInputOwner(new SourceEnd(state)))), Request(true), token);
            }
            catch (Exception failure) { observed = failure; }
            Require(trace, "component-fault-" + fault, ReferenceEquals(observed, state.Injected)
                && route is { IsDisposed: true } && state.NativeReleased && state.SourceReleases == 1, observed?.ToString());
        }
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            var state = new Ownership(); Route? route = null; var canceled = false;
            try
            {
                await capture.CaptureWithReportAsync(_ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document,
                    () => route = new Route(document, Output.Load, Fault.None, state, cancellation), 0,
                    new MediaInputOwner(new SourceEnd(state)))), Request(true), cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { canceled = true; }
            Require(trace, "component-cancel-after-record", canceled && route is { ColorDraws: > 0, IsDisposed: true }
                && state.NativeReleased && state.SourceReleases == 1);
        }
        await CaptureAsync(trace, capture, document, Output.Load, true, "cleanup-recovered", token);
        // This attempt is deliberately last: DisposeAsync permanently stops the reused capture owner.
        var terminal = new Ownership(); Route? finalRoute = null; Exception? cleanup = null;
        try
        {
            await capture.CaptureWithReportAsync(_ => Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document,
                () => finalRoute = new Route(document, Output.Load, Fault.DisposeOnce, terminal), 0,
                new MediaInputOwner(new SourceEnd(terminal)))), Request(true), token);
        }
        catch (Exception failure) { cleanup = failure; }
        Require(trace, "component-retained-cleanup-leaf", cleanup is not null
            && Leaves(cleanup).All(failure => ReferenceEquals(failure, terminal.Injected))
            && finalRoute is { ColorDraws: > 0, IsDisposed: false } && terminal.SourceReleases == 0, cleanup?.ToString());
        var acquisitions = 0; Exception? pendingFailure = null;
        try
        {
            await capture.CaptureWithReportAsync(_ =>
            {
                acquisitions++;
                return Task.FromResult(NativeSceneInput.CreateInSourceCoordinates(document, 0));
            }, Request(true), token);
        }
        catch (InvalidOperationException exception) when (exception.Message == "Capture cleanup is incomplete; dispose this owner before creating another.")
        { pendingFailure = exception; }
        Require(trace, "component-pending-refuses-before-acquisition", pendingFailure is not null && acquisitions == 0
            && terminal.SourceReleases == 0, pendingFailure?.ToString());
        await capture.DisposeAsync();
        Require(trace, "component-retained-native-before-source-retry", finalRoute is { IsDisposed: true }
            && terminal.NativeReleased && terminal.SourceReleases == 1 && terminal.DisposeCalls == 2);
        Require(trace, "component-cleanup-source-unchanged", source == Fingerprint(document));
    }

    /// <summary>Recursively flattens aggregate exceptions while retaining every non-aggregate exception as a leaf.</summary>
    /// <param name="failure">The cleanup or rendering failure to inspect.</param>
    /// <returns>The leaf exception objects in aggregate traversal order.</returns>
    private static IEnumerable<Exception> Leaves(Exception failure) => failure is AggregateException aggregate
        ? aggregate.InnerExceptions.SelectMany(Leaves) : [failure];

    private sealed class Ownership
    {
        internal Exception Injected { get; } = new InvalidOperationException("D1 component probe owned injected failure");
        internal bool NativeReleased { get; set; }
        internal int DisposeCalls { get; set; }
        internal int SourceReleases { get; set; }
    }

    /// <summary>Checks source retirement against the shared native-release state and counts source-release attempts.</summary>
    /// <param name="state">The ownership observations shared with the exact native draw route.</param>
    private sealed class SourceEnd(Ownership state) : IAsyncDisposable
    {
        /// <summary>Rejects retirement before native release, then counts the source release and rejects any repeat.</summary>
        /// <returns>An already completed operation after the first correctly ordered source release.</returns>
        public ValueTask DisposeAsync()
        {
            if (!state.NativeReleased) throw new InvalidOperationException("Source retired before its exact native route.");
            state.SourceReleases++;
            if (state.SourceReleases != 1) throw new InvalidOperationException("Source released more than once.");
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Builds the two exact role/sampler declarations needed by the production sharing branch.</summary>
    private static ModelDocument SharingDocument(Sharing sharing)
    {
        var pixels = new byte[8 * 8 * 4];
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                var offset = (y * 8 + x) * 4;
                var inside = x is >= 2 and <= 6 && y is >= 2 and <= 6;
                pixels[offset] = inside ? (byte)0 : (byte)255;
                pixels[offset + 1] = inside ? (byte)255 : (byte)0;
                pixels[offset + 3] = 255;
            }
        }
        var lower = new byte[4 * 4 * 4];
        for (var index = 0; index < lower.Length; index += 4) { lower[index + 2] = 255; lower[index + 3] = 255; }
        var image = new SceneImage("original red outside green window", PngExporter.WritePngToMemory(8, 8, pixels),
            mipLevels: sharing == Sharing.Separate ? [] : [new SceneImageMipLevel(4, 4, PngExporter.WritePngToMemory(4, 4, lower))]);
        var color = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            sharing == Sharing.Primary ? SceneTextureFilter.LinearMipmapLinear : SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        var data = color with { MinFilter = sharing == Sharing.Data ? SceneTextureFilter.LinearMipmapLinear : SceneTextureFilter.Nearest };
        SceneMaterial[] materials =
        [
            new("custom", Vector4.One, new SceneTextureBinding(0, 0), doubleSided: true),
            new("stock with declared data role", Vector4.One, new SceneTextureBinding(0, 0), doubleSided: true, unlit: false)
            { OcclusionTexture = new SceneTextureBinding(0, 1), OcclusionStrength = 0 }
        ];
        return Document("sharing-" + sharing, image, [color, data], materials,
            [Quad(-1, 0, 0, new Vector2(.25f), new Vector2(.5f)), Quad(0, 1, 1, new Vector2(.25f), new Vector2(.5f))]);
    }

    /// <summary>Two authored chains and eight custom panels, including a prepared pair absent from every source role.</summary>
    private static ModelDocument DeclaredMipViewsDocument()
    {
        var white = PngExporter.WritePngToMemory(2, 2, Enumerable.Repeat((byte)255, 16).ToArray());
        SceneImage[] images =
        [
            new("white then red", white, mipLevels:
                [new SceneImageMipLevel(1, 1, PngExporter.WritePngToMemory(1, 1, [255, 0, 0, 255]))]),
            new("white then blue", white, mipLevels:
                [new SceneImageMipLevel(1, 1, PngExporter.WritePngToMemory(1, 1, [0, 0, 255, 255]))])
        ];
        SceneSampler[] samplers =
        [
            new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest),
            new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.NearestMipmapNearest, SceneTextureFilter.Nearest)
        ];
        SceneMaterial[] materials =
        [
            new("material level zero", Vector4.One, new SceneTextureBinding(0, 0), doubleSided: true, unlit: false)
                { OcclusionTexture = new SceneTextureBinding(0, 0) },
            new("material authored mip", Vector4.One, new SceneTextureBinding(0, 1), doubleSided: true, unlit: false)
                { OcclusionTexture = new SceneTextureBinding(0, 1) },
            new("ordinary authored source", Vector4.One, new SceneTextureBinding(1, 1), doubleSided: true, unlit: false)
                { OcclusionTexture = new SceneTextureBinding(1, 1) }
        ];
        var primitives = new List<ScenePrimitive>(8);
        for (var panel = 0; panel < 8; panel++)
        {
            var materialIndex = panel switch
            {
                < 4 => 2,
                < 6 => 0,
                _ => 1
            };
            primitives.Add(Quad(-1 + panel * .25f, -.75f + panel * .25f, materialIndex,
                Vector2.Zero, Vector2.One));
        }
        return new ModelDocument("component probe", "declared mip views",
            [new SceneDefinition("declared mip views", [0])],
            [new SceneNode("declared mip views", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("declared mip views", primitives)], materials, images, samplers);
    }

    /// <summary>One original image, one sampler, custom left half and ordinary stock right half.</summary>
    private static ModelDocument Pair(string id, SceneImage image, SceneSampler sampler,
        Vector2? origin = null, Vector2? span = null)
    {
        var start = origin ?? Vector2.Zero; var scale = span ?? Vector2.One;
        SceneMaterial[] materials =
        [new("custom", Vector4.One, new SceneTextureBinding(0, 0), doubleSided: true),
         new("stock", Vector4.One, new SceneTextureBinding(0, 0), doubleSided: true)];
        return Document(id, image, [sampler], materials, [Quad(-1, 0, 0, start, scale), Quad(0, 1, 1, start, scale)]);
    }

    /// <summary>One tiny texture and 185 distinct effective role tables reach the physical sampler boundary exactly.</summary>
    private static ModelDocument CapDocument(bool overflow)
    {
        SceneTextureWrap[] wraps = [SceneTextureWrap.ClampToEdge, SceneTextureWrap.Repeat, SceneTextureWrap.MirroredRepeat];
        SceneTextureFilter[] magnifications = [SceneTextureFilter.Nearest, SceneTextureFilter.Linear];
        var samplers = (from u in wraps
                        from v in wraps
                        from magnification in magnifications
                        where u != SceneTextureWrap.Repeat || v != SceneTextureWrap.Repeat
                            || magnification != SceneTextureFilter.Linear
                        select new SceneSampler(u, v, SceneTextureFilter.LinearMipmapLinear, magnification))
            .Take(11).ToArray();
        if (overflow)
        {
            // Index ten is Repeat/MirroredRepeat/Linear: changing only its component's mip filter adds one descriptor.
            // Distance filtering keeps the same display description and every material table.
            samplers[10] = samplers[10] with { MinFilter = SceneTextureFilter.Linear };
        }
        var materials = new SceneMaterial[184];
        for (var index = 0; index < materials.Length; index++)
        {
            var key = index + 1;
            var color = Binding(key % 12);
            var occlusion = Binding(key / 12 % 12);
            var emissive = Binding(key / 144);
            materials[index] = new SceneMaterial("role tuple " + key, Vector4.One, color,
                doubleSided: true, unlit: index == 0)
            {
                OcclusionTexture = occlusion,
                EmissiveTexture = emissive
            };
        }
        // Keys 1..184 encode different base/occlusion/emissive slots; all other roles are default.
        // Key zero is the renderer's fallback. The first custom quad has only its base-color texture.
        var primitives = new List<ScenePrimitive> { Quad(-1, 0, 0, Vector2.Zero, Vector2.One) };
        for (var index = 1; index < materials.Length; index++)
        {
            // Keep every stock primitive selected, outside the camera, as in the original cap witness.
            primitives.Add(Quad(2 + index / 128f, 2 + (index + .5f) / 128f, index, Vector2.Zero, Vector2.One));
        }
        return Document("sampler-cap", Image(1, [255, 255, 255, 255]), samplers, materials, primitives);

        // <summary>Maps a radix-twelve digit to a nondefault source description, reserving zero for an absent role.</summary>
        // <param name="digit">Zero through eleven from the fixture's bounded material key.</param>
        // <returns>The shared texel and exact sampler identity, or the role's default binding.</returns>
        static SceneTextureBinding? Binding(int digit) => digit == 0 ? null : new SceneTextureBinding(0, digit - 1);
    }

    /// <summary>Builds a two-triangle quad at Z zero spanning Y from minus one to one with explicit horizontal bounds and UV extent.</summary>
    /// <param name="left">The left X coordinate.</param>
    /// <param name="right">The right X coordinate.</param>
    /// <param name="material">The material index assigned to the primitive.</param>
    /// <param name="origin">The top-left UV coordinate.</param>
    /// <param name="span">The UV extent, with V increasing toward the bottom vertices.</param>
    /// <returns>The quad with unit-Z normals and white vertex colors.</returns>
    private static ScenePrimitive Quad(float left, float right, int material, Vector2 origin, Vector2 span)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(left, -1, 0), Vector3.UnitZ, Vector4.One, origin + new Vector2(0, span.Y)),
            new(new Vector3(right, -1, 0), Vector3.UnitZ, Vector4.One, origin + span),
            new(new Vector3(right, 1, 0), Vector3.UnitZ, Vector4.One, origin + new Vector2(span.X, 0)),
            new(new Vector3(left, 1, 0), Vector3.UnitZ, Vector4.One, origin)
        ];
        return new ScenePrimitive("probe-quad", vertices, [0, 1, 2, 0, 2, 3], material);
    }

    /// <summary>Builds a one-scene, one-node component-probe model using the supplied primitives, materials, image and samplers.</summary>
    /// <param name="id">The model, scene, node and mesh label.</param>
    /// <param name="image">The single source image.</param>
    /// <param name="samplers">The sampler declarations.</param>
    /// <param name="materials">The material declarations.</param>
    /// <param name="primitives">The ordered primitives placed in the single mesh.</param>
    /// <returns>The assembled probe document.</returns>
    private static ModelDocument Document(string id, SceneImage image, SceneSampler[] samplers,
        SceneMaterial[] materials, IEnumerable<ScenePrimitive> primitives) => new("component probe", id,
        [new SceneDefinition(id, [0])], [new SceneNode(id, Matrix4x4.Identity, meshIndex: 0)],
        [new SceneMesh(id, primitives)], materials, [image], samplers);

    /// <summary>Encodes the supplied square RGBA8 fixture pixels as a PNG-backed scene image.</summary>
    /// <param name="size">The image width and height.</param>
    /// <param name="pixels">The square image pixel bytes.</param>
    /// <returns>The image labeled as literal RGBA8 content.</returns>
    private static SceneImage Image(int size, byte[] pixels) => new("literal RGBA8", PngExporter.WritePngToMemory(size, size, pixels));
    /// <summary>Creates the fixed probe preparation budgets with either recommended distance filtering or declared sampling.</summary>
    /// <param name="filtered">Whether to request recommended distance filtering.</param>
    /// <returns>The preparation options used by the component captures.</returns>
    private static NativeScenePreparationOptions Preparation(bool filtered) => new(Megabyte, (int)Megabyte, 4 * Megabyte)
        { DisplayFiltering = filtered ? NativeSceneDisplayFiltering.Recommended : NativeSceneDisplayFiltering.Declared };
    /// <summary>Creates the square orthographic probe capture with fixed geometry and depth limits and the supplied texture-allocation budget.</summary>
    /// <param name="filtered">Whether preparation requests recommended distance filtering.</param>
    /// <param name="budget">The native texture and retained staging allocation limit.</param>
    /// <returns>The capture request looking toward the fixture from positive Z.</returns>
    private static NativeSceneCaptureRequest Request(bool filtered, ulong budget = 4 * (ulong)Megabyte) => new(Size, Size,
        new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, .1f, 10), Vector3.Zero, Vector3.UnitZ, 0, Vector3.One))
        { Preparation = Preparation(filtered), Limits = new NativeSceneLimits(4 * (ulong)Megabyte, budget, 4 * (ulong)Megabyte) };
    /// <summary>Reuses the capture defaults while exposing a border around the unchanged sharing geometry.</summary>
    private static NativeSceneCaptureRequest Request(bool filtered, ulong budget, IScreenBackgroundSource background)
    {
        var request = Request(filtered, budget);
        var appearance = request.Appearance.WithCamera(request.Appearance.Camera, CameraLens.Orthographic(3, .1f, 10))
            .WithScreenBackground(background);
        return new NativeSceneCaptureRequest(request.Width, request.Height, appearance)
            { Preparation = request.Preparation, Limits = request.Limits };
    }
    /// <summary>Checks the requested pixel for an exact RGB match and fully opaque alpha.</summary>
    /// <param name="image">The decoded RGBA capture.</param>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    /// <param name="r">The expected red byte.</param>
    /// <param name="g">The expected green byte.</param>
    /// <param name="b">The expected blue byte.</param>
    /// <returns>Whether all four component requirements hold.</returns>
    private static bool Pixel(DecodedImage image, int x, int y, byte r, byte g, byte b) => PixelNear(image, x, y, r, g, b, 0);
    /// <summary>Checks each RGB byte against an inclusive tolerance while requiring alpha to equal 255 exactly.</summary>
    /// <param name="image">The decoded RGBA capture.</param>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    /// <param name="r">The expected red byte.</param>
    /// <param name="g">The expected green byte.</param>
    /// <param name="b">The expected blue byte.</param>
    /// <param name="tolerance">The allowed absolute difference for each RGB component.</param>
    /// <returns>Whether the pixel satisfies the RGB and alpha checks.</returns>
    private static bool PixelNear(DecodedImage image, int x, int y, byte r, byte g, byte b, int tolerance)
    {
        var pixel = image.Pixels.Span.Slice((y * image.Width + x) * 4, 4);
        return Math.Abs(pixel[0] - r) <= tolerance && Math.Abs(pixel[1] - g) <= tolerance
            && Math.Abs(pixel[2] - b) <= tolerance && pixel[3] == 255;
    }

    /// <summary>Hashes explicit bounded fixture fields and encoded bytes; no span-valued model property is serialized.</summary>
    private static string Fingerprint(ModelDocument document)
    {
        var snapshot = new
        {
            document.SourceFormat, document.Name, document.DefaultSceneIndex, document.Scenes,
            Nodes = document.Nodes.Select(n => new { n.Name, n.Visible, n.LocalTransform, n.Children, n.MeshIndex }),
            Meshes = document.Meshes.Select(m => new { m.Name, Primitives = m.Primitives.Select(p => new
                { p.Name, p.Vertices, p.Indices, p.MaterialIndex, p.ColorEncoding, p.NormalMode, p.Purpose }) }),
            Materials = document.Materials.Select(m => new
            {
                m.Name,
                m.BaseColor,
                m.Texture,
                m.AlphaMode,
                m.AlphaCutoff,
                m.DoubleSided,
                m.Unlit,
                m.LightingModel,
                m.OcclusionTexture,
                m.OcclusionStrength,
                m.EmissiveTexture
            }),
            document.Samplers,
            Images = document.Images.Select(i => new { i.Name, Bytes = i.CopyContent(),
                Mips = i.MipLevels.Select(m => new { m.Width, m.Height, Bytes = m.CopyContent() }) })
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, FingerprintOptions);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    /// <summary>Resource-free fixture route; the existing renderer retains, records and retires its only native owner.</summary>
    private sealed class Route : IDirect3D12NativeSceneDrawRoute
    {
        private const int ConstantWords = 20;
        private readonly Output _output;
        private readonly Fault _fault;
        private readonly Ownership _ownership;
        private readonly CancellationTokenSource? _cancelAfterRecord;
        private ShaderPipelineResources? _pipelines;
        private int? _thread;
        private uint _samples;
        private bool _attempted;
        private bool _ready;
        private bool _stopping;
        internal int ColorDraws { get; private set; }
        internal bool IsDisposed { get; private set; }
        internal SceneTextureResources.AllocationSnapshot? Snapshot { get; private set; }
        internal ulong? ScreenBackgroundAllocationBytes { get; private set; }
        private ModelDocument SourceDocument { get; }
        /// <summary>Exposes the exact source document retained by this draw route.</summary>
        ModelDocument INativeSceneDrawRoute.Document => SourceDocument;
        public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }

        /// <summary>Validates the first primitive and material against the selected opaque probe profile and declares either one routed primitive or the eight mip-view witnesses.</summary>
        /// <param name="document">The fixture document retained by reference.</param>
        /// <param name="output">The shader witness mode and associated lighting profile.</param>
        /// <param name="fault">The deliberate initialization, recording or disposal fault to inject.</param>
        /// <param name="ownership">The shared cleanup observations, or null to create independent state.</param>
        /// <param name="cancelAfterRecord">An optional cancellation source triggered after successful color recording.</param>
        internal Route(ModelDocument document, Output output, Fault fault = Fault.None, Ownership? ownership = null,
            CancellationTokenSource? cancelAfterRecord = null)
        {
            var p = document.Meshes[0].Primitives[0];
            var m = document.Materials[p.MaterialIndex!.Value];
            var lightingMatches = output == Output.DeclaredMipViews
                ? !m.Unlit && m.LightingModel == SceneLightingModel.Lambert
                : m.Unlit && !m.HasLightingMaps;
            if (m.AlphaMode != SceneAlphaMode.Opaque || !m.DoubleSided
                || !lightingMatches
                || m.Texture is null || p.Attributes.Count != 0 || p.Faces is not null || p.PointIndices is not null)
                throw new ArgumentException("Component probe requires its opaque custom quad and declared lighting profile.",
                    nameof(document));
            SourceDocument = document; _output = output; _fault = fault; _ownership = ownership ?? new Ownership();
            _cancelAfterRecord = cancelAfterRecord;
            Primitives = output == Output.DeclaredMipViews
                ? Array.AsReadOnly(Enumerable.Range(0, 8).Select(index => new NativeScenePrimitiveDrawRoute(0, index, [])).ToArray())
                : Array.AsReadOnly(new[] { new NativeScenePrimitiveDrawRoute(0, 0, []) });
        }

        /// <summary>Initializes the route once on the current thread, creating its root signature and four winding/pass pipelines with cancellation deliberately detached from the probe token.</summary>
        /// <param name="context">The renderer-owned device preparation context.</param>
        /// <param name="sampleCount">The nonzero color-pass sample count.</param>
        public void Initialize(in Direct3D12PreparationContext context, uint sampleCount)
        {
            ObjectDisposedException.ThrowIf(_stopping, this);
            if (_attempted) throw new InvalidOperationException("Component probe route initializes once.");
            ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
            _attempted = true; _thread = Environment.CurrentManagedThreadId; _samples = sampleCount;
            _pipelines = new ShaderPipelineResources(context.Device, 4);
            // This synchronous setup is detached from the fixture token, which cancels only after RecordColor.
            // Keep initialization and failure cleanup reachable before that deliberate cancellation point.
            var tableLength = _output == Output.DeclaredMipViews ? (uint)NativeSceneMaterialLayout.TextureCount : 1u;
            _pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
                RootSignatureFlags.AllowInputAssemblerInputLayout,
                [new RootParameter1(new RootConstants(0, 0, ConstantWords), ShaderVisibility.All),
                 new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ShaderResourceView, tableLength, 0)), ShaderVisibility.Pixel),
                 new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.Sampler, tableLength, 0)), ShaderVisibility.Pixel)], [])),
                cancellationToken: CancellationToken.None);
            if (_fault == Fault.Initialize) throw _ownership.Injected;
            var source = new ShaderSource("component-probe.hlsl",
                _output == Output.DeclaredMipViews ? Shader + DeclaredMipViewsShader : Shader);
            var vertex = ShaderCompiler.CompileSource(source, "VSMain", "vs_5_1", cancellationToken: CancellationToken.None);
            var color = ShaderCompiler.CompileSource(source,
                _output == Output.DeclaredMipViews ? "PSDeclaredMipViews" : "PSColor", "ps_5_1",
                cancellationToken: CancellationToken.None);
            var inspection = ShaderCompiler.CompileSource(source, "PSInspection", "ps_5_1", cancellationToken: CancellationToken.None);
            for (var winding = 0; winding < 2; winding++)
            {
                _pipelines.CreateGraphics(winding, Describe(winding, false, vertex, color), CancellationToken.None);
                _pipelines.CreateGraphics(winding + 2, Describe(winding, true, vertex, inspection), CancellationToken.None);
            }
            _ready = true;
        }

        /// <summary>Checks route readiness and stable allocation observations, skips soft-only draws, then records and counts a color draw before any configured fault or cancellation.</summary>
        /// <param name="context">The color draw context; inspection passes are rejected.</param>
        public void RecordColor(in NativeSceneDrawContext context)
        {
            Verify();
            if (context.Pass == NativeSceneDrawPass.Inspection) throw new InvalidOperationException("Wrong component color pass.");
            if (context.Pass == NativeSceneDrawPass.SoftOnly) return;
            var current = context.TextureAllocationSnapshot;
            if (Snapshot is { } prior && current != prior) throw new InvalidOperationException("Component graph changed between draws.");
            Snapshot = current;
            var backgroundBytes = context.ScreenBackgroundAllocationBytes;
            if (ScreenBackgroundAllocationBytes is { } priorBackground && backgroundBytes != priorBackground)
                throw new InvalidOperationException("Component background allocation changed between draws.");
            ScreenBackgroundAllocationBytes = backgroundBytes;
            Record(in context, false); ColorDraws++;
            if (_fault == Fault.Record) throw _ownership.Injected;
            _cancelAfterRecord?.Cancel();
        }

        /// <summary>Checks route readiness and records only an inspection-pass draw.</summary>
        /// <param name="context">The inspection draw context.</param>
        public void RecordInspection(in NativeSceneDrawContext context)
        {
            Verify();
            if (context.Pass != NativeSceneDrawPass.Inspection) throw new InvalidOperationException("Wrong component inspection pass.");
            Record(in context, true);
        }

        /// <summary>Checks thread ownership and latches stopping before counting disposal; an injected first failure retains native resources for retry, while successful disposal marks native release.</summary>
        public void Dispose()
        {
            VerifyThread(); _stopping = true; _ownership.DisposeCalls++;
            // Deliberately throw synchronously before native release; the explicit retry must retain this identity.
            if (_fault == Fault.DisposeOnce && _ownership.DisposeCalls == 1) throw _ownership.Injected;
            _pipelines?.Dispose();
            IsDisposed = true; _ownership.NativeReleased = true;
        }

        /// <summary>Rejects calls from another thread once initialization has established the pipeline owner thread.</summary>
        private void VerifyThread()
        {
            if (_thread is { } id && id != Environment.CurrentManagedThreadId)
                throw new InvalidOperationException("Component pipelines belong to their initialization thread.");
        }
        /// <summary>Requires the initialization thread, a route that has not begun stopping and completed pipeline initialization.</summary>
        private void Verify()
        {
            VerifyThread(); ObjectDisposedException.ThrowIf(_stopping, this);
            if (!_ready) throw new InvalidOperationException("Component route is not ready.");
        }

        /// <summary>Describes an unculled opaque triangle pipeline with depth writes, fixed vertex layout and the color or integer-inspection target format.</summary>
        /// <param name="winding">Zero selects counterclockwise front faces; other values select clockwise front faces.</param>
        /// <param name="inspection">Whether to use the single-sample integer inspection target.</param>
        /// <param name="vertex">The compiled vertex shader bytes.</param>
        /// <param name="pixel">The compiled pass-specific pixel shader bytes.</param>
        /// <returns>The pipeline description bound to this route root signature.</returns>
        private GraphicsPipelineStateDescription Describe(int winding, bool inspection, byte[] vertex, byte[] pixel)
        {
            var blend = BlendDescription.Opaque; var target = blend.RenderTarget[0]; target.BlendEnable = false; blend.RenderTarget[0] = target;
            return new GraphicsPipelineStateDescription
            {
                RootSignature = _pipelines!.RootSignature, VertexShader = vertex, PixelShader = pixel, BlendState = blend,
                RasterizerState = new RasterizerDescription { FillMode = FillMode.Solid, CullMode = CullMode.None,
                    FrontCounterClockwise = winding == 0, DepthClipEnable = true, MultisampleEnable = !inspection && _samples > 1 },
                DepthStencilState = new DepthStencilDescription { DepthEnable = true, DepthWriteMask = DepthWriteMask.All,
                    DepthFunc = ComparisonFunction.LessEqual, StencilEnable = false },
                InputLayout = new InputLayoutDescription(
                    new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
                    new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0)),
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [inspection ? Format.R32G32B32A32_UInt : Format.B8G8R8A8_UNorm_SRgb],
                DepthStencilFormat = Format.D32_Float, SampleDescription = new SampleDescription(inspection ? 1 : _samples, 0),
                SampleMask = uint.MaxValue
            };
        }

        /// <summary>Validates the exact fixture instance and target, binds its selected texture view and pipeline, writes matrix and witness constants, and issues the indexed triangle draw.</summary>
        /// <param name="context">The renderer-owned draw context and command list.</param>
        /// <param name="inspection">Whether the target and pipeline must use the inspection format.</param>
        private void Record(in NativeSceneDrawContext context, bool inspection)
        {
            var primitiveIndex = context.Instance.PrimitiveIndex;
            if (!ReferenceEquals(context.Pose.Document, SourceDocument) || context.Instance.MeshIndex != 0
                || (_output == Output.DeclaredMipViews ? primitiveIndex is < 0 or >= 8 : primitiveIndex != 0)
                || context.Wireframe
                || context.ColorFormat != (inspection ? Format.R32G32B32A32_UInt : Format.B8G8R8A8_UNorm_SRgb)
                || context.DepthFormat != Format.D32_Float || context.SampleCount != (inspection ? 1 : _samples))
                throw new InvalidOperationException("Component callback differs from its exact opaque fixture/target.");
            var commands = context.Commands;
            commands.SetPipelineState(_pipelines!.GetPipeline((context.WindingClockwise ? 1 : 0) + (inspection ? 2 : 0)));
            commands.SetGraphicsRootSignature(_pipelines.RootSignature);
            if (_output == Output.DeclaredMipViews)
            {
                if (primitiveIndex < 4)
                    context.BindTextureAndSampler(1, 2, new SceneTextureBinding(1, primitiveIndex < 2 ? 0 : 1),
                        linear: (primitiveIndex & 1) != 0);
                else
                    context.BindMaterialTexturesAndSamplers(1, 2);
            }
            else context.BindBaseColorLevelZeroAndSampler(1, 2);
            var m = context.ViewProjection;
            ReadOnlySpan<float> matrix = stackalloc float[] { m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
                m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44 };
            for (var index = 0; index < matrix.Length; index++)
                commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(matrix[index]), (uint)index);
            commands.SetGraphicsRoot32BitConstant(0, (uint)context.InstanceIndex + 1, 16);
            commands.SetGraphicsRoot32BitConstant(0, (uint)context.InspectionFaces, 17);
            commands.SetGraphicsRoot32BitConstant(0, (uint)_output, 18);
            commands.SetGraphicsRoot32BitConstant(0,
                _output == Output.DeclaredMipViews && primitiveIndex >= 4 ? (uint)(primitiveIndex & 1) : 0u, 19);
            commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.BindGeometry(); commands.DrawIndexedInstanced((uint)context.Primitive.Indices.Count, 1, 0, 0, 0);
        }

        private const string Shader = """
            cbuffer Probe : register(b0) { row_major float4x4 ViewProjection; uint InstanceWord; uint Faces; uint Mode; uint Pad; };
            Texture2D<float4> Original : register(t0);
            SamplerState Declared : register(s0);
            struct Vertex { float3 Position : POSITION0; float2 Uv : TEXCOORD0; };
            struct Pixel { float4 Position : SV_Position; float2 Uv : TEXCOORD0; };
            Pixel VSMain(Vertex v) { Pixel p; p.Position = mul(float4(v.Position,1), ViewProjection); p.Uv = v.Uv; return p; }
            float LinearByte(uint b) { float s = b / 255.0; return s <= 0.04045 ? s / 12.92 : pow((s + 0.055) / 1.055, 2.4); }
            float4 PSColor(Pixel p) : SV_Target
            {
                uint width, height; Original.GetDimensions(width, height);
                // Evaluate Sample and derivatives in uniform control flow; Mode is one draw's root constant.
                float4 sampled = Original.Sample(Declared, p.Uv);
                float rho = max(length(ddx(p.Uv) * float2(width,height)), length(ddy(p.Uv) * float2(width,height)));
                uint cell = uint(p.Position.x) / 2 + (uint(p.Position.y) / 4) * 16;
                if (Mode == 1) { float b = LinearByte(cell & 255); return float4(b,b,b,1); }
                if (Mode == 2)
                {
                    uint word = cell / 4; uint4 bits = asuint(Original.Load(int3(min(word / 4, width - 1),0,0)));
                    uint b = (bits[word & 3] >> ((cell & 3) * 8)) & 255;
                    float encoded = LinearByte(b); return float4(encoded,encoded,encoded,1);
                }
                if (Mode == 3)
                {
                    if (rho < 4) return float4(1,0,1,1);
                    if (p.Position.y < 4) return float4(0,1,0,1);
                    return float4(sampled.rgb,1);
                }
                return float4(Original.Load(int3(0,0,0)).rgb,1);
            }
            uint4 PSInspection(Pixel p, uint primitiveIndex : SV_PrimitiveID, bool front : SV_IsFrontFace) : SV_Target
            {
                if ((Faces == 1 && !front) || (Faces == 2 && front)) discard;
                uint depth = asuint(p.Position.z); return uint4(InstanceWord, primitiveIndex + 1, depth, depth);
            }
            """;

        private const string DeclaredMipViewsShader = """

            Texture2D<float4> LinearData : register(t2);
            SamplerState LinearDataSampler : register(s2);
            float4 PSDeclaredMipViews(Pixel p) : SV_Target
            {
                if (Pad != 0) return float4(LinearData.SampleLevel(LinearDataSampler, p.Uv, 1).rgb, 1);
                return float4(Original.SampleLevel(Declared, p.Uv, 1).rgb, 1);
            }
            """;
    }
}
