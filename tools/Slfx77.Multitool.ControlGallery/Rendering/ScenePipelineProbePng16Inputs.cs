using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Assembles independent sixteen-bit PNG samples and analytic expectations for native precision checks.</summary>
internal static class ScenePipelineProbePng16Inputs
{
    /// <summary>Checks actual Windows decoding, straight alpha, both interpretations, mip contents and retained memory bounds.</summary>
    /// <param name="source">Frozen triangle used to make every image reachable.</param>
    /// <param name="token">The probe lifetime, including each awaited native decoder operation.</param>
    /// <returns>Measured float samples and explicit expected values; any mismatch fails the probe.</returns>
    internal static async Task<JsonArray> VerifyPreparationAsync(ScenePrimitive source, CancellationToken token)
    {
        var evidence = new JsonArray();
        foreach (var item in DecodeCases())
        {
            try
            {
                var pixels = await PrepareAsync(MixedDocument(source, item.Image, false), 64, token);
                evidence.Add(VerifyLevel(item.Id + "-color", pixels.GetMipLevels(0, false)[0], Expected(item.Rgba, color: true), failImmediately: false));
                evidence.Add(VerifyLevel(item.Id + "-data", pixels.GetMipLevels(0, true)[0], Expected(item.Rgba, color: false), failImmediately: false));
                var color = pixels.GetMipLevels(0, false)[0].Pixels.Span;
                var data = pixels.GetMipLevels(0, true)[0].Pixels.Span;
                var distinct = BinaryPrimitives.ReadSingleLittleEndian(color) != BinaryPrimitives.ReadSingleLittleEndian(color[16..]) &&
                    BinaryPrimitives.ReadSingleLittleEndian(data) != BinaryPrimitives.ReadSingleLittleEndian(data[16..]);
                evidence.Add(new JsonObject { ["case"] = item.Id + "-ownership-and-precision",
                    ["retainedBytes"] = pixels.PixelBytes, ["images"] = pixels.Images.Count, ["adjacentSamplesDistinct"] = distinct,
                    ["passed"] = pixels.PixelBytes == 64 && pixels.Images.Count == 1 && distinct });
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                evidence.Add(new JsonObject { ["case"] = item.Id + "-decode-failure", ["passed"] = false,
                    ["error"] = error.ToString() });
            }
        }
        if (evidence.Any(item => item!["passed"]?.GetValue<bool>() == false))
            throw new InvalidOperationException("PNG16 layout checks failed; complete bounded decoded-layout evidence: " + evidence.ToJsonString());
        foreach (var authored in new[] { false, true })
        {
            var image = authored ? AuthoredImage() : Image("png16-generated", 2, 2, 6, GeneratedSamples());
            var document = MixedDocument(source, image, true);
            var rejected = false;
            try { await PrepareAsync(document, 159, token); }
            catch (InvalidDataException) { rejected = true; }
            if (!rejected) throw new InvalidOperationException("A 160-byte float mip owner admitted a 159-byte budget.");
            var pixels = await PrepareAsync(document, 160, token);
            if (pixels.PixelBytes != 160) throw new InvalidOperationException("Float mip variants were not charged exactly once each.");
            foreach (var color in new[] { false, true })
            {
                var levels = pixels.GetMipLevels(0, linear: !color);
                if (levels.Count != 2 || levels[1].Width != 1 || levels[1].Height != 1)
                    throw new InvalidOperationException("The sixteen-bit source lost its exact mip dimensions.");
                var prefix = (authored ? "authored" : "generated") + (color ? "-color" : "-data");
                var expectedBase = Expected(GeneratedSamples(), color);
                evidence.Add(VerifyLevel(prefix + "-base", levels[0], expectedBase));
                var expectedTail = authored ? Expected([32768, 16384, 49152, 65535], color)
                    : Enumerable.Range(0, 4).Select(channel => Enumerable.Range(0, 4).Average(pixel => expectedBase[pixel * 4 + channel])).ToArray();
                evidence.Add(VerifyLevel(prefix + "-tail", levels[1], expectedTail));
            }
            evidence.Add(new JsonObject { ["case"] = authored ? "authored-budget" : "generated-budget",
                ["retainedBytes"] = pixels.PixelBytes, ["oneByteUnderRejected"] = rejected });
        }
        await VerifyMixedDepthAsync(source, evidence, token);
        return evidence;
    }

