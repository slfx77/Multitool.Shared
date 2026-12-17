namespace SharpGLTF.Schema2;

/// <summary>
///     The name of the node's TRS property to animate, or the <see cref="weights" /> of the Morph Targets it instantiates.
///     For the <see cref="translation" /> property, the values that are provided by the sampler are the translation along
///     the X, Y, and Z axes. For the <see cref="rotation" /> property, the values are a quaternion in the order (x, y, z,
///     w), where w is the scalar. For the <see cref="scale" /> property, the values are the scaling factors along the X,
///     Y, and Z axes.
/// </summary>
public enum PropertyPath
{
    translation,
    rotation,
    scale,
    weights,
    pointer
}
