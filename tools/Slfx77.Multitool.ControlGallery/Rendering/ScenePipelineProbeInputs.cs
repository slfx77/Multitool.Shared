using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Reads only hash-frozen dev inputs; it contains no pixel oracle or translated shader logic.</summary>
internal sealed class ScenePipelineProbeInputs
{
    /// <summary>Exact pre-native independent case definition identity.</summary>
    internal const string CasesSha256 = "369b50ec4caf5e25495d63f8b43d1fa40df920e0f0b1c345fbc0c69a2b7dbaf3";
    /// <summary>Exact independent precomputed pixel-mask identity, recorded without loading expected colors.</summary>
    internal const string ExpectationsSha256 = "7087678cc4e753d4c30eb698d66afe8277ac0663671dd8a7bfd26c69cfd1be3e";
    /// <summary>Separate pre-native sampled-alpha and actual renderer case identities.</summary>
    internal const string AddonCasesSha256 = "0ae788dd0b42d1ddff6ddb3ee842393c7d60f62e56e35e2aa2b1b087b3e26317";
    /// <summary>Separate independent masks for the sampled-alpha and actual renderer cases.</summary>
    internal const string AddonExpectationsSha256 = "774d2e7c879452648192fa49cdff74e962c07d25ca62d5bbb36418ad08af6d67";
    private const string Prefix = "Slfx77.Multitool.ControlGallery.Assets.NativeScenePipeline.";
    private readonly Dictionary<string, int> _imageIndices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _samplerIndices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _firstDraw = new(StringComparer.Ordinal);

