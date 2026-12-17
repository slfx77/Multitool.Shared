// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using System.Reflection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Guards every site that rebuilds a material source: the copy helpers keep every public member, init-only ones
///     included, and a member added later fails the inventory here before a rebuild site can drop it silently.
/// </summary>
/// <remarks>
///     The comparison walks public instance properties by reflection, so it needs no update when a member is added;
///     the inventory and the populated fixtures do, which is the point: a new member must be declared here, populated
///     with a non-default value and so covered by every copy assertion.
/// </remarks>
public sealed class SceneMaterialSourceCopyTests
{
    /// <summary>The public members of every type the copy helpers rebuild, as the dump and the copies see them.</summary>
    private static readonly Dictionary<Type, string[]> Inventory = new()
    {
        [typeof(SceneMaterialSource)] =
        [
            "BaseColor", "Unlit", "LightingModel", "Layers", "AmbientColor", "SpecularColor", "Glossiness",
            "EmissiveColor", "EmissiveMultiplier", "IndexOfRefraction", "MetallicFactor", "RoughnessFactor",
            "SpecularFactor", "NormalScale", "OcclusionStrength", "NormalGreen", "RequiredPreparation",
            "TransmissionFactor", "ClearcoatFactor", "ClearcoatRoughnessFactor", "ClearcoatNormalScale", "LayerStack",
            "PaletteLight", "Ps1Gpu"
        ],
        [typeof(SceneTextureLayer)] =
        [
            "Role", "Binding", "Swizzle", "ColorOp", "AlphaOp", "ResultScale", "Constant", "ClampResult",
            "CoordinateGenerator", "VertexFactor", "ClampSample"
        ],
        [typeof(SceneTextureCoordinateGenerator)] =
        [
            "Kind", "VectorAttribute", "VectorSpace", "Origin", "VectorScale", "ScreenScale", "ProjectionScale",
            "TexelSize", "Interpolation", "StaticAverageSample", "StaticAverageRule", "Rule"
        ],
        [typeof(SceneVertexAttributeSelection)] =
            ["AttributeName", "FirstComponent", "ComponentCount", "Scale", "DecodeSrgb"],
        [typeof(SceneMaterialLayerStack)] = ["Layers", "Blends", "Evaluation", "Opacity", "UntypedFeatures"],
        [typeof(SceneMaterialLayer)] = ["Inputs", "Tint", "NormalScale", "Label"],
        [typeof(SceneMaterialLayerInput)] = ["Role", "Sample", "NormalEncoding", "SourceSlot", "Mask"],
        [typeof(SceneMaterialLayerSample)] = ["Binding", "Swizzle", "Value", "ValueSpace"],
        [typeof(SceneMaterialLayerTint)] = ["Color", "Operation", "VertexColor"],
        [typeof(SceneMaterialLayerMask)] =
        [
            "Texture", "Vertex", "Detail", "Intensity", "Remap", "VertexShift", "Saturate", "Rule",
            "SourceParameters"
        ],
        [typeof(SceneMaterialLayerMaskRemap)] = ["Low", "Width"],
        [typeof(SceneMaterialLayerBlend)] = ["LayerIndex", "Mask", "Channels", "Rule", "SourceParameters"],
        [typeof(SceneMaterialLayerChannelBlend)] = ["Channel", "Operation", "Scale", "ClampResult"],
        [typeof(SceneMaterialLayerOpacity)] =
            ["SourceLayer", "Vertex", "Remap", "VertexShift", "Rule", "SourceParameters"],
        [typeof(SceneMaterialRule)] = ["Id", "Provenance", "Evidence"],
        [typeof(SceneMaterialSourceParameter)] = ["Name", "Value", "Provenance"]
    };

    /// <summary>
    ///     Each rebuilt type has exactly the inventoried public members. A failure here means a member was added or
    ///     removed: update the copy helpers, the populated fixtures and this inventory together.
    /// </summary>
    [Fact]
    public void PublicMemberInventoriesArePinned()
    {
        foreach (var (type, expected) in Inventory)
        {
            Assert.Equal(expected.Order(StringComparer.Ordinal),
                Properties(type).Select(property => property.Name).Order(StringComparer.Ordinal));
        }
    }

