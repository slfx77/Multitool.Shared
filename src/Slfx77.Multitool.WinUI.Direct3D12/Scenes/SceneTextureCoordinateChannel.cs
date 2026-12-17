using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Borrows one map's original UV domain and prepares its optional affine transform once per draw.</summary>
internal readonly struct SceneTextureCoordinateChannel
{
    private readonly IReadOnlyList<Vector2>? _coordinates;
    private readonly Matrix3x2 _transform;
    private readonly bool _hasTransform;

    /// <summary>Resolves the effective source set and retains transform coefficients without allocating vertex arrays.</summary>
    /// <param name="primitive">The original geometry and parallel additional UV domains.</param>
    /// <param name="binding">The per-map image/sampler occurrence, or null for unchanged UV0.</param>
    /// <param name="sampledTransform">The exact occurrence's posed transform; its coordinate override must remain unchanged.</param>
    /// <exception cref="InvalidDataException">The domain is absent/incomplete or the binding contains invalid transform data.</exception>
    internal SceneTextureCoordinateChannel(ScenePrimitive primitive, SceneTextureBinding? binding,
        SceneTextureTransform? sampledTransform = null)
    {
        _coordinates = null;
        _transform = default;
        if (sampledTransform is { } sampled &&
            sampled.TextureCoordinateOverride != binding?.Transform?.TextureCoordinateOverride)
        {
            throw new InvalidDataException(
                "A sampled native texture transform cannot change its source coordinate override.");
        }

        var effectiveTransform = sampledTransform ?? binding?.Transform;
        _hasTransform = effectiveTransform is not null;
        if (effectiveTransform is { } transform)
        {
            _transform = transform.ToMatrix();
        }

        var index = binding?.EffectiveTextureCoordinateSet ?? 0;
        if (binding?.TextureCoordinateSet is < 0 || index < 0 || index > primitive.AdditionalTextureCoordinates.Count)
        {
            throw new InvalidDataException("A native material binding selects an absent texture-coordinate set.");
        }

        if (index == 0)
        {
            return;
        }

        _coordinates = primitive.AdditionalTextureCoordinates[index - 1].Values;
        if (_coordinates.Count != primitive.Vertices.Count)
        {
            throw new InvalidDataException("Texture coordinates differ from the original vertex domain.");
        }
    }

    /// <summary>Transforms a single original vertex coordinate without quantizing or applying sampler wrapping.</summary>
    /// <param name="vertexIndex">The original vertex identity in the selected parallel domain.</param>
    /// <param name="primary">The vertex's authored UV0 used when no additional set is selected.</param>
    /// <returns>Finite texture coordinates for this map's native shader input.</returns>
    /// <exception cref="InvalidDataException">The transformed result cannot be represented by the native float UV domain.</exception>
    /// <remarks>
    ///     Double intermediates avoid overflow when large opposite terms cancel. An invalid result fails
    ///     pose staging before publication, preserving the previously complete native frame.
    /// </remarks>
    internal Vector2 Read(int vertexIndex, Vector2 primary)
    {
        var value = _coordinates?[vertexIndex] ?? primary;
        if (!_hasTransform)
        {
            return value;
        }

        var mapped = new Vector2(
            (float)((double)value.X * _transform.M11 + (double)value.Y * _transform.M21 + _transform.M31),
            (float)((double)value.X * _transform.M12 + (double)value.Y * _transform.M22 + _transform.M32));
        if (!float.IsFinite(mapped.X) || !float.IsFinite(mapped.Y))
        {
            throw new InvalidDataException("Transformed texture coordinates exceed the native finite float domain.");
        }

        return mapped;
    }
}
