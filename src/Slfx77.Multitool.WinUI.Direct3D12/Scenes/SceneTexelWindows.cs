using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Infers, per image, the texel rectangle the drawn texture coordinates can address, so a display mip chain can
///     replace
///     the texels outside it before filtering.
/// </summary>
/// <remarks>
///     <para>
///         Classic readers already put the engine's window in the coordinates: Redguard terrain and Daggerfall ground
///         use coordinates exactly 1/64 and 63/64 in Float32 for each 64 x 64 record. Conservatively including both
///         endpoints preserves texels 1 through 63: the maximum can lie on an included raster edge and point sampling
///         can address texel 63 there. The window is read from the geometry, so no reader restates it and no document
///         field is added.
///     </para>
///     <para>
///         Per image, every use counts: each drawn primitive whose material binds the image in any of the eleven roles,
///         through that binding's effective coordinate set. Per triangle and axis the coordinate range must lie inside one
///         unit interval [k, k + 1], any k on a repeating axis and k = 0 on a clamped or mirrored one; taken relative to
///         k,
///         it addresses texels floor(min x size) through floor(max x size), clamped to the image. An exact repeating
///         right endpoint also includes wrapped texel zero. The window is the bounding rectangle
///         of every triangle's texels. An image gets no window when any use has a texture transform or an animated
///         texture-layer transform, any triangle's range leaves its unit interval, no drawn triangle uses it, or the
///         rectangle is the whole image. The triangles' coordinate hulls contain every texel the engine can address, so a
///         shown texel is never outside the window, and an image shared by a windowed and a whole use simply gets none.
///     </para>
///     <para>
///         O(triangles of the distinct drawn primitives). Portable: the headless test project links this file.
///     </para>
/// </remarks>
internal static class SceneTexelWindows
{
    /// <summary>The material roles in the renderer's fixed order, base color first.</summary>
    private const int RoleCount = 11;

    /// <summary>The largest coordinate magnitude whose unit interval is resolved; beyond it a use counts as whole.</summary>
    private const double LargestCoordinate = 1L << 40;

    /// <summary>Infers the windows of the requested images.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="drawn">The drawn primitives as (mesh, primitive) pairs; repeats are visited once.</param>
    /// <param name="images">Each requested image index and its base-level size in texels.</param>
    /// <param name="cancellationToken">Checked per primitive and at most every 1024 triangles or property tracks.</param>
    /// <returns>The windows of the images that have one, strictly inside the image; others are absent.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="OperationCanceledException">The inference was canceled.</exception>
    internal static IReadOnlyDictionary<int, Window> Infer(ModelDocument document,
        IEnumerable<(int MeshIndex, int PrimitiveIndex)> drawn,
        IReadOnlyDictionary<int, (int Width, int Height)> images, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(drawn);
        ArgumentNullException.ThrowIfNull(images);
        cancellationToken.ThrowIfCancellationRequested();
        var animated = AnimatedLayerMaterials(document, cancellationToken);
        var bounds = new Dictionary<int, Bounds>();
        var visited = new HashSet<(int, int)>();
        foreach (var (meshIndex, primitiveIndex) in drawn)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = document.Meshes[meshIndex].Primitives[primitiveIndex];
            if (!visited.Add((meshIndex, primitiveIndex)) || primitive.MaterialIndex is not { } materialIndex)
            {
                continue;
            }

            var material = document.Materials[materialIndex];
            for (var role = 0; role < RoleCount; role++)
            {
                if (Binding(material, role) is not { } binding ||
                    !images.TryGetValue(binding.ImageIndex, out var size))
                {
                    continue;
                }

                bounds.TryGetValue(binding.ImageIndex, out var current);
                bounds[binding.ImageIndex] = binding.Transform is not null || animated.Contains(materialIndex)
                    ? current.AsWhole()
                    : Measure(primitive, binding, document.Samplers[binding.SamplerIndex], size, current,
                        cancellationToken);
            }
        }