    /// <summary>
    ///     The populated source gives every inventoried member a non-default value somewhere in its graph, so a copy
    ///     that drops or resets any of them differs from the original. Enumerations with a single member cannot differ
    ///     and count as populated.
    /// </summary>
    [Fact]
    public void PopulatedSourceSetsEveryMember()
    {
        var populated = new Dictionary<Type, HashSet<string>>();
        Observe(ProgrammedSource(), populated);
        var missing = Inventory.SelectMany(entry => entry.Value
                .Where(name => !populated.TryGetValue(entry.Key, out var names) || !names.Contains(name))
                .Select(name => $"{entry.Key.Name}.{name}"))
            .ToList();
        Assert.Empty(missing);
    }

    /// <summary>WithLayers given the same program, and MapBindings given the identity, reproduce every member.</summary>
    [Fact]
    public void CopyHelpersKeepEveryMember()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ProgrammedSource();
        var relayered = source.WithLayers(source.Layers);
        Assert.NotSame(source, relayered);
        Assert.Empty(Differences(source, relayered));
        Assert.Empty(Differences(source, source.MapBindings(binding => binding, token)));
        var stack = source.LayerStack!;
        Assert.Empty(Differences(stack, stack.MapBindings(binding => binding, token)));
        foreach (var layer in source.Layers)
        {
            var rebound = layer.WithBinding(layer.Binding);
            Assert.Equal(layer, rebound);
            Assert.Empty(Differences(layer, rebound));
        }

