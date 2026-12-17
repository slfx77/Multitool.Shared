// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One complete surface of a layer stack: its inputs, an optional base-color tint and its normal scale.</summary>
/// <remarks>
///     A layer holds at most one input per role, except Other. A tint needs a base color input to act on; a reader
///     whose engine tints an absent color texture declares the engine's absent value as a constant input (Starfield's
///     shader reads an absent color texture as zero before its tint, RE-SF1).
/// </remarks>
public sealed class SceneMaterialLayer
{
    /// <summary>The maximum number of inputs on one layer.</summary>
    public const int MaximumInputs = 32;

    /// <summary>The inclusive UTF-16 character limit for a layer label.</summary>
    public const int MaximumLabelCharacters = 256;

    private readonly float _normalScale = 1f;

    /// <summary>Retains one exact layer; its normal scale is an optional init member.</summary>
    /// <param name="inputs">The inputs, at most one per role except Other.</param>
    /// <param name="tint">An optional tint of the base color input.</param>
    /// <param name="label">An optional display label, such as the source layer's name.</param>
    /// <exception cref="ArgumentNullException">The input sequence is null.</exception>
    /// <exception cref="ArgumentException">
    ///     An input is null, a role other than Other repeats, or a tint is declared
    ///     without a base color input.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">There are too many inputs or the label exceeds its limit.</exception>
    public SceneMaterialLayer(IEnumerable<SceneMaterialLayerInput> inputs, SceneMaterialLayerTint? tint = null,
        string? label = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (label?.Length > MaximumLabelCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(label), "A layer label exceeds its character limit.");
        }

        Inputs = CopyInputs(inputs);
        if (tint is not null && Find(SceneMaterialLayerInputRole.BaseColor) is null)
        {
            throw new ArgumentException("A tint requires a base color input to act on.", nameof(tint));
        }

        Tint = tint;
        Label = label;
    }

    /// <summary>The inputs in declaration order.</summary>
    public IReadOnlyList<SceneMaterialLayerInput> Inputs { get; }

    /// <summary>The tint of the base color input, or null.</summary>
    public SceneMaterialLayerTint? Tint { get; }

    /// <summary>The finite multiplier of the decoded normal's X and Y (Starfield's texture-set normal intensity).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite.</exception>
    public float NormalScale
    {
        get => _normalScale;
        init
        {
            SceneMaterialLayerStackValidation.RequireFinite(value, nameof(value));
            _normalScale = value;
        }
    }

    /// <summary>The optional display label.</summary>
    public string? Label { get; }

    /// <summary>Finds the input supplying a role.</summary>
    /// <param name="role">The role.</param>
    /// <returns>The input, the first Other input for Other, or null when the layer has none.</returns>
    public SceneMaterialLayerInput? Find(SceneMaterialLayerInputRole role)
    {
        return Inputs.FirstOrDefault(input => input.Role == role);
    }

    /// <summary>Copies this layer with every sampled binding mapped and every other member kept.</summary>
    /// <param name="map">Maps one present binding.</param>
    /// <returns>The mapped layer.</returns>
    internal SceneMaterialLayer MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map)
    {
        return new SceneMaterialLayer(Inputs.Select(input => input.MapBindings(map)), Tint, Label)
        {
            NormalScale = NormalScale
        };
    }

    /// <summary>Copies the inputs, requiring each role other than Other at most once.</summary>
    /// <param name="inputs">The source sequence, enumerated once.</param>
    /// <returns>The owned list.</returns>
    /// <exception cref="ArgumentException">An input is null or a role repeats.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There are too many inputs.</exception>
    private static ReadOnlyCollection<SceneMaterialLayerInput> CopyInputs(IEnumerable<SceneMaterialLayerInput> inputs)
    {
        var copy = SceneMaterialLayerStackValidation.Copy(inputs, MaximumInputs, nameof(inputs));
        var unique = copy.Where(static input => input.Role != SceneMaterialLayerInputRole.Other)
            .Select(static input => input.Role).ToList();
        if (unique.Distinct().Count() != unique.Count)
        {
            throw new ArgumentException("A layer holds at most one input per role, except Other.", nameof(inputs));
        }

        return copy;
    }
}