        var windows = new Dictionary<int, Window>();
        foreach (var (imageIndex, measured) in bounds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (width, height) = images[imageIndex];
            if (measured is { Whole: false, NotEmpty: true } &&
                (measured.Left > 0 || measured.Top > 0 || measured.Right < width - 1 || measured.Bottom < height - 1))
            {
                windows.Add(imageIndex, new Window(measured.Left, measured.Top, measured.Right, measured.Bottom));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return windows;
    }

    /// <summary>Adds one primitive's triangles under one binding to an image's accumulated bounds.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="binding">The binding, without a transform.</param>
    /// <param name="sampler">The binding's sampler, whose wraps decide which unit intervals are admitted.</param>
    /// <param name="size">The image's base-level size.</param>
    /// <param name="bounds">The bounds so far.</param>
    /// <param name="cancellationToken">Checked at most every 1024 triangles.</param>
    /// <returns>The widened bounds, or whole bounds once a triangle leaves its unit interval.</returns>
    private static Bounds Measure(ScenePrimitive primitive, SceneTextureBinding binding, SceneSampler sampler,
        (int Width, int Height) size, Bounds bounds, CancellationToken cancellationToken)
    {
        var set = binding.EffectiveTextureCoordinateSet;
        if (bounds.Whole || set < 0 || set > primitive.AdditionalTextureCoordinates.Count)
        {
            return bounds.AsWhole();
        }

        var coordinates = set == 0 ? null : primitive.AdditionalTextureCoordinates[set - 1].Values;
        var indices = primitive.Indices;
        for (var corner = 0; corner + 2 < indices.Count; corner += 3)
        {
            if (((corner / 3) & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var a = Coordinate(primitive, coordinates, indices[corner]);
            var b = Coordinate(primitive, coordinates, indices[corner + 1]);
            var c = Coordinate(primitive, coordinates, indices[corner + 2]);
            var columns = Texels(Math.Min(a.X, Math.Min(b.X, c.X)), Math.Max(a.X, Math.Max(b.X, c.X)), size.Width,
                sampler.WrapU == SceneTextureWrap.Repeat);
            var rows = Texels(Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.Y, Math.Max(b.Y, c.Y)), size.Height,
                sampler.WrapV == SceneTextureWrap.Repeat);
            if (columns is not { } u || rows is not { } v)
            {
                return bounds.AsWhole();
            }

            bounds = bounds.Include(u.First, v.First, u.Last, v.Last);
        }

        return bounds;
    }

    /// <summary>Gets one corner's coordinates in the binding's set.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="coordinates">The additional set, or null for the vertices' own set.</param>
    /// <param name="vertex">The vertex index.</param>
    /// <returns>The coordinates.</returns>
    private static Vector2 Coordinate(ScenePrimitive primitive, IReadOnlyList<Vector2>? coordinates, int vertex)
    {
        return coordinates?[vertex] ?? primitive.Vertices[vertex].TexCoord;
    }

    /// <summary>Gets the texels one triangle's coordinate range addresses on one axis.</summary>
    /// <param name="minimum">The range's lowest coordinate.</param>
    /// <param name="maximum">The range's highest coordinate.</param>
    /// <param name="size">The axis size in texels.</param>
    /// <param name="repeats">Whether the axis repeats, admitting any unit interval rather than only [0, 1].</param>
    /// <returns>The first and last texel, or null when the range leaves its unit interval or is not finite.</returns>
    private static (int First, int Last)? Texels(float minimum, float maximum, int size, bool repeats)
    {
        if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || Math.Abs((double)minimum) > LargestCoordinate)
        {
            return null;
        }

        var low = (double)minimum;
        var high = (double)maximum;
        var interval = repeats ? (long)Math.Floor(low) : 0;
        if (low < interval || high > interval + 1)
        {
            return null;
        }

        var first = Math.Clamp((int)Math.Floor((low - interval) * size), 0, size - 1);
        // A maximum on an included raster edge addresses its own point-sampled texel.
        var last = Math.Clamp((int)Math.Floor((high - interval) * size), first, size - 1);
        // This exact integer boundary wraps; neighboring representable coordinates must keep their own texels.
        if (repeats && high.Equals(interval + 1))
        {
            // The exact right endpoint wraps to zero. A single rectangle must also cover the intervening texels.
            first = 0;
        }

        return (first, last);
    }

    /// <summary>Lists the materials whose texture-layer transforms an animation drives.</summary>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">Checked per animation and at most every 1024 property tracks.</param>
    /// <returns>The material indices.</returns>
    private static HashSet<int> AnimatedLayerMaterials(ModelDocument document, CancellationToken cancellationToken)
    {
        var materials = new HashSet<int>();
        for (var animationIndex = 0; animationIndex < document.Animations.Count; animationIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tracks = document.Animations[animationIndex].PropertyTracks;
            for (var index = 0; index < tracks.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var target = tracks[index].Target;
                if (target.Kind is ScenePropertyKind.LayerOffsetU or ScenePropertyKind.LayerOffsetV or
                    ScenePropertyKind.LayerScaleU or ScenePropertyKind.LayerScaleV or ScenePropertyKind.LayerRotation)
                {
                    materials.Add(target.Index);
                }
            }
        }

        return materials;
    }

    /// <summary>Selects one binding in the renderer's fixed eleven-role order.</summary>
    /// <param name="material">The material.</param>
    /// <param name="role">
    ///     Base color, normal, occlusion, metallic-roughness, specular, emissive, specular color, transmission,
    ///     clearcoat, clearcoat roughness, then clearcoat normal.
    /// </param>
    /// <returns>The binding, if any.</returns>
    private static SceneTextureBinding? Binding(SceneMaterial material, int role)
    {
        return role switch
        {
            0 => material.Texture, 1 => material.NormalTexture, 2 => material.OcclusionTexture,
            3 => material.MetallicRoughnessTexture, 4 => material.SpecularTexture, 5 => material.EmissiveTexture,
            6 => material.SpecularColorTexture, 7 => material.TransmissionTexture, 8 => material.ClearcoatTexture,
            9 => material.ClearcoatRoughnessTexture, _ => material.ClearcoatNormalTexture
        };
    }

    /// <summary>An inclusive texel rectangle strictly inside its image.</summary>
    /// <param name="Left">The first column.</param>
    /// <param name="Top">The first row.</param>
    /// <param name="Right">The last column.</param>
    /// <param name="Bottom">The last row.</param>
    internal readonly record struct Window(int Left, int Top, int Right, int Bottom);

    /// <summary>One image's accumulated texel bounds; the default has seen no triangle.</summary>
    /// <param name="Left">The first column seen.</param>
    /// <param name="Top">The first row seen.</param>
    /// <param name="Right">The last column seen.</param>
    /// <param name="Bottom">The last row seen.</param>
    /// <param name="Whole">Whether a use addresses the whole image.</param>
    /// <param name="NotEmpty">Whether a triangle has been seen.</param>
    private readonly record struct Bounds(int Left, int Top, int Right, int Bottom, bool Whole, bool NotEmpty)
    {
        /// <summary>Marks the bounds whole.</summary>
        /// <returns>The whole bounds.</returns>
        internal Bounds AsWhole()
        {
            return this with { Whole = true };
        }

        /// <summary>Widens the bounds to include one triangle's texels.</summary>
        /// <param name="left">Its first column.</param>
        /// <param name="top">Its first row.</param>
        /// <param name="right">Its last column.</param>
        /// <param name="bottom">Its last row.</param>
        /// <returns>The widened bounds.</returns>
        internal Bounds Include(int left, int top, int right, int bottom)
        {
            return NotEmpty
                ? this with
                {
                    Left = Math.Min(Left, left), Top = Math.Min(Top, top), Right = Math.Max(Right, right),
                    Bottom = Math.Max(Bottom, bottom)
                }
                : new Bounds(left, top, right, bottom, Whole, true);
        }
    }
}
