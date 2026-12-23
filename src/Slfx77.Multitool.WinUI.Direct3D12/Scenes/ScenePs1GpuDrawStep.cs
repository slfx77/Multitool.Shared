// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One draw of a PS1 GPU primitive: the pipeline variant within its layer and the surface flags.</summary>
/// <param name="Variant">The variant (<see cref="ScenePs1GpuPipelines" />).</param>
/// <param name="SurfaceFlags">The surface flags (<see cref="ScenePs1GpuConstants" />).</param>
/// <remarks>
///     As NeversoftMultitool's PsxV6StaticSceneRoute records: an opaque surface, inspection and wireframe draw once; a
///     surface with a blend rate draws its solid texels through the unblended pipeline, then its STP texels through the
///     rate's pipeline; an untextured surface with a rate blends everywhere in one draw. Rate 0 writes half alpha and
///     rate 3 scales the front colour by a quarter. A Display program has no rate, so it draws once, as NeversoftMultitool
///     draws a v6 surface.
/// </remarks>
internal readonly record struct ScenePs1GpuDrawStep(int Variant, uint SurfaceFlags)
{
    /// <summary>The most steps one primitive draws.</summary>
    internal const int MaximumSteps = 2;

    /// <summary>Plans the draws of one primitive.</summary>
    /// <param name="material">The primitive's material.</param>
    /// <param name="program">Its PS1 GPU program.</param>
    /// <param name="inspection">Whether the pass is inspection.</param>
    /// <param name="clockwise">Whether clockwise triangles are front-facing.</param>
    /// <param name="wireframe">Whether the draw is wireframe.</param>
    /// <param name="steps">Receives the steps, at least <see cref="MaximumSteps" /> long.</param>
    /// <param name="viewerFlags">The recording's packet overrides, shared by both passes and picking.</param>
    /// <returns>The step count, one or two.</returns>
    internal static int Plan(SceneMaterial material, ScenePs1GpuProgram program, bool inspection, bool clockwise,
        bool wireframe, Span<ScenePs1GpuDrawStep> steps, uint viewerFlags = 0)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps.Length, MaximumSteps, nameof(steps));
        var surface = ScenePs1GpuConstants.SurfaceFlags(material, program) | viewerFlags;
        var variant = ScenePs1GpuPipelines.Variant(inspection, clockwise, material.DoubleSided, wireframe);
        // Picking and wireframe cover a semi-transparent surface once, like a solid one.
        if (inspection || wireframe || program.BlendRate is not { } rate)
        {
            steps[0] = new ScenePs1GpuDrawStep(variant, surface);
            return 1;
        }

        var count = 0;
        var textured = material.Texture is not null;
        if (textured)
        {
            // The PS1 GPU blends only texels whose STP bit is set; the others are drawn solid.
            steps[count++] = new ScenePs1GpuDrawStep(variant, surface | ScenePs1GpuConstants.SolidTexelsOnly);
        }

        var blend = (textured ? ScenePs1GpuConstants.MarkedTexelsOnly : 0u) |
                    (rate == ScenePs1GpuBlendRate.Average ? ScenePs1GpuConstants.HalfAlpha : 0u) |
                    (rate == ScenePs1GpuBlendRate.AddQuarter ? ScenePs1GpuConstants.QuarterFront : 0u);
        steps[count++] = new ScenePs1GpuDrawStep(
            ScenePs1GpuPipelines.BlendVariant(rate, clockwise, material.DoubleSided), surface | blend);
        return count;
    }
}
