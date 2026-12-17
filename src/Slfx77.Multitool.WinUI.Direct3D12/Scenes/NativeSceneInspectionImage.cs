// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The whole-frame inspection image of one capture: for each pixel, the surface drawn nearest at its centre.</summary>
/// <remarks>
///     <para>
///         Each of the three arrays holds <see cref="Width" /> times <see cref="Height" /> values in rows from the top, so
///         pixel (x, y) is at index y * Width + x. The arrays belong to the caller: a capture creates them for this image
///         alone, and the constructor adopts the arrays it is given without copying them.
///     </para>
///     <para>
///         Each pixel is one sample at the pixel centre, drawn without multisampling, while the color image of the same
///         capture resolves four samples a pixel where the device supports them. At a silhouette the color can therefore
///         mix two surfaces where this image names one. A pixel names the nearest surface whose coverage reaches its
///         centre: an opaque surface, a masked surface where its texel passes the cutoff, or a blended surface where its
///         alpha is above zero (and passes a declared blend cutoff). All draws share one depth buffer and follow the color
///         pass's order, so at equal depth the later draw wins.
///     </para>
///     <para>
///         An <see cref="InstancePlusOne" /> value w names <see cref="Instances" />[w - 1], the pose's draw instance (node,
///         mesh, primitive and skin). A <see cref="TrianglePlusOne" /> value t names that primitive's original triangle
///         t - 1, counted in index order. <see cref="Depth" /> is the projected depth, from zero at the near plane to one at
///         the far plane. Where a material declares a view-depth offset, the depth test uses the offset depth while
///         <see cref="Depth" /> keeps the projected one.
///     </para>
///     <para>
///         Where nothing was drawn, all three values are zero: the clear, letterbox bars, sky, a screen background, a
///         hidden node or a discarded texel. A surface on the near plane also has depth zero, so test
///         <see cref="InstancePlusOne" /> for coverage, not <see cref="Depth" />.
///     </para>
/// </remarks>
public sealed class NativeSceneInspectionImage
{
    /// <summary>The bytes of one pixel in the integer target and its copy: four 32-bit words.</summary>
    internal const int TargetPixelBytes = 16;

    /// <summary>The bytes of one pixel in the three returned arrays.</summary>
    internal const int ResultPixelBytes = 12;

    /// <summary>Adopts complete inspection arrays after checking their lengths and every pixel.</summary>
    /// <param name="width">The positive pixel width.</param>
    /// <param name="height">The positive pixel height.</param>
    /// <param name="instancePlusOne">Width times height instance words, top row first; adopted, not copied.</param>
    /// <param name="trianglePlusOne">Width times height triangle words, top row first; adopted, not copied.</param>
    /// <param name="depth">Width times height projected depths, top row first; adopted, not copied.</param>
    /// <param name="instances">The pose's draw instances that the instance words index; copied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="ArgumentNullException">An array or the instance table is null.</exception>
    /// <exception cref="ArgumentException">
    ///     An array does not hold width times height values, or a pixel is neither cleared (all three values zero) nor a
    ///     drawn surface (both words nonzero, an instance word within the table and a depth from zero to one).
    /// </exception>
    public NativeSceneInspectionImage(int width, int height, uint[] instancePlusOne, uint[] trianglePlusOne,
        float[] depth, IReadOnlyList<ScenePoseInstance> instances)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(instancePlusOne);
        ArgumentNullException.ThrowIfNull(trianglePlusOne);
        ArgumentNullException.ThrowIfNull(depth);
        ArgumentNullException.ThrowIfNull(instances);
        var count = checked((long)width * height);
        if (instancePlusOne.LongLength != count)
        {
            throw new ArgumentException("The instance words must hold width times height values.",
                nameof(instancePlusOne));
        }

        if (trianglePlusOne.LongLength != count)
        {
            throw new ArgumentException("The triangle words must hold width times height values.",
                nameof(trianglePlusOne));
        }

        if (depth.LongLength != count)
        {
            throw new ArgumentException("The depths must hold width times height values.", nameof(depth));
        }

        var table = instances.ToArray();
        for (var index = 0; index < instancePlusOne.Length; index++)
        {
            var instance = instancePlusOne[index];
            var triangle = trianglePlusOne[index];
            var value = depth[index];
            var cleared = instance == 0 && triangle == 0 && BitConverter.SingleToUInt32Bits(value) == 0;
            if (!cleared && (instance == 0 || triangle == 0 || instance > (uint)table.Length ||
                             !float.IsFinite(value) || value is < 0 or > 1))
            {
                throw new ArgumentException(
                    $"Inspection pixel {index} is neither cleared nor a drawn surface of the instance table.",
                    nameof(instancePlusOne));
            }
        }