    /// <summary>Checks the exact embedded JSON and constructs a source-indexed scene without changing expected cases.</summary>
    internal ScenePipelineProbeInputs()
    {
        var bytes = Resource("cases-v1.json");
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != CasesSha256)
            throw new InvalidOperationException("The independently frozen case bytes changed.");
        var root = JsonNode.Parse(bytes)!.AsObject();
        Cases = root["cases"]!.AsArray();
        if (Cases.Count != 50) throw new InvalidOperationException("The frozen case domain changed.");
        var addonBytes = Resource("addon-cases-v1.json");
        if (Convert.ToHexStringLower(SHA256.HashData(addonBytes)) != AddonCasesSha256)
            throw new InvalidOperationException("The independently frozen addendum changed.");
        var addon = JsonNode.Parse(addonBytes)!.AsObject();
        Cases.Add(addon["cases"]![0]!.DeepClone());
        var images = new List<SceneImage>();
        foreach (var image in root["images"]!.AsArray().Concat(addon["images"]!.AsArray()))
        {
            var name = image!["id"]!.GetValue<string>();
            _imageIndices.Add(name, images.Count);
            images.Add(new SceneImage(name, Resource(name + ".png")));
        }
        var samplers = new List<SceneSampler>();
        foreach (var sampler in root["samplers"]!.AsArray())
        {
            var name = sampler!["id"]!.GetValue<string>();
            _samplerIndices.Add(name, samplers.Count);
            samplers.Add(new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest));
        }
        var primitives = new List<ScenePrimitive>();
        var materials = new List<SceneMaterial>();
        var draws = new List<JsonObject>();
        foreach (var item in Cases)
        {
            var definition = item!.AsObject();
            _firstDraw.Add(definition["id"]!.GetValue<string>(), draws.Count);
            foreach (var entry in definition["draws"]!.AsArray())
            {
                var source = entry!.AsObject();
                draws.Add(source);
                var positions = source["positions"]!.AsArray();
                var color = Vector4(source["vertexRgba"]!);
                var uv = source["uv"]!.AsArray();
                // Core source remains finite. Only the explicit shader-guard path stages NaN/Inf normals later.
                var vertices = positions.Select(position => new SceneVertex(Vector3(position!), System.Numerics.Vector3.UnitZ,
                    color, new Vector2(uv[0]!.GetValue<float>(), uv[1]!.GetValue<float>()))).ToArray();
                var binding = Binding(source);
                var materialIndex = materials.Count;
                materials.Add(new SceneMaterial(source["id"]!.GetValue<string>(), Vector4(source["materialRgba"]!), binding,
                    Alpha(source), source["cutoff"]!.GetValue<float>(), source["doubleSided"]!.GetValue<bool>(),
                    source["unlit"]!.GetValue<bool>()));
                primitives.Add(new ScenePrimitive(source["id"]!.GetValue<string>(), vertices, [0, 1, 2], materialIndex));
            }
        }
        Draws = draws.AsReadOnly();
        Document = new ModelDocument("native-pipeline-probe", "frozen-analytic-inputs", [new SceneDefinition("all", [0])],
            [new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("source-order", primitives)],
            materials, images, samplers, sourceIdentity: CasesSha256);
    }

    /// <summary>Gets frozen bounded case objects; consumers only read them.</summary>
    internal JsonArray Cases { get; }
    /// <summary>Gets exact flattened source draw order, identical to primitive/instance indices.</summary>
    internal IReadOnlyList<JsonObject> Draws { get; }
    /// <summary>Gets the valid immutable neutral source used by the actual production geometry and texture owners.</summary>
    internal ModelDocument Document { get; }

    /// <summary>Resolves the first contiguous source instance for one frozen case identity.</summary>
    /// <param name="definition">An exact frozen case object.</param>
    /// <returns>The first source instance, with draw count defined by that case.</returns>
    internal int FirstDraw(JsonObject definition) => _firstDraw[definition["id"]!.GetValue<string>()];

    /// <summary>Retains exact authored image and sampler identities; absent images use production white fallback.</summary>
    /// <param name="draw">Frozen source draw definition.</param>
    /// <returns>The exact source binding, or null.</returns>
    internal SceneTextureBinding? Binding(JsonObject draw) => draw["imageId"] is { } image
        ? new SceneTextureBinding(_imageIndices[image.GetValue<string>()], _samplerIndices[draw["samplerId"]!.GetValue<string>()]) : null;

    /// <summary>Maps the three explicit alpha identifiers without inference or fallback.</summary>
    /// <param name="draw">Frozen source definition.</param>
    /// <returns>The exact supported alpha enum.</returns>
    internal static SceneAlphaMode Alpha(JsonObject draw) => draw["alphaMode"]!.GetValue<string>() switch
    {
        "opaque" => SceneAlphaMode.Opaque, "mask" => SceneAlphaMode.Mask, "blend" => SceneAlphaMode.Blend,
        _ => throw new InvalidOperationException("Unknown frozen alpha policy.")
    };

    /// <summary>Reads a row-major matrix without transposition, decomposition or normalization.</summary>
    /// <param name="node">Sixteen frozen scalar lanes.</param>
    /// <returns>The exact Float32 input matrix.</returns>
    internal static Matrix4x4 Matrix(JsonNode node)
    {
        var a = node.AsArray().Select(static item => item!.GetValue<float>()).ToArray();
        return a.Length == 16 ? new Matrix4x4(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7],
            a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]) : throw new InvalidOperationException("Invalid frozen matrix.");
    }

    /// <summary>Reads three explicit Float32 coordinates or the documented shader-only nonfinite tokens.</summary>
    /// <param name="node">Three exact input lanes.</param>
    /// <returns>The supplied vector without normalization.</returns>
    internal static Vector3 Vector3(JsonNode node) => new(Scalar(node[0]!), Scalar(node[1]!), Scalar(node[2]!));

    /// <summary>Reads four explicit finite Float32 constants.</summary>
    /// <param name="node">Four exact input lanes.</param>
    /// <returns>The supplied vector without color conversion.</returns>
    internal static Vector4 Vector4(JsonNode node) => new(Scalar(node[0]!), Scalar(node[1]!), Scalar(node[2]!), Scalar(node[3]!));

    /// <summary>Reads a number or an exact nonfinite fixture token without permissive parsing.</summary>
    /// <param name="node">Frozen scalar input.</param>
    /// <returns>The exact native input value.</returns>
    private static float Scalar(JsonNode node) => node.GetValueKind() == System.Text.Json.JsonValueKind.String
        ? node.GetValue<string>() switch { "nan" => float.NaN, "+infinity" => float.PositiveInfinity,
            "-infinity" => float.NegativeInfinity, _ => throw new InvalidOperationException("Unknown fixture token.") }
        : node.GetValue<float>();

    /// <summary>Copies one bounded embedded dev fixture; no external or private source path is accessed.</summary>
    /// <param name="name">Exact embedded fixture suffix.</param>
    /// <returns>Owned source bytes, separate from any decoded or GPU memory.</returns>
    private static byte[] Resource(string name)
    {
        using var stream = typeof(ScenePipelineProbeInputs).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException("Missing frozen dev resource: " + name);
        if (stream.Length > 1024 * 1024) throw new InvalidOperationException("Unbounded embedded fixture.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
