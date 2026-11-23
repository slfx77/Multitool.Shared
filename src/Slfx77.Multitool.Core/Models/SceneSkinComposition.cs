using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Shares complete palette composition between sampled poses and rest presentation admission.</summary>
internal static class SceneSkinComposition
{
    /// <summary>Combines the stored inverse and joint world using the current frame's explicit arithmetic.</summary>
    /// <param name="skin">The validated palette and declared bind interpretation.</param>
    /// <param name="joint">The exact ordinal within that palette.</param>
    /// <param name="world">The already composed joint world.</param>
    /// <param name="frame">The current native source frame, or null for ordinary matrix arithmetic.</param>
    /// <param name="cancellationToken">Cancellation checked before composition and within native arithmetic.</param>
    /// <returns>The complete finite composite, preserving direct joint-world mode without multiplication.</returns>
    /// <exception cref="ArithmeticException">The composite is not finite and affine.</exception>
    /// <exception cref="OperationCanceledException">Composition was canceled.</exception>
    internal static Matrix4x4 Compose(SceneSkin skin, int joint, Matrix4x4 world,
        SceneGranny2Frame? frame, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var matrix = world;
        if (skin.BindMode != SceneSkinBindMode.JointLocalIdentity)
        {
            var inverseBind = skin.InverseBindMatrices[joint];
            matrix = frame is { } granny2
                ? granny2.ComposeSkinMatrix(inverseBind, world, cancellationToken)
                : inverseBind * world;
        }

        if (!SceneValidation.IsFiniteAffine(matrix))
        {
            throw new ArithmeticException("A posed skin matrix is not finite and affine.");
        }

        return matrix;
    }
}
