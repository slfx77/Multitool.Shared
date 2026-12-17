using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Explicit authored transform components; matrix-only nodes are never decomposed implicitly.</summary>
/// <param name="Translation">The local position.</param>
/// <param name="Rotation">The authored unit quaternion.</param>
/// <param name="Scale">The local scale, including valid zero and negative components.</param>
public readonly record struct SceneTrs(Vector3 Translation, Quaternion Rotation, Vector3 Scale)
{
    /// <summary>Composes the authored components using the scene's row-vector convention.</summary>
    /// <returns>Scale times rotation times translation, without decomposition or normalization.</returns>
    public Matrix4x4 ToMatrix()
    {
        return Matrix4x4.CreateScale(Scale) *
               Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Translation);
    }
}