    /// <summary>Checks float promotion when precisely one authored level has sixteen-bit samples.</summary>
    /// <param name="source">Frozen triangle selecting both color and data roles.</param>
    /// <param name="evidence">Bounded preparation evidence receiving each actual level's samples.</param>
    /// <param name="token">Probe cancellation retained through native decoding.</param>
    private static async Task VerifyMixedDepthAsync(ScenePrimitive source, JsonArray evidence, CancellationToken token)
    {
        foreach (var baseDepth in new[] { 8, 16 })
        {
            var tailDepth = baseDepth == 8 ? 16 : 8;
            ushort[] baseSamples = baseDepth == 16 ? GeneratedSamples()
                : [0, 0, 0, 0, 128, 128, 128, 64, 0, 0, 0, 128, 128, 128, 128, 255];
            ushort[] tailSamples = tailDepth == 16 ? [32768, 16384, 49152, 65535] : [128, 64, 192, 255];
            var id = "mixed-base" + baseDepth + "-tail" + tailDepth;
            var image = new SceneImage(id, Png(2, 2, 6, baseSamples, baseDepth), mipLevels:
                [new SceneImageMipLevel(1, 1, Png(1, 1, 6, tailSamples, tailDepth))]);
            var document = MixedDocument(source, image, true);
            var rejected = false;
            try { await PrepareAsync(document, 159, token); }
            catch (InvalidDataException) { rejected = true; }
            if (!rejected) throw new InvalidOperationException(id + " did not budget both promoted mip chains.");
            var pixels = await PrepareAsync(document, 160, token);
            if (pixels.PixelBytes != 160) throw new InvalidOperationException(id + " retained an incorrect promoted byte count.");
            // An eight-bit sample k is exactly the sixteen-bit normalized rational (k * 257) / 65535.
            var expectedBase = baseDepth == 16 ? baseSamples : baseSamples.Select(value => (ushort)(value * 257)).ToArray();
            var expectedTail = tailDepth == 16 ? tailSamples : tailSamples.Select(value => (ushort)(value * 257)).ToArray();
            foreach (var color in new[] { false, true })
            {
                var levels = pixels.GetMipLevels(0, linear: !color);
                if (levels.Count != 2 || levels[0].Width != 2 || levels[0].Height != 2 ||
                    levels[1].Width != 1 || levels[1].Height != 1)
                    throw new InvalidOperationException(id + " changed the authored mip dimensions.");
                var prefix = id + (color ? "-color" : "-data");
                evidence.Add(VerifyLevel(prefix + "-base", levels[0], Expected(expectedBase, color)));
                evidence.Add(VerifyLevel(prefix + "-tail", levels[1], Expected(expectedTail, color)));
            }
            evidence.Add(new JsonObject { ["case"] = id + "-budget", ["baseBitDepth"] = baseDepth,
                ["tailBitDepth"] = tailDepth, ["retainedBytes"] = pixels.PixelBytes, ["oneByteUnderRejected"] = rejected });
        }
    }

    /// <summary>Prepares the actual selected scene through Windows decoding with a caller-specified aggregate limit.</summary>
    /// <param name="document">The exact source image and material roles.</param><param name="budget">Maximum retained pixel bytes.</param>
    /// <param name="token">Probe cancellation.</param><returns>Actual production upload pixels.</returns>
    private static Task<SceneTexturePixels> PrepareAsync(ModelDocument document, long budget, CancellationToken token)
    {
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return SceneTexturePixels.PrepareAsync(pose, 1024 * 1024, budget, token);
    }

    /// <summary>Expands independently specified RGBA words to double-precision color/data expectations without premultiplication.</summary>
    /// <param name="rgba">Literal expected source samples.</param><param name="color">Whether RGB uses the standard sRGB curve.</param>
    /// <returns>Expected linear float lanes before representational rounding.</returns>
    private static double[] Expected(ushort[] rgba, bool color) => rgba.Select((value, lane) =>
        color && lane % 4 != 3 ? Color(value / 65535.0) : value / 65535.0).ToArray();