        var replaced = source.WithLayers(null);
        Assert.Empty(replaced.Layers);
        Assert.Same(source.LayerStack, replaced.LayerStack);
        Assert.Same(source.PaletteLight, replaced.PaletteLight);
        Assert.Same(source.PaletteLight, source.MapBindings(binding => binding, token).PaletteLight);
        Assert.Same(source.Ps1Gpu, replaced.Ps1Gpu);
        Assert.Same(source.Ps1Gpu, source.MapBindings(binding => binding, token).Ps1Gpu);
        Assert.Equal(["source.Layers"], Differences(source, replaced));
    }

    /// <summary>
    ///     Control: the rebuild composition used before this change (the 21-argument source constructor over
    ///     8-argument layer copies) loses the generator, the vertex factor, the sample clamp, the stack, the palette
    ///     light program and the PS1 GPU program, and the comparison sees all six, so it can fail.
    /// </summary>
    [Fact]
    public void LegacyRebuildLosesTheNewMembers()
    {
        var source = ProgrammedSource();
        var rebuilt = new SceneMaterialSource(source.BaseColor, source.Unlit, source.LightingModel,
            source.Layers.Select(layer => new SceneTextureLayer(layer.Role, layer.Binding, layer.Swizzle, layer.ColorOp,
                layer.AlphaOp, layer.ResultScale, layer.Constant, layer.ClampResult)), source.AmbientColor,
            source.SpecularColor, source.Glossiness, source.EmissiveColor, source.EmissiveMultiplier,
            source.IndexOfRefraction, source.MetallicFactor, source.RoughnessFactor, source.SpecularFactor,
            source.NormalScale, source.OcclusionStrength, source.NormalGreen, source.RequiredPreparation,
            source.TransmissionFactor, source.ClearcoatFactor, source.ClearcoatRoughnessFactor,
            source.ClearcoatNormalScale);
        string[] expected =
        [
            "source.LayerStack", "source.Layers[1].ClampSample", "source.Layers[1].CoordinateGenerator",
            "source.Layers[1].VertexFactor", "source.PaletteLight", "source.Ps1Gpu"
        ];
        Assert.Equal(expected, Differences(source, rebuilt).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     MapBindings passes each present binding to the map exactly once (constants never) and changes nothing but
    ///     the mapped indices, in the texture program and in every stack sample, input mask and blend mask.
    /// </summary>
    [Fact]
    public void MapBindingsMapsEveryBindingOnce()
    {
        var source = ProgrammedSource();
        var original = Bindings(source);
        Assert.Equal(8, original.Count);
        var calls = 0;
        var copy = source.MapBindings(binding =>
        {
            calls++;
            return Shift(binding);
        }, TestContext.Current.CancellationToken);
        Assert.Equal(original.Count, calls);
        Assert.Equal(original.Select(Shift), Bindings(copy));
        var differences = Differences(source, copy);
        Assert.NotEmpty(differences);
        Assert.All(differences, path => Assert.True(path.EndsWith(".ImageIndex", StringComparison.Ordinal) ||
                                                    path.EndsWith(".SamplerIndex", StringComparison.Ordinal), path));
    }

    /// <summary>
    ///     Composition after a document of three images and one sampler rebases every stack binding by (3, 1),
    ///     keeps the reflection layer's generator and factor instances and its sample clamp with its binding moved
    ///     from (2, 0) to (5, 1), keeps every other member, and leaves a document that validates.
    /// </summary>
    [Fact]
    public void CompositionRebasesTheStackAndKeepsGeneratedLayers()
    {
        var token = TestContext.Current.CancellationToken;
        var layered = LayeredDocument();
        SceneValidation.ValidateStructure(layered, token);
        var leading = Document(Material(new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness)));
        var result = ModelSceneComposer.Compose("composed",
        [
            new ModelScenePlacement("leading", leading, Matrix4x4.Identity),
            new ModelScenePlacement("layered", layered, Matrix4x4.Identity)
        ], SceneUnits.Unknown, cancellationToken: token);
        var placement = result.Placements[1];
        Assert.Equal(3, placement.ImageOffset);
        Assert.Equal(1, placement.SamplerOffset);
        var stacked = layered.Materials[0].Source!;
        var copiedStack = result.Document.Materials[placement.MaterialOffset].Source!;
        Assert.Equal(Bindings(stacked).Select(Shift), Bindings(copiedStack));
        Assert.All(Differences(stacked, copiedStack), path => Assert.True(
            path.EndsWith(".ImageIndex", StringComparison.Ordinal) ||
            path.EndsWith(".SamplerIndex", StringComparison.Ordinal), path));
        var program = layered.Materials[1].Source!;
        var copiedProgram = result.Document.Materials[placement.MaterialOffset + 1].Source!;
        var environment = copiedProgram.Layers[1];
        Assert.Same(program.Layers[1].CoordinateGenerator, environment.CoordinateGenerator);
        Assert.Same(program.Layers[1].VertexFactor, environment.VertexFactor);
        Assert.True(environment.ClampSample);
        Assert.Equal(new SceneTextureBinding(5, 1), environment.Binding);
        Assert.Equal(new SceneTextureBinding(3, 1), result.Document.Materials[placement.MaterialOffset + 1].Texture);
        SceneValidation.ValidateStructure(result.Document, token);
    }

    /// <summary>
    ///     The layer-stack fixture's populated source with a palette light program as well (the fixture file predates
    ///     the program): every constructor member, the same layer instances, the stack and a Constant program.
    /// </summary>
    /// <returns>A source populating every inventoried member.</returns>
    private static SceneMaterialSource ProgrammedSource()
    {
        var source = PopulatedSource();
        return new SceneMaterialSource(source.BaseColor, source.Unlit, source.LightingModel, source.Layers,
            source.AmbientColor, source.SpecularColor, source.Glossiness, source.EmissiveColor,
            source.EmissiveMultiplier, source.IndexOfRefraction, source.MetallicFactor, source.RoughnessFactor,
            source.SpecularFactor, source.NormalScale, source.OcclusionStrength, source.NormalGreen,
            source.RequiredPreparation, source.TransmissionFactor, source.ClearcoatFactor,
            source.ClearcoatRoughnessFactor, source.ClearcoatNormalScale)
        {
            LayerStack = source.LayerStack,
            PaletteLight = ScenePaletteLightFixtures.ConstantProgram(new string('a', 64),
                ScenePaletteLightValue.FromLiteral(2)),
            // Every member away from its default: perspective-correct addresses (screen-linear is 0) and a rate.
            Ps1Gpu = new ScenePs1GpuProgram(new SceneMaterialRule("ps1-gpu.copy", SceneValueProvenance.Assumed,
                "copy fixture"), SceneTextureCoordinateInterpolation.PerspectiveCorrect, true, true,
                ScenePs1GpuBlendRate.Subtract)
        };
    }

    /// <summary>The rebase composition applies after a document of three images and one sampler.</summary>
    /// <param name="binding">The original binding.</param>
    /// <returns>The binding with its image index raised by three and its sampler index by one.</returns>
    private static SceneTextureBinding Shift(SceneTextureBinding binding)
    {
        return binding with { ImageIndex = binding.ImageIndex + 3, SamplerIndex = binding.SamplerIndex + 1 };
    }

    /// <summary>The public instance properties a copy must keep, excluding indexers.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The properties.</returns>
    private static IEnumerable<PropertyInfo> Properties(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0);
    }

    /// <summary>Whether a type's state is compared member by member: a model type that is not an enumeration.</summary>
    /// <param name="type">The runtime type.</param>
    /// <returns>True for a model type.</returns>
    private static bool IsModel(Type type)
    {
        return type.Namespace == typeof(SceneMaterialSource).Namespace && !type.IsEnum;
    }

    /// <summary>Collects every texture binding in a graph, in walk order, independently of the production enumerators.</summary>
    /// <param name="root">The graph root.</param>
    /// <returns>The bindings.</returns>
    private static List<SceneTextureBinding> Bindings(object root)
    {
        var bindings = new List<SceneTextureBinding>();
        Visit(root, value =>
        {
            if (value is SceneTextureBinding binding)
            {
                bindings.Add(binding);
            }
        });
        return bindings;
    }

    /// <summary>Visits every value reachable through model properties and sequences, depth first.</summary>
    /// <param name="value">The value.</param>
    /// <param name="visit">Called for each non-null value before its members.</param>
    private static void Visit(object? value, Action<object> visit)
    {
        if (value is null)
        {
            return;
        }

        visit(value);
        if (value is IEnumerable sequence and not string)
        {
            foreach (var item in sequence)
            {
                Visit(item, visit);
            }

            return;
        }

        if (!IsModel(value.GetType()))
        {
            return;
        }

        foreach (var property in Properties(value.GetType()))
        {
            Visit(property.GetValue(value), visit);
        }
    }

    /// <summary>Records which members of each model type hold a non-default value somewhere in a graph.</summary>
    /// <param name="root">The graph root.</param>
    /// <param name="populated">The member names observed populated, by declaring type.</param>
    private static void Observe(object root, Dictionary<Type, HashSet<string>> populated)
    {
        Visit(root, value =>
        {
            var type = value.GetType();
            if (value is IEnumerable or string || !IsModel(type))
            {
                return;
            }

            if (!populated.TryGetValue(type, out var names))
            {
                names = [];
                populated[type] = names;
            }

            foreach (var property in Properties(type)
                         .Where(property => IsPopulated(property.PropertyType, property.GetValue(value))))
            {
                names.Add(property.Name);
            }
        });
    }

    /// <summary>Whether a member value differs from its type's default; a single-member enumeration always counts.</summary>
    /// <param name="declared">The member's declared type.</param>
    /// <param name="value">The member's value.</param>
    /// <returns>True when a dropped or reset copy of the member would differ.</returns>
    private static bool IsPopulated(Type declared, object? value)
    {
        var underlying = Nullable.GetUnderlyingType(declared) ?? declared;
        if (underlying.IsEnum && Enum.GetValues(underlying).Length == 1)
        {
            return value is not null;
        }

        return value switch
        {
            null => false,
            string => true,
            IEnumerable sequence => sequence.Cast<object>().Any(),
            _ when value.GetType().IsValueType => !value.Equals(Activator.CreateInstance(value.GetType())),
            _ => true
        };
    }

    /// <summary>Lists the member paths whose state differs between two graphs.</summary>
    /// <param name="expected">The original.</param>
    /// <param name="actual">The copy.</param>
    /// <returns>The differing paths, rooted at "source".</returns>
    private static List<string> Differences(object expected, object actual)
    {
        var differences = new List<string>();
        Compare(expected, actual, "source", differences);
        return differences;
    }

    /// <summary>
    ///     Compares two values: sequences item by item whatever their storage type, model types member by member and
    ///     other values by equality.
    /// </summary>
    /// <param name="expected">The original value.</param>
    /// <param name="actual">The copied value.</param>
    /// <param name="path">The member path.</param>
    /// <param name="differences">Receives differing paths.</param>
    private static void Compare(object? expected, object? actual, string path, List<string> differences)
    {
        if (expected is null || actual is null)
        {
            if (expected is not null || actual is not null)
            {
                differences.Add(path);
            }

            return;
        }

        if (expected is IEnumerable sequence and not string && actual is IEnumerable other and not string)
        {
            var left = sequence.Cast<object?>().ToList();
            var right = other.Cast<object?>().ToList();
            if (left.Count != right.Count)
            {
                differences.Add(path);
                return;
            }

            for (var index = 0; index < left.Count; index++)
            {
                Compare(left[index], right[index], $"{path}[{index}]", differences);
            }

            return;
        }

        var type = expected.GetType();
        if (type != actual.GetType())
        {
            differences.Add(path);
            return;
        }

        if (!IsModel(type))
        {
            if (!expected.Equals(actual))
            {
                differences.Add(path);
            }

            return;
        }

        foreach (var property in Properties(type))
        {
            Compare(property.GetValue(expected), property.GetValue(actual), $"{path}.{property.Name}", differences);
        }
    }
}
