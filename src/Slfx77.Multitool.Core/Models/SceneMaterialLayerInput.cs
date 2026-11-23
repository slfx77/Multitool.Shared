// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One surface input of a layer: its role, its texture or constant sample and optional decoding and mask.</summary>
/// <remarks>
///     A masked input's value is multiplied by its mask's weight: red, green and blue of a base color (after the
///     layer tint, alpha unchanged), every component of an emissive color and X of a scalar. This expresses a blender
///     that masks surface inputs without mixing a layer: Starfield's ColorEmissive blender scales layer 0's albedo
///     and emissive by f = 1 + (T - 1) I, and by one without a mask texture (RE-SF1, verified), which is the unsaturated
///     mask with intensity I and window (I - 1, 1). Normal inputs cannot be masked. Record equality compares the mask
///     by reference (<see cref="SceneMaterialLayerMask" /> is a class) and every other member by value.
/// </remarks>
public sealed record SceneMaterialLayerInput
{
    private readonly SceneMaterialLayerMask? _mask;
    private readonly SceneNormalEncoding _normalEncoding;
    private readonly int? _sourceSlot;

    /// <summary>Retains one input; decoding, slot and mask are optional init members.</summary>
    /// <param name="role">The surface channel this input supplies.</param>
    /// <param name="sample">The texture or constant sample.</param>
    /// <exception cref="ArgumentNullException">The sample is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The role is undefined.</exception>
    public SceneMaterialLayerInput(SceneMaterialLayerInputRole role, SceneMaterialLayerSample sample)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        ArgumentNullException.ThrowIfNull(sample);
        Role = role;
        Sample = sample;
    }

    /// <summary>The surface channel this input supplies.</summary>
    public SceneMaterialLayerInputRole Role { get; }

    /// <summary>The texture or constant sample.</summary>
    public SceneMaterialLayerSample Sample { get; private init; }

    /// <summary>How a Normal input's value encodes the normal; only UnsignedXyz is valid for other roles.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is undefined.</exception>
    /// <exception cref="ArgumentException">A non-default encoding is declared on another role.</exception>
    public SceneNormalEncoding NormalEncoding
    {
        get => _normalEncoding;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (value != SceneNormalEncoding.UnsignedXyz && Role != SceneMaterialLayerInputRole.Normal)
            {
                throw new ArgumentException("Only a Normal input declares a normal encoding.", nameof(value));
            }

            _normalEncoding = value;
        }
    }

    /// <summary>The reader's source slot number (Starfield CE2 texture-set slots 0 to 20), retained for inspection.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The slot is negative.</exception>
    public int? SourceSlot
    {
        get => _sourceSlot;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Source slots are nonnegative.");
            }

            _sourceSlot = value;
        }
    }

    /// <summary>The mask whose weight multiplies this input's value, or null for an unmasked input.</summary>
    /// <exception cref="ArgumentException">A mask is declared on a Normal input.</exception>
    public SceneMaterialLayerMask? Mask
    {
        get => _mask;
        init
        {
            if (value is not null && Role == SceneMaterialLayerInputRole.Normal)
            {
                throw new ArgumentException("A Normal input cannot be masked.", nameof(value));
            }

            _mask = value;
        }
    }

    /// <summary>Copies this input with its sample's and mask's bindings mapped and every other member kept.</summary>
    /// <param name="map">Maps one present binding.</param>
    /// <returns>The mapped input.</returns>
    internal SceneMaterialLayerInput MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map)
    {
        return this with { Sample = Sample.MapBinding(map), Mask = Mask?.MapBindings(map) };
    }
}