        Width = width;
        Height = height;
        InstancePlusOne = instancePlusOne;
        TrianglePlusOne = trianglePlusOne;
        Depth = depth;
        Instances = Array.AsReadOnly(table);
    }

    /// <summary>Gets the pixel width, equal to the color image's width.</summary>
    public int Width { get; }

    /// <summary>Gets the pixel height, equal to the color image's height.</summary>
    public int Height { get; }

    /// <summary>Gets each pixel's draw instance word: index into <see cref="Instances" /> plus one, or zero.</summary>
    [SuppressMessage("Performance", "CA1819", Justification =
        "The capture hands the caller one owned array per channel, as the requested shape states; it keeps no other reference.")]
    public uint[] InstancePlusOne { get; }

    /// <summary>Gets each pixel's triangle word: the primitive's original triangle index plus one, or zero.</summary>
    [SuppressMessage("Performance", "CA1819", Justification =
        "The capture hands the caller one owned array per channel, as the requested shape states; it keeps no other reference.")]
    public uint[] TrianglePlusOne { get; }

    /// <summary>Gets each pixel's projected depth, from zero to one; zero where nothing was drawn.</summary>
    [SuppressMessage("Performance", "CA1819", Justification =
        "The capture hands the caller one owned array per channel, as the requested shape states; it keeps no other reference.")]
    public float[] Depth { get; }

    /// <summary>Gets a copy of the pose's draw instance table, which instance words index from one.</summary>
    /// <remarks>Mapping a node to a placement or a layer is the application's: Shared knows only nodes and primitives.</remarks>
    public IReadOnlyList<ScenePoseInstance> Instances { get; }

    /// <summary>Reads the copied rows of a full-size integer inspection target into a new checked image.</summary>
    /// <param name="rows">The mapped copy, holding every row at its pitch.</param>
    /// <param name="offset">The byte offset of the top row within the copy.</param>
    /// <param name="rowPitch">The byte distance between rows, at least 16 bytes a pixel.</param>
    /// <param name="width">The positive pixel width.</param>
    /// <param name="height">The positive pixel height.</param>
    /// <param name="instances">The pose's draw instances that the copied instance words index.</param>
    /// <param name="cancellationToken">Checked before each row.</param>
    /// <returns>A new image owning new arrays; the copy is not retained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension, the offset or the pitch does not fit the copied bytes.</exception>
    /// <exception cref="ArgumentNullException">The instance table is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     A pixel has an incomplete clear, a depth outside zero to one, or an instance word past the table.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; no image is returned.</exception>
    /// <remarks>
    ///     Each pixel holds (instance + 1, triangle + 1, projected depth bits, depth-test bits), as both inspection shaders
    ///     write them. The fourth word is checked like the third and then dropped: it differs only under view-depth
    ///     offsets.
    /// </remarks>
    internal static NativeSceneInspectionImage Decode(ReadOnlySpan<byte> rows, int offset, int rowPitch, int width,
        int height, IReadOnlyList<ScenePoseInstance> instances, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentNullException.ThrowIfNull(instances);
        var rowBytes = checked(width * TargetPixelBytes);
        if (rowPitch < rowBytes || checked(offset + (long)(height - 1) * rowPitch + rowBytes) > rows.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(rowPitch), "The inspection rows do not fit the copied bytes.");
        }

        var count = checked(width * height);
        var instanceWords = new uint[count];
        var triangleWords = new uint[count];
        var depths = new float[count];
        var instanceCount = (uint)instances.Count;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = rows.Slice(offset + y * rowPitch, rowBytes);
            for (var x = 0; x < width; x++)
            {
                var value = row.Slice(x * TargetPixelBytes, TargetPixelBytes);
                var pixel = SceneInspectionPixel.DecodeDepthPair(BinaryPrimitives.ReadUInt32LittleEndian(value),
                    BinaryPrimitives.ReadUInt32LittleEndian(value[4..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(value[8..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(value[12..]));
                if (pixel.InstancePlusOne > instanceCount)
                {
                    throw new InvalidDataException("An inspection pixel names a draw instance past the pose's table.");
                }

                var index = y * width + x;
                instanceWords[index] = pixel.InstancePlusOne;
                triangleWords[index] = pixel.TrianglePlusOne;
                depths[index] = pixel.Depth;
            }
        }

        return new NativeSceneInspectionImage(width, height, instanceWords, triangleWords, depths, instances);
    }
}
