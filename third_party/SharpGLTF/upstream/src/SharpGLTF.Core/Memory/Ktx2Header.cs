using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace SharpGLTF.Memory;

[DebuggerDisplay("{PixelWidth}x{PixelHeight}x{PixelDepth}")]
internal readonly struct Ktx2Header
{
    // http://github.khronos.org/KTX-Specification/

    public readonly ulong Header0;
    public readonly uint Header1;

    public readonly uint VkFormat;
    public readonly uint TypeSize;
    public readonly uint PixelWidth;
    public readonly uint PixelHeight;
    public readonly uint PixelDepth;
    public readonly uint LayerCount;
    public readonly uint FaceCount;
    public readonly uint LevelCount;
    public readonly uint SupercompressionScheme;

    public bool IsValidHeader
    {
        get
        {
            if (Header0 != 0xbb30322058544BAb) return false;
            if (Header1 != 0x0A1A0A0D) return false;
            return true;
        }
    }

    public static unsafe bool TryGetHeader(IReadOnlyList<byte> data, out Ktx2Header header)
    {
        if (!(data is byte[] array)) array = data?.ToArray() ?? Array.Empty<byte>();

        if (array.Length < sizeof(Ktx2Header))
        {
            header = default;
            return false;
        }

        header = MemoryMarshal.Cast<byte, Ktx2Header>(array)[0];
        return true;
    }

    public static void Verify(IReadOnlyList<byte> data, string paramName)
    {
        // https://github.com/KhronosGroup/glTF/tree/master/extensions/2.0/Khronos/KHR_texture_basisu#ktx-v2-images-with-basis-universal-supercompression

        Guard.IsTrue(TryGetHeader(data, out var header), paramName);

        // header must be valid
        Guard.IsTrue(header.IsValidHeader, paramName + ".Header");

        // pixelWidth and pixelHeight MUST be multiples of 4.
        Guard.MustBePositiveAndMultipleOf((int)header.PixelWidth, 4, $"{paramName}.{nameof(PixelWidth)}");
        Guard.MustBePositiveAndMultipleOf((int)header.PixelHeight, 4, $"{paramName}.{nameof(PixelHeight)}");

        // For 2D and cubemap textures, pixelDepth must be 0.
        Guard.MustBeEqualTo((int)header.PixelDepth, 0, $"{paramName}.{nameof(PixelDepth)}");

        Guard.MustBeLessThan((int)header.SupercompressionScheme, 3, $"{paramName}.{nameof(SupercompressionScheme)}");

        // TODO: more checks required
    }
}
