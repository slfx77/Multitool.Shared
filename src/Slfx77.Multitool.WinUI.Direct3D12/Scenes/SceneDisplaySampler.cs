using System.Collections.ObjectModel;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Maps one declared scene sampler and the display filtering policy to its native sampler description.</summary>
/// <remarks>
///     <para>
///         <see cref="NativeSceneDisplayFiltering.Declared" /> preserves the renderer's independent filter mapping:
///         minification, magnification and mip filtering map independently to point or linear, Automatic is linear, LOD
///         stays at level 0 through the view unless the declared minification filter requests mipmaps, and source
///         anisotropy
///         is retained where declared. MaxLOD stays unbounded so it cannot suppress the declared minification filter.
///     </para>
///     <para>
///         Distance filtering admits every level the image's view holds (MaxLOD unbounded; the view's level count bounds
///         it, so an image left without a chain stays at level 0 through the same sampler), filters minification linearly
///         within and between levels with no LOD bias, and keeps the declared wraps and magnification: a Nearest
///         magnification selects MIN_LINEAR_MAG_POINT_MIP_LINEAR, which the hardware applies at LOD 0 and below, so the
///         same texel is shown up close as before. Anisotropic point magnification requires the admitted shader gather
///         helper. Sampler identities used by
///         high-precision images keep declared display sampling for every binding sharing that identity. Component-view
///         samplers are considered separately. Portable: linked by the headless test project.
///     </para>
///     <para>
///         Component views expose only level zero. Their sampler retains the source filter bits and wraps but leaves
///         MaxLOD unbounded, so a sampler clamp does not suppress the minification filter for that one-level view.
///         Ordinary Declared nonmip bindings use the same sampler description and a color or data view exposing only
///         level zero, independently of other bindings that use the image's complete chain.
///     </para>
/// </remarks>
internal static class SceneDisplaySampler
{
    /// <summary>Creates the native description for one declared sampler under a display filtering policy.</summary>
    /// <param name="source">The exact declared filter and wrap values.</param>
    /// <param name="policy">The preparation's display filtering.</param>
    /// <returns>The native sampler description.</returns>
    /// <exception cref="ArgumentNullException">The policy is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A filter or wrap value is invalid.</exception>
    internal static SamplerDescription Create(SceneSampler source, NativeSceneDisplayFiltering policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        var maximum = ResolveMaximumAnisotropy(source, policy);
        if (maximum == 0)
        {
            return CreateDeclared(source);
        }

        return CreateFiltered(source, maximum);
    }

    /// <summary>Resolves source intent separately from the optional display override; absent authored caps use native sixteen.</summary>
    /// <param name="source">Unchanged authored sampler.</param>
    /// <param name="policy">Effective display policy after precision/format admission.</param>
    /// <returns>Zero for ordinary declared filters, one for trilinear, otherwise the native anisotropy maximum.</returns>
    /// <exception cref="NotSupportedException">The positive authored maximum exceeds the implemented native cap.</exception>
    internal static int ResolveMaximumAnisotropy(SceneSampler source, NativeSceneDisplayFiltering policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (source.Anisotropy is not null && source.MinFilter is not
                (SceneTextureFilter.Automatic or SceneTextureFilter.LinearMipmapLinear))
        {
            throw new ArgumentException("Authored anisotropy contradicts the declared minification filter.",
                nameof(source));
        }

        if (source.Anisotropy is { Maximum: <= 0 })
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }

        if (source.Anisotropy is { Maximum: > NativeSceneDisplayFiltering.MaximumSupportedAnisotropy })
        {
            throw new NotSupportedException(
                "The authored anisotropy maximum exceeds the native cap; it was not clamped.");
        }

        if (policy.FiltersDistance)
        {
            return policy.MaximumAnisotropy;
        }

