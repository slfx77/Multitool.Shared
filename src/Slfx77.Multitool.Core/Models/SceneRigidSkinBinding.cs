namespace Slfx77.Multitool.Core.Models;

/// <summary>Selects one skin-composite matrix as an unskinned mesh node's complete world transform.</summary>
/// <param name="SkinIndex">The exact document skin whose authored bind interpretation is retained.</param>
/// <param name="JointIndex">The index within that skin's joint palette, not a document node index.</param>
/// <remarks>
///     The selected joint must be the mesh node's immediate parent. The mesh node has an identity matrix-only
///     local transform and no transform channels; descendants inherit the selected composite normally.
///     This is distinct from vertex skinning: no influences, normalization or CPU skin arithmetic are invented.
///     The current joint frame determines palette arithmetic, including source-specific rounding.
///     Structural validation admits this declaration; consumers must evaluate or explicitly lower it.
/// </remarks>
public sealed record SceneRigidSkinBinding(int SkinIndex, int JointIndex);
