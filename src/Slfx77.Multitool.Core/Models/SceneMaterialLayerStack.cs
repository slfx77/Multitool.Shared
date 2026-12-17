// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     A material made of complete surfaces mixed by masked blends, carried by
///     <see cref="SceneMaterialSource.LayerStack" />.
/// </summary>
/// <remarks>
///     <para>
///         Evaluation starts from layer 0's surface and applies the blends in list order; Shared never sorts them. A
///         layer that no blend and no coverage declaration references contributes nothing, which the summary reports.
///         <see cref="SceneMaterialLayerStackEvaluator" /> is the reference evaluation of these semantics, and
///         docs/layered-materials.md states them in full.
///     </para>
///     <para>
///         The stack replaces the source's texture program: scene validation rejects a source declaring both. The
///         source's BaseColor factor multiplies the stack's base color as an ordinary factor; its other
///         channel factors (metallic, roughness, normal scale, occlusion strength, emission and transmission) have
///         no defined combination with the stack and are reported by the summary when declared. Its orthogonal
///         declarations (lighting model, unlit, specular, clearcoat, index of refraction) apply as before.
///     </para>
///     <para>
///         The evaluation rule names the engine's shading model and states whether Shared's operators reproduce it.
///         Source features the reader did not type are listed as untyped features; every one yields a summary issue,
///         so a consumer that cannot draw them refuses or reports the material rather than drawing layer 0 alone.
///     </para>
/// </remarks>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "A material layer stack is an ordered composition of surfaces, not a System.Collections.Stack.")]
public sealed class SceneMaterialLayerStack
{
    /// <summary>
    ///     The maximum number of retained layers, a storage limit only: Starfield CE2 uses at most six, and its shader
    ///     draws five, or six in the EyeMouth entry (RE-SF1, verified); how many an engine draws is its reader's rule.
    /// </summary>
    public const int MaximumLayers = 16;

    /// <summary>The maximum number of blends; Starfield CE2 uses at most five.</summary>
    public const int MaximumBlends = 16;

    /// <summary>The maximum number of retained untyped features.</summary>
    public const int MaximumUntypedFeatures = 256;

    /// <summary>Retains an exact stack; layer references are checked by scene validation.</summary>
    /// <param name="layers">The layers; layer 0 is the base surface.</param>
    /// <param name="blends">The blends in evaluation order.</param>
    /// <param name="evaluation">The engine's shading model and its provenance.</param>
    /// <param name="opacity">An optional coverage declaration replacing the accumulated Opacity channel.</param>
    /// <param name="untypedFeatures">Source features the reader did not type, each a stable feature and a description.</param>
    /// <exception cref="ArgumentNullException">The layer list, blend list or evaluation rule is null.</exception>
    /// <exception cref="ArgumentException">There is no layer, or a list holds null or an incomplete feature.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A list or text exceeds its limit.</exception>
    public SceneMaterialLayerStack(IEnumerable<SceneMaterialLayer> layers,
        IEnumerable<SceneMaterialLayerBlend> blends, SceneMaterialRule evaluation,
        SceneMaterialLayerOpacity? opacity = null,
        IEnumerable<SceneMaterialSummaryIssue>? untypedFeatures = null)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(blends);
        ArgumentNullException.ThrowIfNull(evaluation);
        Layers = SceneMaterialLayerStackValidation.Copy(layers, MaximumLayers, nameof(layers));
        if (Layers.Count == 0)
        {
            throw new ArgumentException("A layer stack has at least one layer.", nameof(layers));
        }

        Blends = SceneMaterialLayerStackValidation.Copy(blends, MaximumBlends, nameof(blends));
        Evaluation = evaluation;
        Opacity = opacity;
        UntypedFeatures = SceneMaterialLayerStackValidation.CopyFeatures(untypedFeatures, nameof(untypedFeatures));
    }

    /// <summary>The layers; layer 0 is the base surface.</summary>
    public IReadOnlyList<SceneMaterialLayer> Layers { get; }

    /// <summary>The blends in evaluation order.</summary>
    public IReadOnlyList<SceneMaterialLayerBlend> Blends { get; }

    /// <summary>The engine's shading model and its provenance, such as "bmt.starfield.ce2/2LayerStandard".</summary>
    public SceneMaterialRule Evaluation { get; }

    /// <summary>The coverage declaration, or null to use the accumulated Opacity channel.</summary>
    public SceneMaterialLayerOpacity? Opacity { get; }

    /// <summary>Source features the reader did not type; each yields a summary issue.</summary>
    public IReadOnlyList<SceneMaterialSummaryIssue> UntypedFeatures { get; }

    /// <summary>Copies the stack with every texture binding mapped and every other member kept.</summary>
    /// <param name="map">Maps one present binding; constants are never passed.</param>
    /// <param name="cancellationToken">Cancels between layers and blends.</param>
    /// <returns>The mapped stack.</returns>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A mapped binding is intrinsically invalid.</exception>
    /// <exception cref="OperationCanceledException">The copy is canceled.</exception>
    /// <remarks>Any exception the map throws propagates unchanged.</remarks>
    public SceneMaterialLayerStack MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var layers = new List<SceneMaterialLayer>(Layers.Count);
        for (var index = 0; index < Layers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            layers.Add(Layers[index].MapBindings(map));
        }

        var blends = new List<SceneMaterialLayerBlend>(Blends.Count);
        for (var index = 0; index < Blends.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            blends.Add(Blends[index].MapBindings(map));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneMaterialLayerStack(layers, blends, Evaluation, Opacity, UntypedFeatures);
    }

    /// <summary>The number of copied rows a composition allocates for this stack.</summary>
    /// <returns>Layers, blends and layer inputs together.</returns>
    internal long CountRows()
    {
        return Layers.Count + (long)Blends.Count + Layers.Sum(static layer => (long)layer.Inputs.Count);
    }
}
