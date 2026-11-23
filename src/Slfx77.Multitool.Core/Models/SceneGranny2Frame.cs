// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains a qualified Granny 2 local frame with its matrix dispatch components and operation precision.</summary>
/// <remarks>
///     The transform remains in scene row-vector convention without decomposition or additional normalization.
///     The default struct is invalid. Public composite construction and native world composition remain distinct
///     operations.
/// </remarks>
public readonly record struct SceneGranny2Frame
{
    private const SceneGranny2TransformComponents KnownComponents = SceneGranny2TransformComponents.Translation |
                                                                    SceneGranny2TransformComponents.Rotation |
                                                                    SceneGranny2TransformComponents.ScaleShear;

    /// <summary>Retains a finite frame and explicit qualified Granny 2 matrix policy.</summary>
    /// <param name="transform">The complete finite frame, including raw quaternion amplitude and signed scale/shear.</param>
    /// <param name="components">Any combination of the three native transform component bits.</param>
    /// <param name="precision">The explicit PC24 or PC53 precision for x87 matrix operations.</param>
    /// <exception cref="ArgumentException">The transform is invalid, including a default-constructed transform.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component bits or precision are undefined.</exception>
    public SceneGranny2Frame(SceneGrannySrt transform, SceneGranny2TransformComponents components,
        SceneGranny2Precision precision)
    {
        SceneGrannySrt.Validate(transform, nameof(transform));
        if ((components & ~KnownComponents) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(components));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        Transform = transform;
        Components = components;
        Precision = precision;
    }

    /// <summary>The complete finite stored transform without decomposition or normalization.</summary>
    public SceneGrannySrt Transform { get; }

    /// <summary>The retained native component bits, independent of the stored components' numerical values.</summary>
    public SceneGranny2TransformComponents Components { get; }

    /// <summary>The explicit operation precision used by x87 matrix paths; qualified SSE steps remain binary32.</summary>
    public SceneGranny2Precision Precision { get; }

    /// <summary>Builds the native public composite matrix, which always reads translation and rotation.</summary>
    /// <param name="cancellationToken">Cancels before matrix arithmetic and publication.</param>
    /// <returns>The finite row-vector local composite matrix.</returns>
    /// <exception cref="ArgumentException">The frame is invalid, including the default struct.</exception>
    /// <exception cref="ArithmeticException">Required matrix arithmetic or storage cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Matrix construction is canceled.</exception>
    /// <remarks>Time and auxiliary space are constant. This operation does not replace world-builder dispatch.</remarks>
    public Matrix4x4 ToLocalMatrix(CancellationToken cancellationToken = default)
    {
        return SceneGranny2TransformMath.BuildLocalComposite(Transform, Components, Precision, cancellationToken);
    }

    /// <summary>Composes this frame with its parent using the qualified native component dispatch.</summary>
    /// <param name="parent">The finite affine parent or explicit model-root matrix in row-vector convention.</param>
    /// <param name="cancellationToken">Cancels before matrix arithmetic and publication.</param>
    /// <returns>The finite world matrix using the native SSE-capable dispatch and explicit x87 precision.</returns>
    /// <exception cref="ArgumentException">The frame is invalid or the parent is not finite and affine.</exception>
    /// <exception cref="ArithmeticException">Required matrix arithmetic or storage cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Matrix composition is canceled.</exception>
    /// <remarks>Time and auxiliary space are constant; no inverse bind, root correction or extra normalization is applied.</remarks>
    public Matrix4x4 ComposeWorld(Matrix4x4 parent, CancellationToken cancellationToken = default)
    {
        return SceneGranny2TransformMath.ComposeWorld(Transform, parent, Components, Precision, cancellationToken);
    }

    /// <summary>Forms a skin matrix using this frame's retained native dispatch and operation precision.</summary>
    /// <param name="inverseBind">The original finite affine inverse bind.</param>
    /// <param name="world">The already stored finite affine world matrix for this exact joint.</param>
    /// <param name="cancellationToken">Cancellation before arithmetic and publication.</param>
    /// <returns>The native inverse-bind/world product; no inverse reconstruction or deformation is applied.</returns>
    /// <exception cref="ArgumentException">The frame or either matrix is invalid.</exception>
    /// <exception cref="ArithmeticException">Required arithmetic or matrix storage cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    /// <remarks>Time and auxiliary space are constant. Sampled flags select arithmetic independently of rest flags.</remarks>
    public Matrix4x4 ComposeSkinMatrix(Matrix4x4 inverseBind, Matrix4x4 world,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(this, nameof(SceneGranny2Frame));
        return SceneGranny2TransformMath.ComposeSkinMatrix(inverseBind, world, Components, Precision,
            cancellationToken);
    }

    /// <summary>Validates even default-constructed frames before a consuming scene node retains them.</summary>
    /// <param name="value">The complete frame and its explicit matrix policy.</param>
    /// <param name="argumentName">The consuming caller's parameter name for an invalid frame.</param>
    /// <exception cref="ArgumentException">The transform, component bits or precision are invalid.</exception>
    internal static void Validate(in SceneGranny2Frame value, string argumentName)
    {
        SceneGrannySrt.Validate(value.Transform, argumentName);
        if ((value.Components & ~KnownComponents) != 0 || !Enum.IsDefined(value.Precision))
        {
            throw new ArgumentException(
                "A Granny 2 frame requires known component bits and an explicit operation precision.", argumentName);
        }
    }
}