        return source.Anisotropy is { } authored
            ? authored.Maximum ?? NativeSceneDisplayFiltering.MaximumSupportedAnisotropy
            : 0;
    }

    /// <summary>Whether the native anisotropic descriptor needs the shader's independent nearest-magnification path.</summary>
    internal static bool RequiresPointMagnification(SceneSampler source, NativeSceneDisplayFiltering policy)
    {
        return source.MagFilter == SceneTextureFilter.Nearest && ResolveMaximumAnisotropy(source, policy) > 1;
    }

    /// <summary>
    ///     Admits the exact shader/format capability, retaining display-only trilinear fallback without degrading
    ///     authored sampling.
    /// </summary>
    /// <param name="source">Original sampler and nullable authored maximum.</param>
    /// <param name="policy">Precision-adjusted requested policy.</param>
    /// <param name="pointGatherSupported">All reachable typed formats and the active shader implement point magnification.</param>
    /// <returns>The requested policy, or N=1 for an unsupported display-only point request.</returns>
    /// <exception cref="NotSupportedException">Authored anisotropic point magnification is unsupported by this shader/format.</exception>
    internal static NativeSceneDisplayFiltering AdmitPointMagnification(SceneSampler source,
        NativeSceneDisplayFiltering policy, bool pointGatherSupported)
    {
        // A display override must not conceal authored sampling that the active custom shader cannot preserve.
        var authoredMaximum = ResolveMaximumAnisotropy(source, NativeSceneDisplayFiltering.Declared);
        if (!pointGatherSupported && source.MagFilter == SceneTextureFilter.Nearest && authoredMaximum > 1)
        {
            throw new NotSupportedException(
                "The active shader or typed texture format cannot preserve authored anisotropic point magnification.");
        }

        if (!RequiresPointMagnification(source, policy) || pointGatherSupported)
        {
            return policy;
        }

        return NativeSceneDisplayFiltering.FilteredDistance(1);
    }

    /// <summary>Creates one hardware descriptor; point magnification above one is provided by the admitted shader helper.</summary>
    private static SamplerDescription CreateFiltered(SceneSampler source, int maximum)
    {
        RequireMinification(source.MinFilter, nameof(source));
        var point = source.MagFilter switch
        {
            SceneTextureFilter.Automatic or SceneTextureFilter.Linear => false,
            SceneTextureFilter.Nearest => true,
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        var filter = point ? Filter.MinLinearMagPointMipLinear : Filter.MinMagMipLinear;
        if (maximum > 1)
        {
            filter = Filter.Anisotropic;
        }

        return new SamplerDescription
        {
            Filter = filter,
            AddressU = AddressMode(source.WrapU), AddressV = AddressMode(source.WrapV),
            AddressW = TextureAddressMode.Clamp, MipLODBias = 0, MaxAnisotropy = (uint)maximum,
            ComparisonFunction = ComparisonFunction.Never, MinLOD = 0, MaxLOD = float.MaxValue
        };
    }

    /// <summary>Preserves source interpolation for a component view that exposes only level zero.</summary>
    /// <param name="source">The exact source filter and wrap declaration.</param>
    /// <returns>The declared filter bits and wraps without a sampler-level maximum LOD clamp.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A filter or wrap value is invalid.</exception>
    /// <remarks>
    ///     The SRV's single exposed level prevents lower-mip access, including when its resource is shared with a color or
    ///     data chain. Ordinary declared bindings independently limit their views through <see cref="VisibleMipCount" />.
    /// </remarks>
    internal static SamplerDescription CreateComponentView(SceneSampler source)
    {
        return CreateDeclared(source);
    }

    /// <summary>Limits an ordinary binding's view without clamping the sampler's minification LOD.</summary>
    /// <param name="source">The exact declared sampler whose minification filter may request mipmaps.</param>
    /// <param name="effectivePolicy">The sampler identity's effective policy, including high-precision fallback.</param>
    /// <param name="availableMipCount">Positive level count in this role's admitted color or data resource.</param>
    /// <returns>The complete available chain for distance or declared mip filtering; otherwise only level zero.</returns>
    /// <exception cref="ArgumentNullException">The effective policy is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The available level count is not positive.</exception>
    internal static int VisibleMipCount(SceneSampler source, NativeSceneDisplayFiltering effectivePolicy,
        int availableMipCount)
    {
        ArgumentNullException.ThrowIfNull(effectivePolicy);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(availableMipCount);
        return effectivePolicy.FiltersDistance || source.UsesMipmaps ? availableMipCount : 1;
    }

    /// <summary>Determines whether raw component sampling needs a descriptor separate from the display sampler.</summary>
    /// <param name="source">The exact source filter and wrap declaration.</param>
    /// <param name="policy">The effective display policy for this sampler identity.</param>
    /// <returns>True only when the complete native descriptions differ.</returns>
    /// <remarks>Ordinary Declared descriptions share the component sampler; their views limit mip access separately.</remarks>
    internal static bool NeedsDeclaredComponentSampler(SceneSampler source, NativeSceneDisplayFiltering policy)
    {
        return !Create(source, policy).Equals(CreateComponentView(source));
    }

    /// <summary>Finds sampler identities that must retain declared sampling for selected high-precision images.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="materialIndices">Distinct drawn material indices.</param>
    /// <param name="floatImages">Selected images decoded to float32 storage.</param>
    /// <param name="cancellationToken">Checked for every material and binding.</param>
    /// <returns>Exact sampler and affected RGBA8 binding/image identities; no descriptor splitting is needed.</returns>
    internal static PrecisionFallback FindPrecisionFallback(ModelDocument document,
        IEnumerable<int> materialIndices, IReadOnlySet<int> floatImages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(materialIndices);
        ArgumentNullException.ThrowIfNull(floatImages);
        var bindings = new List<SceneTextureBinding>();
        foreach (var index in materialIndices.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[index];
            SceneTextureBinding?[] roles =
            [
                material.Texture, material.NormalTexture, material.OcclusionTexture, material.MetallicRoughnessTexture,
                material.SpecularTexture, material.EmissiveTexture, material.SpecularColorTexture,
                material.TransmissionTexture, material.ClearcoatTexture, material.ClearcoatRoughnessTexture,
                material.ClearcoatNormalTexture
            ];
            foreach (var binding in roles)
            {
                if (binding is { } value)
                {
                    bindings.Add(value);
                }
            }
        }

        var samplers = new HashSet<int>();
        foreach (var binding in bindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (floatImages.Contains(binding.ImageIndex))
            {
                samplers.Add(binding.SamplerIndex);
            }
        }

        var affected = new HashSet<int>();
        var eligible = new HashSet<int>();
        var bindingCount = 0;
        foreach (var binding in bindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (floatImages.Contains(binding.ImageIndex))
            {
                continue;
            }

            if (samplers.Contains(binding.SamplerIndex))
            {
                affected.Add(binding.ImageIndex);
                bindingCount++;
            }
            else
            {
                eligible.Add(binding.ImageIndex);
            }
        }

        var partial = new HashSet<int>(affected);
        partial.IntersectWith(eligible);
        return new PrecisionFallback(samplers, affected, partial, bindingCount);
    }

    /// <summary>Preserves independent texel and mip interpolation while each binding's view limits mip access.</summary>
    /// <param name="source">The exact validated source filter and wrap values.</param>
    /// <returns>A native sampler with no maximum LOD clamp that could suppress its minification filter.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A filter or wrap value is invalid.</exception>
    private static SamplerDescription CreateDeclared(SceneSampler source)
    {
        if (source.Anisotropy is not null)
        {
            return CreateFiltered(source, ResolveMaximumAnisotropy(source, NativeSceneDisplayFiltering.Declared));
        }

        var minLinear = source.MinFilter switch
        {
            SceneTextureFilter.Automatic or SceneTextureFilter.Linear or
                SceneTextureFilter.LinearMipmapNearest or SceneTextureFilter.LinearMipmapLinear => true,
            SceneTextureFilter.Nearest or SceneTextureFilter.NearestMipmapNearest or
                SceneTextureFilter.NearestMipmapLinear => false,
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        var magLinear = source.MagFilter switch
        {
            SceneTextureFilter.Automatic or SceneTextureFilter.Linear => true,
            SceneTextureFilter.Nearest => false,
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        var mipLinear =
            source.MinFilter is SceneTextureFilter.NearestMipmapLinear or SceneTextureFilter.LinearMipmapLinear;
        var filter = (minLinear, magLinear, mipLinear) switch
        {
            (false, false, false) => Filter.MinMagMipPoint,
            (false, false, true) => Filter.MinMagPointMipLinear,
            (false, true, false) => Filter.MinPointMagLinearMipPoint,
            (false, true, true) => Filter.MinPointMagMipLinear,
            (true, false, false) => Filter.MinLinearMagMipPoint,
            (true, false, true) => Filter.MinLinearMagPointMipLinear,
            (true, true, false) => Filter.MinMagLinearMipPoint,
            (true, true, true) => Filter.MinMagMipLinear
        };
        return new SamplerDescription
        {
            Filter = filter, AddressU = AddressMode(source.WrapU), AddressV = AddressMode(source.WrapV),
            AddressW = TextureAddressMode.Clamp, MipLODBias = 0, MaxAnisotropy = 1,
            ComparisonFunction = ComparisonFunction.Never, MinLOD = 0, MaxLOD = float.MaxValue
        };
    }

    /// <summary>Rejects an undefined minification filter, as the declared mapping does.</summary>
    /// <param name="filter">The declared minification filter.</param>
    /// <param name="name">The caller's parameter name.</param>
    /// <exception cref="ArgumentOutOfRangeException">The filter is undefined.</exception>
    private static void RequireMinification(SceneTextureFilter filter, string name)
    {
        if (!Enum.IsDefined(filter))
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }

    /// <summary>Preserves each authored texture-coordinate wrap axis independently.</summary>
    /// <param name="wrap">The original U or V wrapping mode.</param>
    /// <returns>The corresponding native addressing mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The wrap mode is undefined.</exception>
    private static TextureAddressMode AddressMode(SceneTextureWrap wrap)
    {
        return wrap switch
        {
            SceneTextureWrap.Repeat => TextureAddressMode.Wrap,
            SceneTextureWrap.ClampToEdge => TextureAddressMode.Clamp,
            SceneTextureWrap.MirroredRepeat => TextureAddressMode.Mirror,
            _ => throw new ArgumentOutOfRangeException(nameof(wrap))
        };
    }

    /// <summary>Classifies images by the alpha modes of the drawn materials that bind them as base color.</summary>
    /// <param name="document">The document.</param>
    /// <param name="drawn">The drawn primitives.</param>
    /// <param name="images">The images to classify.</param>
    /// <param name="cancellationToken">Checked while enumerating tracks, primitives and materials.</param>
    /// <returns>Each classified image's use; an image with no base-color use is absent (plain).</returns>
    internal static Dictionary<int, DisplayUse> ClassifyColor(ModelDocument document,
        (int MeshIndex, int PrimitiveIndex)[] drawn, HashSet<int> images, CancellationToken cancellationToken)
    {
        var animatedAlpha = new HashSet<int>();
        for (var animationIndex = 0; animationIndex < document.Animations.Count; animationIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tracks = document.Animations[animationIndex].PropertyTracks;
            for (var trackIndex = 0; trackIndex < tracks.Count; trackIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = tracks[trackIndex].Target;
                if (target.Kind == ScenePropertyKind.MaterialAlpha)
                {
                    animatedAlpha.Add(target.Index);
                }
            }
        }

        var materials = new SortedSet<int>();
        var unsafeVertexAlpha = new HashSet<int>();
        var visited = new HashSet<(int MeshIndex, int PrimitiveIndex)>();
        foreach (var (meshIndex, primitiveIndex) in drawn)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!visited.Add((meshIndex, primitiveIndex)))
            {
                continue;
            }

            var primitive = document.Meshes[meshIndex].Primitives[primitiveIndex];
            if (primitive.MaterialIndex is { } materialIndex)
            {
                materials.Add(materialIndex);
                var material = document.Materials[materialIndex];
                if (unsafeVertexAlpha.Contains(materialIndex) || material.Texture is not { } binding ||
                    !images.Contains(binding.ImageIndex) || material.AlphaMode == SceneAlphaMode.Opaque)
                {
                    continue;
                }

                for (var vertexIndex = 0; vertexIndex < primitive.Vertices.Count; vertexIndex++)
                {
                    if ((vertexIndex & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    var alpha = primitive.Vertices[vertexIndex].Color.W;
                    // Mask coverage assumes exactly unit vertex alpha; nearby values are unsafe too.
                    var supported = material.AlphaMode == SceneAlphaMode.Mask
                        ? alpha.Equals(1f)
                        : alpha is >= 0 and <= 1;
                    if (float.IsFinite(alpha) && supported)
                    {
                        continue;
                    }

                    unsafeVertexAlpha.Add(materialIndex);
                    break;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        var facts = new Dictionary<int, UseFacts>();
        // Ascending material order: an image tested at several cutoffs keeps the first material's.
        foreach (var materialIndex in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[materialIndex];
            if (material.Texture is { } baseColor && images.Contains(baseColor.ImageIndex))
            {
                Facts(facts, baseColor.ImageIndex).AddBaseColor(material, animatedAlpha.Contains(materialIndex),
                    unsafeVertexAlpha.Contains(materialIndex));
            }

            // Emission and specular color show every texel's color whatever its alpha.
            if (material.EmissiveTexture is { } emissive && images.Contains(emissive.ImageIndex))
            {
                Facts(facts, emissive.ImageIndex).AddOtherColor();
            }

            if (material.SpecularColorTexture is { } specular && images.Contains(specular.ImageIndex))
            {
                Facts(facts, specular.ImageIndex).AddOtherColor();
            }
        }

        return facts.ToDictionary(static pair => pair.Key, static pair => pair.Value.Decide());
    }

    /// <summary>Gets or adds an image's use facts.</summary>
    /// <param name="facts">The facts so far.</param>
    /// <param name="imageIndex">The image.</param>
    /// <returns>Its facts.</returns>
    private static UseFacts Facts(Dictionary<int, UseFacts> facts, int imageIndex)
    {
        if (!facts.TryGetValue(imageIndex, out var known))
        {
            known = new UseFacts();
            facts.Add(imageIndex, known);
        }

        return known;
    }

    /// <summary>Snapshots physical sampler descriptions and tables while retaining every logical source alias.</summary>
    /// <remarks>
    ///     The same plan supplies the preflight count and native writes. Equality includes the complete effective native
    ///     description, after each source's independent filtering admission; source indices and material slot order never
    ///     change.
    /// </remarks>
    internal sealed class DescriptorPlan
    {
        /// <summary>Publishes read-only views of the completed descriptor graph and computes its physical slot count.</summary>
        /// <param name="descriptions">Unique native descriptions in first-use order, retained without copying.</param>
        /// <param name="tables">Completed material tables whose entries address the description list.</param>
        /// <param name="display">Source sampler identities mapped to their admitted display descriptions.</param>
        /// <param name="components">Source sampler identities mapped to their admitted component descriptions.</param>
        /// <param name="materials">Material identities mapped to physical table ordinals.</param>
        /// <exception cref="OverflowException">Individual descriptions and material table slots exceed the integer domain.</exception>
        /// <remarks>
        ///     Create owns these collections and stops mutating them before publication. Read-only wrappers do not copy
        ///     or freeze their backing collections; construction allocates no native descriptors and performs no I/O.
        /// </remarks>
        private DescriptorPlan(List<SamplerDescription> descriptions, List<IReadOnlyList<int>> tables,
            Dictionary<int, int> display, Dictionary<int, int> components, Dictionary<int, int> materials)
        {
            Descriptions = descriptions.AsReadOnly();
            Tables = tables.AsReadOnly();
            Display = new ReadOnlyDictionary<int, int>(display);
            Components = new ReadOnlyDictionary<int, int>(components);
            Materials = new ReadOnlyDictionary<int, int>(materials);
            DescriptorCount = checked(descriptions.Count + tables.Count * NativeSceneMaterialLayout.SamplerCount);
        }

        /// <summary>Gets each unique complete native description in first-use order.</summary>
        internal IReadOnlyList<SamplerDescription> Descriptions { get; }

        /// <summary>Gets each unique eleven-slot table of description ordinals in shader role order.</summary>
        internal IReadOnlyList<IReadOnlyList<int>> Tables { get; }

        /// <summary>Gets logical source indices mapped to their effective display description.</summary>
        internal IReadOnlyDictionary<int, int> Display { get; }

        /// <summary>Gets logical source indices mapped to their separately admitted component description.</summary>
        internal IReadOnlyDictionary<int, int> Components { get; }

        /// <summary>Gets logical material indices mapped to the corresponding physical table ordinal.</summary>
        internal IReadOnlyDictionary<int, int> Materials { get; }

        /// <summary>Gets the exact count of individual descriptors plus contiguous material table slots.</summary>
        internal int DescriptorCount { get; }

        /// <summary>Interns effective descriptions and ordered tables without merging source identities.</summary>
        /// <param name="samplers">Unique source indices with their already admitted display and component descriptions.</param>
        /// <param name="materials">Unique material indices with exactly eleven logical sampler indices in shader role order.</param>
        /// <param name="cancellationToken">Checked while processing each source and material.</param>
        /// <returns>A self-contained plan used unchanged for preflight and allocation.</returns>
        /// <exception cref="ArgumentNullException">An input enumeration is null.</exception>
        /// <exception cref="ArgumentException">A material table has the wrong slot count or an identity is repeated.</exception>
        /// <exception cref="KeyNotFoundException">A material references an unprepared source sampler.</exception>
        /// <exception cref="OverflowException">The complete descriptor count exceeds the integer domain.</exception>
        /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
        internal static DescriptorPlan Create(
            IEnumerable<(int Index, SamplerDescription Display, SamplerDescription Component)> samplers,
            IEnumerable<(int Index, IReadOnlyList<int> Samplers)> materials, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(samplers);
            ArgumentNullException.ThrowIfNull(materials);
            cancellationToken.ThrowIfCancellationRequested();
            var descriptions = new List<SamplerDescription>();
            var identities = new Dictionary<SamplerDescription, int>();
            var display = new Dictionary<int, int>();
            var components = new Dictionary<int, int>();
            foreach (var sampler in samplers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                display.Add(sampler.Index, Intern(sampler.Display));
                components.Add(sampler.Index, Intern(sampler.Component));
            }

            var tables = new List<IReadOnlyList<int>>();
            var tableIdentities = new Dictionary<(int, int, int, int, int, int, int, int, int, int, int), int>();
            var materialTables = new Dictionary<int, int>();
            foreach (var material in materials)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (material.Samplers.Count != NativeSceneMaterialLayout.SamplerCount)
                {
                    throw new ArgumentException("A material sampler table must contain all eleven roles.",
                        nameof(materials));
                }

                var slots = new int[NativeSceneMaterialLayout.SamplerCount];
                for (var role = 0; role < slots.Length; role++)
                {
                    slots[role] = display[material.Samplers[role]];
                }

                var key = (slots[0], slots[1], slots[2], slots[3], slots[4], slots[5], slots[6], slots[7],
                    slots[8], slots[9], slots[10]);
                if (!tableIdentities.TryGetValue(key, out var table))
                {
                    table = tables.Count;
                    tableIdentities.Add(key, table);
                    tables.Add(Array.AsReadOnly(slots));
                }

                materialTables.Add(material.Index, table);
            }

            return new DescriptorPlan(descriptions, tables, display, components, materialTables);

            // <summary>Reuses an equal complete native description or appends its first-use ordinal.</summary>
            // <param name="description">The already admitted effective sampler description.</param>
            // <returns>The ordinal used by both source aliases and physical material tables.</returns>
            // <remarks>
            //     Equality covers the description value rather than the source identity. Only preparation-local
            //     collections change; the enclosing source loop checks cancellation before each call.
            // </remarks>
            int Intern(SamplerDescription description)
            {
                if (identities.TryGetValue(description, out var ordinal))
                {
                    return ordinal;
                }

                ordinal = descriptions.Count;
                identities.Add(description, ordinal);
                descriptions.Add(description);
                return ordinal;
            }
        }
    }

    /// <summary>Immutable-by-convention preparation facts; sets remain private to the prepared graph.</summary>
    /// <param name="Samplers">Every identity used by a high-precision image.</param>
    /// <param name="Images">RGBA8 images having at least one binding through those samplers.</param>
    /// <param name="PartialImages">Affected RGBA8 images also used through independent eligible samplers.</param>
    /// <param name="BindingCount">Affected RGBA8 material-role bindings, counting each drawn material once.</param>
    internal sealed record PrecisionFallback(
        IReadOnlySet<int> Samplers,
        IReadOnlySet<int> Images,
        IReadOnlySet<int> PartialImages,
        int BindingCount)
    {
        /// <summary>Gets the empty fallback used by declared preparation.</summary>
        internal static PrecisionFallback None { get; } =
            new(new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), 0);
    }

    /// <summary>How a display chain filters an image's color and alpha.</summary>
    internal enum DisplayAlpha
    {
        /// <summary>Plain area filtering: opaque images, data maps and images whose uses disagree.</summary>
        Plain,

        /// <summary>Alpha-weighted color and plain alpha: images only blended, added or subtracted.</summary>
        Weighted,

        /// <summary>Alpha-weighted color and coverage-preserving alpha: images only alpha tested.</summary>
        Coverage
    }

    /// <summary>How an image's drawn uses show its alpha, and so how its display chain filters it.</summary>
    /// <param name="Alpha">The filtering class.</param>
    /// <param name="ShownAlpha">The first material's coverage threshold; one for blending.</param>
    /// <param name="HiddenAlpha">The lowest alpha byte visible to any use, kept separate from the coverage target.</param>
    /// <param name="Mixed">Whether the uses disagree on alpha, so the image falls back to plain filtering.</param>
    /// <param name="MultipleCutoffs">Whether alpha-tested uses test different cutoffs; the first material's is kept.</param>
    internal readonly record struct DisplayUse(
        DisplayAlpha Alpha,
        int ShownAlpha,
        int HiddenAlpha,
        bool Mixed,
        bool MultipleCutoffs);

    /// <summary>What the drawn uses of one image say about its alpha.</summary>
    private sealed class UseFacts
    {
        private bool _animated;
        private bool _blended;
        private int _hiddenAlpha = RgbaDisplayMipChain.NoPassingAlpha;
        private bool _multipleCutoffs;
        private bool _opaque;
        private bool _otherColor;
        private int? _passingAlpha;
        private bool _tested;
        private bool _unsafeAlpha;

        /// <summary>
        ///     Gets the lowest texel alpha byte a material's test passes, with vertex alpha one, exactly as the shader's
        ///     Float32 product compares with the cutoff.
        /// </summary>
        /// <param name="material">An alpha-tested material.</param>
        /// <returns>0 to 255, or <see cref="RgbaDisplayMipChain.NoPassingAlpha" /> when no byte passes.</returns>
        private static int PassingAlpha(SceneMaterial material)
        {
            for (var alpha = 0; alpha <= byte.MaxValue; alpha++)
            {
                if (material.BaseColor.W * (alpha / 255f) >= material.AlphaCutoff)
                {
                    return alpha;
                }
            }

            return RgbaDisplayMipChain.NoPassingAlpha;
        }

        /// <summary>Adds one material that binds the image as base color.</summary>
        /// <param name="material">The material.</param>
        /// <param name="animatedAlpha">Whether an animation drives the material's alpha.</param>
        /// <param name="unsafeVertexAlpha">Whether vertex alpha is nonunit for a mask or outside the unit interval for blending.</param>
        internal void AddBaseColor(SceneMaterial material, bool animatedAlpha, bool unsafeVertexAlpha)
        {
            // Structural input can contain signed/amplified colors; the full pose path later restricts vertex colors.
            // Admitted nonunit mask vertices and signed material factors still invalidate vertex-one coverage.
            _unsafeAlpha |= unsafeVertexAlpha || !float.IsFinite(material.BaseColor.W) ||
                            material.BaseColor.W is < 0 or > 1;
            switch (material.AlphaMode)
            {
                case SceneAlphaMode.Opaque:
                    _opaque = true;
                    break;
                case SceneAlphaMode.Mask:
                    _tested = true;
                    // An animated alpha moves the cutoff, so the texels it hides are not fixed.
                    _animated |= animatedAlpha;
                    var passing = PassingAlpha(material);
                    _multipleCutoffs |= _passingAlpha is { } first && first != passing;
                    _passingAlpha ??= passing;
                    // Coverage keeps the first material's target, but a texel visible to ANY mask use is immutable.
                    _hiddenAlpha = Math.Min(_hiddenAlpha, passing);
                    break;
                case SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive:
                    _blended = true;
                    break;
                default:
                    _otherColor = true;
                    break;
            }
        }

        /// <summary>Adds a use that shows every texel's color whatever its alpha.</summary>
        internal void AddOtherColor()
        {
            _otherColor = true;
        }

        /// <summary>Decides the filtering class.</summary>
        /// <returns>The use.</returns>
        internal DisplayUse Decide()
        {
            var showsAlpha = _tested || _blended;
            if (_otherColor || _animated || _unsafeAlpha || (_opaque && showsAlpha) || (_tested && _blended))
            {
                return new DisplayUse(DisplayAlpha.Plain, 0, 0, showsAlpha, false);
            }

            if (_tested)
            {
                return new DisplayUse(DisplayAlpha.Coverage, _passingAlpha!.Value, _hiddenAlpha, false,
                    _multipleCutoffs);
            }

            return _blended ? new DisplayUse(DisplayAlpha.Weighted, 1, 1, false, false) : default;
        }
    }
}
