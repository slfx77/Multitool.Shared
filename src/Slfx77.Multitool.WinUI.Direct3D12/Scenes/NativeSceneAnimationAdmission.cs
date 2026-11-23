// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separates numeric animation sampling from the native renderer's implemented update paths.</summary>
public static class NativeSceneAnimationAdmission
{
    /// <summary>Admits only property curves consumed by the native shader, texture staging and visibility presentation.</summary>
    /// <param name="document">The immutable scene, including mixed supported/unsupported clips.</param>
    /// <param name="cancellationToken">Cancellation checked between source clips.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">Property animation would be omitted by native preparation.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    public static void Validate(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in clip.PropertyTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var kind = track.Target.Kind;
                if (kind == ScenePropertyKind.NodeVisibility)
                {
                    continue;
                }

                if ((uint)track.Target.Index >= (uint)document.Materials.Count)
                {
                    throw new InvalidDataException("A native property track addresses an absent material.");
                }

                var material = document.Materials[track.Target.Index];
                switch (kind)
                {
                    case ScenePropertyKind.MaterialBaseColor:
                    case ScenePropertyKind.MaterialAlpha:
                        break;
                    case ScenePropertyKind.MaterialEmissiveColor:
                    case ScenePropertyKind.MaterialEmissiveStrength:
                        if (material.Unlit)
                        {
                            throw new NotSupportedException(
                                "Native property animation cannot add emission to the unlit shader profile.");
                        }

                        break;
                    case ScenePropertyKind.MaterialSpecularColor:
                        if (material.Unlit || material.LightingModel != SceneLightingModel.MetallicRoughness)
                        {
                            throw new NotSupportedException(
                                "Native specular property animation requires the metallic-roughness shader profile.");
                        }

                        break;
                    case ScenePropertyKind.LayerOffsetU:
                    case ScenePropertyKind.LayerOffsetV:
                    case ScenePropertyKind.LayerScaleU:
                    case ScenePropertyKind.LayerScaleV:
                    case ScenePropertyKind.LayerRotation:
                        if ((uint)track.Target.LayerIndex >= (uint)material.Layers.Count)
                        {
                            throw new InvalidDataException(
                                "A native property track addresses an absent texture-layer occurrence.");
                        }

                        SceneAnimatedMaterialSource.Validate(material, track.Target.Index);
                        break;
                    default:
                        throw new NotSupportedException($"Native property animation does not implement {kind}.");
                }
            }
        }
    }
}