    /// <summary>Checks every actual float lane against an independent double oracle and records both domains.</summary>
    /// <param name="id">Stable evidence case name.</param><param name="level">Actual retained Windows-derived upload level.</param>
    /// <param name="expected">Independent linear sample expectations.</param>
    /// <param name="failImmediately">Whether to throw after recording the complete level or allow the caller to aggregate layout failures.</param>
    /// <returns>Bounded exact observed sample evidence, including all failed lanes.</returns>
    private static JsonObject VerifyLevel(string id, SceneTextureLevel level, double[] expected, bool failImmediately = true)
    {
        if (!level.IsLinearFloat || level.BytesPerPixel != 16 || level.Pixels.Length != expected.Length * sizeof(float))
            throw new InvalidOperationException(id + " lost float32 sample storage.");
        var actual = new JsonArray();
        var wanted = new JsonArray();
        var failedLanes = new JsonArray();
        var maximumError = 0.0;
        for (var lane = 0; lane < expected.Length; lane++)
        {
            var sample = BinaryPrimitives.ReadSingleLittleEndian(level.Pixels.Span[(lane * sizeof(float))..]);
            var error = Math.Abs(sample - expected[lane]);
            if (!float.IsFinite(sample) || error > 0.0000002) failedLanes.Add(lane);
            if (float.IsFinite(sample)) maximumError = Math.Max(maximumError, error);
            actual.Add(float.IsFinite(sample) ? JsonValue.Create(sample)
                : JsonValue.Create(sample.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            wanted.Add(expected[lane]);
        }
        var result = new JsonObject { ["case"] = id, ["size"] = new JsonArray(level.Width, level.Height),
            ["actualLinearRgba"] = actual, ["expectedLinearRgba"] = wanted,
            ["maximumAbsoluteError"] = maximumError, ["allowedAbsoluteError"] = 0.0000002,
            ["failedLanes"] = failedLanes, ["passed"] = failedLanes.Count == 0 };
        if (failImmediately && failedLanes.Count != 0)
            throw new InvalidOperationException("PNG level failed independent sample oracle: " + result.ToJsonString());
        return result;
    }

    /// <summary>Creates all legal high-precision color layouts and transparency keys with adjacent low-byte values and straight alpha.</summary>
    /// <returns>Encoded inputs and independently expanded expected RGBA samples before transfer conversion.</returns>
    internal static IEnumerable<(string Id, SceneImage Image, ushort[] Rgba)> DecodeCases()
    {
        yield return ("gray16", Image("gray16", 2, 1, 0, [32768, 32769]),
            [32768, 32768, 32768, 65535, 32769, 32769, 32769, 65535]);
        yield return ("rgb16", Image("rgb16", 2, 1, 2, [32768, 16384, 65535, 32769, 16385, 65534]),
            [32768, 16384, 65535, 65535, 32769, 16385, 65534, 65535]);
        yield return ("gray-alpha16", Image("gray-alpha16", 2, 1, 4, [32768, 0, 32769, 32769]),
            [32768, 32768, 32768, 0, 32769, 32769, 32769, 32769]);
        yield return ("rgba16", Image("rgba16", 2, 1, 6, [32768, 16384, 65535, 0, 32769, 16385, 65534, 32769]),
            [32768, 16384, 65535, 0, 32769, 16385, 65534, 32769]);
        yield return ("gray16-trns", Image("gray16-trns", 2, 1, 0, [32768, 32769], transparency: [0x80, 0x00]),
            [32768, 32768, 32768, 0, 32769, 32769, 32769, 65535]);
        yield return ("rgb16-trns", Image("rgb16-trns", 2, 1, 2, [32768, 16384, 65535, 32769, 16385, 65534],
                transparency: [0x80, 0x00, 0x40, 0x00, 0xff, 0xff]),
            [32768, 16384, 65535, 0, 32769, 16385, 65534, 65535]);
    }

    /// <summary>Creates four pixels whose low alpha does not erase color and whose color/data filtered averages differ.</summary>
    /// <returns>Explicit source-order RGBA samples in the sixteen-bit integer domain.</returns>
    internal static ushort[] GeneratedSamples() =>
        [0, 0, 0, 0, 32768, 32768, 32768, 16384, 0, 0, 0, 32768, 32768, 32768, 32768, 65535];

    /// <summary>Creates a two-level image with an authored terminal unrelated to the base average.</summary>
    /// <returns>A base plus one retained authored mip, both sixteen-bit PNG.</returns>
    internal static SceneImage AuthoredImage() => new("png16-authored", Png(2, 2, 6, GeneratedSamples()), mipLevels:
        [new SceneImageMipLevel(1, 1, Png(1, 1, 6, [32768, 16384, 49152, 65535]))]);

    /// <summary>Creates a source carrying both sRGB base color and linear occlusion, with optional generated/authored mip selection.</summary>
    /// <param name="source">Frozen frameable triangle.</param><param name="image">The selected encoded image.</param>
    /// <param name="mips">Whether explicit minification requests a lower-level chain.</param>
    /// <returns>A bounded mixed-role source preserving the one original image identity.</returns>
    internal static ModelDocument MixedDocument(ScenePrimitive source, SceneImage image, bool mips) =>
        new("png16-native-probe", image.Name, [new SceneDefinition("one", [0])],
            [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("one", [Primitive(source, mips)])],
            [MixedMaterial()], [image], [Sampler(mips)]);

    /// <summary>Defines shader alpha discrimination and explicit generated/authored native mip sampling cases.</summary>
    /// <param name="source">Frozen source triangle with known interior pixels.</param>
    /// <returns>Independent sample expectations and exact retained allocation expectations.</returns>
    internal static IEnumerable<ScenePipelineMipCase> CaptureCases(ScenePrimitive source)
    {
        var parameters = Parameters();
        var cutoff = 32768.5f / 65535f;
        foreach (var alpha in new ushort[] { 32768, 32769 })
        {
            var id = "png16-alpha-" + alpha;
            yield return new ScenePipelineMipCase(id, Image(id, 1, 1, 6, [65535, 65535, 65535, alpha]),
                new SceneMaterial(id, Vector4.One, new SceneTextureBinding(0, 0), SceneAlphaMode.Mask, cutoff),
                [Sampler(false)], parameters, Primitive(source, false), new Vector3(alpha == 32768 ? 0 : 255),
                PixelBytes: 16, Levels: 1);
        }
        var generated = Image("png16-generated", 2, 2, 6, GeneratedSamples());
        var color = new SceneMaterial("png16-color", Vector4.One, new SceneTextureBinding(0, 0));
        var averageColor = Color(32768 / 65535.0) / 2;
        var averageData = 32768 / 65535.0 / 2;
        yield return new ScenePipelineMipCase("png16-generated-color", generated, color, [Sampler(true)], parameters,
            Primitive(source, true), new Vector3(EncodedByte(averageColor)), PixelBytes: 80, Levels: 2);
        yield return new ScenePipelineMipCase("png16-generated-mixed", generated, MixedMaterial(), [Sampler(true)], Parameters(1),
            Primitive(source, true), new Vector3(EncodedByte(averageColor * averageData)), PixelBytes: 160, Variants: 2, Levels: 2);
        yield return new ScenePipelineMipCase("png16-authored-color", AuthoredImage(), color, [Sampler(true)], parameters,
            Primitive(source, true), new Vector3(128, 64, 191), PixelBytes: 80, Levels: 2);
        yield return new ScenePipelineMipCase("png16-authored-mixed", AuthoredImage(), MixedMaterial(), [Sampler(true)], Parameters(1),
            Primitive(source, true), new Vector3(EncodedByte(Color(32768 / 65535.0) * (32768 / 65535.0)),
                EncodedByte(Color(16384 / 65535.0) * (32768 / 65535.0)),
                EncodedByte(Color(49152 / 65535.0) * (32768 / 65535.0))), PixelBytes: 160, Variants: 2, Levels: 2);
        yield return new ScenePipelineMipCase("png16-base-mixed",
            Image("png16-base-mixed", 1, 1, 6, [32768, 16384, 49152, 32769]),
            MixedMaterial(), [Sampler(false)], Parameters(1), Primitive(source, false),
            new Vector3(EncodedByte(Color(32768 / 65535.0) * (32768 / 65535.0)),
                EncodedByte(Color(16384 / 65535.0) * (32768 / 65535.0)),
                EncodedByte(Color(49152 / 65535.0) * (32768 / 65535.0))), PixelBytes: 32, Variants: 2, Levels: 1);
        var ordinary = new SceneImage("png8-generated-mixed", Png(2, 2, 6,
            [0, 0, 0, 0, 128, 128, 128, 64, 0, 0, 0, 128, 128, 128, 128, 255], depth: 8));
        var encodedColorMip = EncodedByte(Color(128 / 255.0) / 2);
        var ordinaryExpected = EncodedByte(Color(encodedColorMip / 255.0) * (64 / 255.0));
        yield return new ScenePipelineMipCase("png8-generated-mixed", ordinary, MixedMaterial(), [Sampler(true)], Parameters(1),
            Primitive(source, true), new Vector3(ordinaryExpected), PixelBytes: 24, Variants: 2, Levels: 2);
    }

    /// <summary>Computes the independently specified sRGB decoding curve in double precision.</summary>
    /// <param name="encoded">Unit-interval encoded channel.</param><returns>Linear color intensity.</returns>
    internal static double Color(double encoded) => encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);

    /// <summary>Computes an independent encoded target byte from an analytic linear material result.</summary>
    /// <param name="linear">Linear target intensity.</param><returns>The nearest eight-bit sRGB output.</returns>
    private static int EncodedByte(double linear) => (int)Math.Round(255 * (linear <= 0.0031308
        ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055));

    /// <summary>Builds one explicitly named source image using the probe's independent PNG framing.</summary>
    /// <param name="name">Stable image name.</param><param name="width">Source width.</param><param name="height">Source height.</param>
    /// <param name="color">PNG color type.</param><param name="samples">Exact source-order sixteen-bit samples.</param>
    /// <param name="transparency">Optional independently specified big-endian transparent sample or RGB key.</param>
    /// <returns>The immutable encoded source image.</returns>
    internal static SceneImage Image(string name, int width, int height, int color, ushort[] samples, byte[]? transparency = null) =>
        new(name, Png(width, height, color, samples, transparency: transparency));

    /// <summary>Retains frozen positions and uses either constant coordinates or derivatives that select the terminal level.</summary>
    /// <param name="source">Known frameable source triangle.</param><param name="mips">Selects large derivatives.</param>
    /// <returns>An unchanged geometric triangle with explicit test texture coordinates.</returns>
    private static ScenePrimitive Primitive(ScenePrimitive source, bool mips) =>
        new("png16-triangle", source.Vertices.Select(vertex => vertex with
        {
            TexCoord = mips ? new Vector2(2, 10000 + vertex.Position.Y * 4096) : new Vector2(0.5f)
        }), [0, 1, 2], 0);

    /// <summary>Defines ambient-only multiplication of independently interpreted color and data from one source.</summary>
    /// <returns>The ordinary production PBR material with specular disabled.</returns>
    private static SceneMaterial MixedMaterial() => new("png16-mixed", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
    {
        LightingModel = SceneLightingModel.MetallicRoughness,
        SpecularFactor = 0,
        OcclusionTexture = new SceneTextureBinding(0, 0)
    };

    /// <summary>Requests explicit nearest sampling with an optional nearest lower level.</summary>
    /// <param name="mips">Whether to request minified mip sampling.</param><returns>The exact sampler policy.</returns>
    private static SceneSampler Sampler(bool mips) => new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
        mips ? SceneTextureFilter.NearestMipmapNearest : SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);

    /// <summary>Uses an identity orthographic camera and opaque black background.</summary>
    /// <param name="ambient">Linear ambient intensity.</param><returns>Fixed production render parameters.</returns>
    private static SceneRenderParameters Parameters(float ambient = 0) => new(Matrix4x4.Identity, Vector3.Zero,
        -Vector3.UnitZ, Vector3.Zero, Vector3.UnitZ, 0, new Vector3(ambient), perspective: false);

    /// <summary>Encodes source samples directly as PNG bytes or big-endian words without a production encoder or color conversion.</summary>
    /// <param name="width">Declared width.</param><param name="height">Declared height.</param><param name="color">Legal byte/word color type.</param>
    /// <param name="samples">Exact unfiltered channel values.</param><param name="depth">Eight or sixteen source bits per channel.</param>
    /// <param name="transparency">Optional exact tRNS payload placed before the compressed image data.</param>
    /// <returns>Complete checksummed PNG bytes.</returns>
    private static byte[] Png(int width, int height, int color, ushort[] samples, int depth = 16, byte[]? transparency = null)
    {
        if (depth is not (8 or 16)) throw new ArgumentOutOfRangeException(nameof(depth));
        var channels = color switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new ArgumentOutOfRangeException(nameof(color)) };
        if (samples.Length != width * height * channels) throw new ArgumentException("Fixture sample count is incorrect.", nameof(samples));
        var sampleBytes = depth / 8;
        var rowBytes = width * channels * sampleBytes;
        var filtered = new byte[height * (rowBytes + 1)];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width * channels; x++)
        {
            var offset = y * (rowBytes + 1) + 1 + x * sampleBytes;
            var sample = samples[y * width * channels + x];
            if (depth == 16) BinaryPrimitives.WriteUInt16BigEndian(filtered.AsSpan(offset), sample);
            else filtered[offset] = checked((byte)sample);
        }
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true)) zlib.Write(filtered);
        using var output = new MemoryStream();
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = (byte)depth;
        header[9] = (byte)color;
        Chunk(output, "IHDR", header);
        if (transparency is not null) Chunk(output, "tRNS", transparency);
        Chunk(output, "IDAT", compressed.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Writes one PNG chunk using a bitwise CRC independent of the admission lookup table.</summary>
    /// <param name="output">Owned encoded destination.</param><param name="type">Four literal ASCII letters.</param>
    /// <param name="payload">Exact chunk data.</param>
    private static void Chunk(Stream output, string type, ReadOnlySpan<byte> payload)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(word, (uint)payload.Length);
        output.Write(word);
        uint crc = uint.MaxValue;
        foreach (var letter in type)
        {
            output.WriteByte((byte)letter);
            crc ^= (byte)letter;
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0);
        }
        output.Write(payload);
        foreach (var value in payload)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0);
        }
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        output.Write(word);
    }
}
