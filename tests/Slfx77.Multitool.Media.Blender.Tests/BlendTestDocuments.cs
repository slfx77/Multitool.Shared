// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Media.Processing.Tools;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Builds the smallest synthetic documents, environments and options the writer tests need.</summary>
internal static class BlendTestDocuments
{
    /// <summary>One triangle whose vertices carry finite normals, colors and coordinates.</summary>
    public static SceneVertex[] Triangle()
    {
        return
        [
            new(new Vector3(0, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>A document with one node instancing one single-triangle mesh and the supplied extras.</summary>
    public static ModelDocument Single(ScenePrimitive? primitive = null, IEnumerable<SceneMaterial>? materials = null,
        IEnumerable<SceneImage>? images = null, IEnumerable<SceneSampler>? samplers = null,
        IEnumerable<SceneAnimation>? animations = null, SceneUnits? units = null, SceneSourceBasis? basis = null,
        IEnumerable<SceneLayerSet>? layerSets = null, IEnumerable<SceneNode>? nodes = null,
        IEnumerable<SceneSkin>? skins = null,
        IEnumerable<SceneCamera>? cameras = null)
    {
        var mesh = new SceneMesh("mesh", [primitive ?? new ScenePrimitive("prim", Triangle(), [0, 1, 2])]);
        var sceneNodes = nodes?.ToArray() ?? [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)];
        var roots = Enumerable.Range(0, sceneNodes.Length)
            .Where(index => !sceneNodes.Any(node => node.Children.Contains(index)));
        return new ModelDocument("test", "document", [new SceneDefinition("scene", roots)], sceneNodes, [mesh],
            materials, images, samplers, animations, skins: skins, units: units, sourceBasis: basis,
            layerSets: layerSets, cameras: cameras);
    }

    /// <summary>A material whose only declared state is the supplied blend.</summary>
    public static SceneMaterial Blended(SceneBlendState blend)
    {
        return new SceneMaterial("blended", Vector4.One) { RenderState = new SceneRenderState(blend) };
    }

    /// <summary>A blend term of the FNV kind: constant plus scale times input in every component.</summary>
    public static SceneBlendTerm Term(float constant, float scale, SceneBlendInput input)
    {
        return new SceneBlendTerm(new Vector4(constant), new Vector4(scale), input);
    }

    /// <summary>The same equation for color and alpha, as one blend function declares it.</summary>
    public static SceneBlendState Pair(SceneBlendTerm source, SceneBlendTerm destination,
        SceneBlendOperation operation = SceneBlendOperation.Add, bool clamp = false)
    {
        var equation = new SceneBlendEquation(source, destination, operation, clamp);
        return new SceneBlendState(equation, equation);
    }

    /// <summary>An environment without a located Blender, over the default options.</summary>
    public static BlendWriterEnvironment UnlocatedEnvironment()
    {
        return new BlendWriterEnvironment(
            BlendWriterOptions.Parse(new Dictionary<string, string>(StringComparer.Ordinal)), null);
    }

    /// <summary>An environment whose executable is any existing file, so writes can be attempted with a stubbed run.</summary>
    public static BlendWriterEnvironment LocatedEnvironment(string executablePath)
    {
        return new BlendWriterEnvironment(
            BlendWriterOptions.Parse(new Dictionary<string, string>(StringComparer.Ordinal)),
            new ExternalToolLocation(executablePath, ExternalToolSource.Explicit,
                new ExternalToolVersionResult(new Version(5, 1), ExternalToolVersionEvidence.FileVersionResource,
                    "test")));
    }

    /// <summary>Conversion options selecting the blend writer.</summary>
    public static ModelConvertOptions Options(double scale = 1, bool overwrite = false,
        ModelLayerSelection? layers = null,
        IReadOnlyDictionary<string, string>? writerOptions = null)
    {
        return new ModelConvertOptions("blend", scale, overwrite, layers, writerOptions);
    }

    /// <summary>An isolated settings store under a fresh temporary directory.</summary>
    public static (string Directory, ExternalToolSettings Settings) IsolatedSettings()
    {
        var directory = Directory.CreateTempSubdirectory("multitool-blender-tests-").FullName;
        return (directory, new ExternalToolSettings(Path.Combine(directory, "external-tools.json")));
    }

    /// <summary>Plans a document through the writer with the supplied environment.</summary>
    public static BlendWritePlan Plan(ModelDocument document, BlendWriterEnvironment? environment = null,
        ModelConvertOptions? options = null)
    {
        environment ??= UnlocatedEnvironment();
        options ??= Options();
        return (BlendWritePlan)new ModelBlendWriter(IsolatedSettings().Settings).Plan(document, environment, options);
    }

    /// <summary>The single row with the given target kind and feature id.</summary>
    public static ModelFidelityRow Row(ModelWritePlan plan, SceneElementKind kind, string featureId, int? index = null)
    {
        return plan.Fidelity.Rows.Single(row => row.Target.Kind == kind && row.FeatureId == featureId &&
                                                (index is null || row.Target.Index == index));
    }
}
