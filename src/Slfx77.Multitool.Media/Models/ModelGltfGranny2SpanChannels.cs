// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Holds the exact helper channels and the constant child rotation of one lowered Granny 2 track.</summary>
/// <remarks>
///     The helper carries the track's whole animated transform: translation and rotation as CUBICSPLINE knot spans
///     when their curves move, otherwise two LINEAR keys, and scale as two LINEAR keys holding a constant. The original
///     node keeps one constant rotation, the child factor of a constant scale/shear.
/// </remarks>
internal sealed class ModelGltfGranny2SpanChannels
{
    /// <summary>Retains completed channels of the matching widths.</summary>
    /// <param name="translation">The helper translation, three lanes.</param>
    /// <param name="rotation">The helper rotation, four lanes.</param>
    /// <param name="scale">The helper scale, three lanes.</param>
    /// <param name="childRotation">The constant rotation of the original node under the helper.</param>
    /// <exception cref="ArgumentNullException">A channel is null.</exception>
    /// <exception cref="ArgumentException">A channel has the wrong width.</exception>
    internal ModelGltfGranny2SpanChannels(ModelGltfGranny2SpanChannel translation,
        ModelGltfGranny2SpanChannel rotation, ModelGltfGranny2SpanChannel scale, Quaternion childRotation)
    {
        ArgumentNullException.ThrowIfNull(translation);
        ArgumentNullException.ThrowIfNull(rotation);
        ArgumentNullException.ThrowIfNull(scale);
        if (translation.Width != 3 || rotation.Width != 4 || scale.Width != 3)
        {
            throw new ArgumentException("Translation and scale have three lanes and rotation four.",
                nameof(rotation));
        }

        Translation = translation;
        Rotation = rotation;
        Scale = scale;
        ChildRotation = childRotation;
    }

    /// <summary>The helper translation channel.</summary>
    internal ModelGltfGranny2SpanChannel Translation { get; }

    /// <summary>The helper rotation channel.</summary>
    internal ModelGltfGranny2SpanChannel Rotation { get; }

    /// <summary>The helper scale channel.</summary>
    internal ModelGltfGranny2SpanChannel Scale { get; }

    /// <summary>The constant rotation of the original node, written as one key at time zero.</summary>
    internal Quaternion ChildRotation { get; }

    /// <summary>The number of keys of all four written channels, the child's single key included.</summary>
    internal int KeyCount => checked(Translation.Times.Count + Rotation.Times.Count + Scale.Times.Count + 1);

    /// <summary>The retained bytes of these channels, charged to the plan's working allowance.</summary>
    internal long Bytes => checked(512L + Translation.Bytes + Rotation.Bytes + Scale.Bytes);

    /// <summary>
    ///     Writes the channels as one constant rotation key on the original node and the helper's rotation, scale and
    ///     translation, in the order the factor keys are written.
    /// </summary>
    /// <param name="node">The original node, which keeps the constant child rotation.</param>
    /// <param name="helper">The appended helper node, which carries the animated transform.</param>
    /// <returns>The four transform channels; each owns its own key times.</returns>
    internal SceneTransformTrack[] Tracks(int node, int helper)
    {
        return
        [
            new SceneTransformTrack(node, SceneTransformProperty.Rotation, new[] { 0f },
                new[] { ChildRotation.X, ChildRotation.Y, ChildRotation.Z, ChildRotation.W }),
            Track(helper, SceneTransformProperty.Rotation, Rotation),
            Track(helper, SceneTransformProperty.Scale, Scale),
            Track(helper, SceneTransformProperty.Translation, Translation)
        ];
    }

    /// <summary>Copies one channel's stored keys and interpolation into a transform channel.</summary>
    private static SceneTransformTrack Track(int node, SceneTransformProperty property,
        ModelGltfGranny2SpanChannel channel)
    {
        return new SceneTransformTrack(node, property, channel.Times, channel.Values, channel.Interpolation);
    }
}
