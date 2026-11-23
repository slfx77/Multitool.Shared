// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separates final geometric orientation from source material culling and raster inspection face filters.</summary>
internal static class SceneWindingPolicy
{
    /// <summary>Combines exact component signs without rounding a matrix product or treating a tiny determinant as zero.</summary>
    /// <param name="posedWorld">The finite affine rigid-instance transform before camera presentation.</param>
    /// <param name="presentationCorrection">The finite orthogonal world correction, including any reflection.</param>
    /// <returns>Negative one for a reflected rigid draw, zero for singular geometry, or positive one otherwise.</returns>
    internal static int RigidSign(Matrix4x4 posedWorld, Matrix4x4 presentationCorrection)
    {
        return SceneRigidOrientation.GetSign(posedWorld) * SceneRigidOrientation.GetSign(presentationCorrection);
    }

    /// <summary>Chooses whether the rasterizer reverses its front convention to retain authored front faces.</summary>
    /// <param name="source">Optional source-renderer rule; absence preserves the native renderer's established policy.</param>
    /// <param name="skinned">Whether joint deformation prevents one rigid determinant from proving every face's orientation.</param>
    /// <param name="geometricSign">The exact final rigid orientation; ignored for skinned draws.</param>
    /// <param name="doubleSided">Whether the material draws both sides, making skin culling compensation unnecessary.</param>
    /// <returns>False for drawn-winding culling and two-sided skin draws; otherwise true only for a known rigid reflection.</returns>
    /// <exception cref="NotSupportedException">
    ///     An explicit single-sided authored-front skin declaration requires unimplemented
    ///     per-face analysis.
    /// </exception>
    /// <remarks>
    ///     Two-sided skins retain the established drawn-front flag for shading and geometric inspection.
    ///     Existing rigid compensation stays unchanged, including rigid two-sided normal orientation.
    /// </remarks>
    internal static bool CompensatesReflection(SceneReflectedFaces? source, bool skinned, int geometricSign,
        bool doubleSided = false)
    {
        if (source?.Rule == SceneReflectedFaceRule.DrawnWinding)
        {
            return false;
        }

        if (skinned)
        {
            if (!doubleSided && source?.Rule == SceneReflectedFaceRule.AuthoredFront)
            {
                throw new NotSupportedException(
                    "Authored-front culling through skin deformation requires per-triangle orientation support.");
            }

            return false;
        }

        return geometricSign < 0;
    }

    /// <summary>Maps a final world-winding query to the shader's front flag after the selected rasterizer compensation.</summary>
    /// <param name="geometricFaces">
    ///     The caller's desired faces in the final drawn geometry, independent of source material
    ///     culling.
    /// </param>
    /// <param name="compensatesReflection">Whether the actual pipeline inverted its front convention.</param>
    /// <returns>The filter for SV_IsFrontFace; the geometric reflection is already present in rasterized positions.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The face selection is undefined.</exception>
    internal static InspectionTriangleFaces RasterFaces(InspectionTriangleFaces geometricFaces,
        bool compensatesReflection)
    {
        if (geometricFaces is < InspectionTriangleFaces.Both or > InspectionTriangleFaces.Back)
        {
            throw new ArgumentOutOfRangeException(nameof(geometricFaces));
        }

        if (!compensatesReflection || geometricFaces == InspectionTriangleFaces.Both)
        {
            return geometricFaces;
        }

        return geometricFaces == InspectionTriangleFaces.Front
            ? InspectionTriangleFaces.Back
            : InspectionTriangleFaces.Front;
    }
}
