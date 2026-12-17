// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Groups the coherent sampled values for one source draw without changing their interpretation.</summary>
internal readonly struct NativeSceneDrawState
{
    /// <summary>Gets the existing prepared material-resource owner borrowed through this draw's lifetime.</summary>
    internal required SceneTextureResources Textures { get; init; }

    /// <summary>Gets the exact coherent normal-preparation outcome for this source instance.</summary>
    internal required SceneNormalStatus NormalStatus { get; init; }

    /// <summary>Gets the camera, wireframe and ambient policy borrowed for this draw.</summary>
    internal required SceneRenderParameters Parameters { get; init; }

    /// <summary>Gets the same resolved visible-surface content rectangle used by rendering and input.</summary>
    internal required SceneViewportFraming Framing { get; init; }

    /// <summary>Gets the translation from visible-surface pixels into this pass's target, zero for color.</summary>
    internal required Vector2 ViewportTranslation { get; init; }

    /// <summary>Gets the final row-vector transform including billboard or sky correction.</summary>
    internal required Matrix4x4 ViewProjection { get; init; }

    /// <summary>Gets the corrected unit light direction and intensity.</summary>
    internal required Vector4 LightDirection { get; init; }

    /// <summary>Gets the corrected view/eye vector, with W indicating perspective.</summary>
    internal required Vector4 ViewDirection { get; init; }

    /// <summary>Gets the complete sampled linear material color.</summary>
    internal required Vector4 BaseColor { get; init; }

    /// <summary>Gets the complete sampled linear emissive factor.</summary>
    internal required Vector3 Emission { get; init; }

    /// <summary>Gets the complete sampled linear specular factor.</summary>
    internal required Vector3 SpecularColor { get; init; }

    /// <summary>Gets the clockwise-front raster policy after source and projection compensation.</summary>
    internal required bool WindingClockwise { get; init; }

    /// <summary>Gets the current color or integer inspection pass.</summary>
    internal required NativeSceneDrawPass Pass { get; init; }

    /// <summary>Gets the raster-facing filter for integer inspection.</summary>
    internal required InspectionTriangleFaces InspectionFaces { get; init; }

    /// <summary>Gets the actual sample count of this pass.</summary>
    internal required uint SampleCount { get; init; }

    /// <summary>Gets the immutable scene color arithmetic; inspection retains its independent integer output.</summary>
    internal required NativeSceneColorDomain ColorDomain { get; init; }

    /// <summary>Gets the exact representation bound to the color and inspection depth views.</summary>
    internal required NativeSceneDepthFormat DepthFormat { get; init; }
}
