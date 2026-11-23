// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Removes unsampled output resources after every material-specific image replacement has finished.</summary>
/// <remarks>
///     Only ordinary material bindings participate. Equal names, bytes or sampler values do not
///     merge distinct source identities. Auxiliary maps scale with referenced resources, not unused payload sizes.
/// </remarks>
internal static class ModelGltfResources
{
    /// <summary>Compacts final image/sampler domains in stable original order and remaps every ordinary binding.</summary>
    /// <param name="materials">Already lowered ordinary materials; source form and render state must be absent.</param>
    /// <param name="images">Borrowed immutable output image objects, including any now-unused replaced images.</param>
    /// <param name="samplers">The original output sampler domain, before final compaction.</param>
    /// <param name="cancellationToken">Cancellation observed before and during all collection traversal and remapping.</param>
    /// <returns>Owned list snapshots with remapped materials and original used image objects; no image payload is copied.</returns>
    /// <exception cref="ArgumentNullException">An input collection is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A material is null or unlowered, a used image is null, or a binding index is
    ///     outside its domain.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested; no partial result is returned.</exception>
    internal static ModelGltfResourceResult Compact(IReadOnlyList<SceneMaterial> materials,
        IReadOnlyList<SceneImage> images, IReadOnlyList<SceneSampler> samplers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(samplers);
        cancellationToken.ThrowIfCancellationRequested();
        var usedImages = new SortedSet<int>();
        var usedSamplers = new SortedSet<int>();
        foreach (var material in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (material is null || material.Source is not null || material.RenderState is not null)
            {
                throw new ArgumentException(
                    "Resource compaction requires non-null, already lowered ordinary materials.", nameof(materials));
            }

            foreach (var binding in Bindings(material))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (binding.ImageIndex < 0 || binding.ImageIndex >= images.Count ||
                    binding.SamplerIndex < 0 || binding.SamplerIndex >= samplers.Count)
                {
                    throw new ArgumentException("A final material binding is outside the image or sampler domain.",
                        nameof(materials));
                }

                if (images[binding.ImageIndex] is null)
                {
                    throw new ArgumentException("A referenced output image is null.", nameof(images));
                }

                usedImages.Add(binding.ImageIndex);
                usedSamplers.Add(binding.SamplerIndex);
            }
        }

        var imageMap = new Dictionary<int, int>(usedImages.Count);
        var finalImages = new List<SceneImage>(usedImages.Count);
        foreach (var originalIndex in usedImages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            imageMap.Add(originalIndex, finalImages.Count);
            finalImages.Add(images[originalIndex]);
        }

        var samplerMap = new Dictionary<int, int>(usedSamplers.Count);
        var finalSamplers = new List<SceneSampler>(usedSamplers.Count);
        foreach (var originalIndex in usedSamplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            samplerMap.Add(originalIndex, finalSamplers.Count);
            finalSamplers.Add(samplers[originalIndex]);
        }

        var finalMaterials = new List<SceneMaterial>(materials.Count);
        foreach (var material in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            finalMaterials.Add(ModelGltfMaterials.Rebind(material,
                binding => binding with
                {
                    ImageIndex = imageMap[binding.ImageIndex], SamplerIndex = samplerMap[binding.SamplerIndex]
                },
                cancellationToken));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfResourceResult(finalMaterials.AsReadOnly(), finalImages.AsReadOnly(),
            finalSamplers.AsReadOnly());
    }

    /// <summary>Enumerates every present ordinary map occurrence without collapsing shared image or sampler identities.</summary>
    /// <param name="material">An already lowered material.</param>
    /// <returns>The optional bindings in a fixed role order, skipping absent roles.</returns>
    private static IEnumerable<SceneTextureBinding> Bindings(SceneMaterial material)
    {
        if (material.Texture is { } color)
        {
            yield return color;
        }

        if (material.NormalTexture is { } normal)
        {
            yield return normal;
        }

        if (material.MetallicRoughnessTexture is { } metallicRoughness)
        {
            yield return metallicRoughness;
        }

        if (material.SpecularTexture is { } specular)
        {
            yield return specular;
        }

        if (material.SpecularColorTexture is { } specularColor)
        {
            yield return specularColor;
        }

        if (material.OcclusionTexture is { } occlusion)
        {
            yield return occlusion;
        }

        if (material.EmissiveTexture is { } emissive)
        {
            yield return emissive;
        }

        if (material.TransmissionTexture is { } transmission)
        {
            yield return transmission;
        }

        if (material.ClearcoatTexture is { } clearcoat)
        {
            yield return clearcoat;
        }

        if (material.ClearcoatRoughnessTexture is { } roughness)
        {
            yield return roughness;
        }

        if (material.ClearcoatNormalTexture is { } coatNormal)
        {
            yield return coatNormal;
        }
    }
}
