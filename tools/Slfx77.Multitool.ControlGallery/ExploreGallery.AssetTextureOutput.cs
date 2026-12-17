// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The reviewed BSA pack contains the original DDX and its converted DDS. BA2 members carry the DDS directly.
    private static int AssetMipCount(ArchiveAssets archive, BethesdaMember member)
    {
        if (member.Texture != null) return member.Texture.Mips;
        if (member.DdsLength < 128) return 1;
        int levels = BinaryPrimitives.ReadInt32LittleEndian(archive.Data.AsSpan(member.DdsStart + 28));
        return levels is > 1 and <= 32 ? levels : 1;
    }

    private static ReadOnlyMemory<byte> AssetTextureBytes(BethesdaMember member, byte[] data, AssetWrite item,
        CancellationToken token)
    {
        var dds = member.ReadTexture(data);
        bool png = item.Format == "PNG";
        if (!png && !item.Atlas && item.Level == null) return dds;

        using var input = new MemoryStream(dds, writable: false);
        if (!item.Atlas && png)
            return PngExporter.Encode(DdsImageDecoder.DecodeLevel(input, item.Level ?? 0, cancellationToken: token), token);
        var levels = DdsImageDecoder.InspectMipChain(input, token).Levels;
        if (!item.Atlas)
        {
            // Preserve encoded BC blocks, channel masks and the optional DX10 header on a single-level copy.
            var level = levels[item.Level!.Value];
            int header = checked((int)levels[0].EncodedOffset);
            int length = checked((int)level.EncodedLength);
            byte[] bytes = new byte[checked(header + length)];
            dds.AsSpan(0, header).CopyTo(bytes);
            dds.AsSpan(checked((int)level.EncodedOffset), length).CopyTo(bytes.AsSpan(header));
            uint Read(int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));
            void Set(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
            uint flags = Read(8) & ~0x20000u;
            Set(8, flags);
            Set(12, (uint)level.Height);
            Set(16, (uint)level.Width);
            Set(20, (flags & 0x80000) != 0 ? (uint)length : (flags & 8) != 0 ? checked((uint)level.RowPitch) : 0);
            Set(28, 1);
            Set(108, Read(108) & ~0x400008u);
            return bytes;
        }

        if (levels.Count < 2) throw new InvalidDataException("This texture has no lower mip levels.");
        // Match the app's linear DDS atlas. Put the original on the left and stack smaller levels on the right.
        int width = checked(levels[0].Width + levels[1].Width);
        int height = Math.Max(levels[0].Height, levels.Skip(1).Sum(level => level.Height));
        int offset = png ? 0 : 128;
        var atlas = new byte[checked(offset + width * height * 4)];
        int y = 0;
        foreach (var level in levels)
        {
            token.ThrowIfCancellationRequested();
            var image = DdsImageDecoder.DecodeLevel(input, level.Level, cancellationToken: token);
            int x = level.Level == 0 ? 0 : levels[0].Width;
            for (int row = 0; row < image.Height; row++)
                image.Pixels.Span.Slice(row * image.Width * 4, image.Width * 4)
                    .CopyTo(atlas.AsSpan(offset + ((y + row) * width + x) * 4));
            if (level.Level != 0) y += image.Height;
        }
        if (png) return PngExporter.Encode(new DecodedImage(width, height, atlas), token);

        // The atlas combines decoded levels, so describe its straight-alpha RGBA8 surface explicitly.
        using var headerStream = new MemoryStream(atlas, writable: true);
        using var writer = new BinaryWriter(headerStream);
        writer.Write("DDS "u8);
        writer.Write(124);
        writer.Write(0x100F);
        writer.Write(height);
        writer.Write(width);
        writer.Write(width * 4);
        headerStream.Position = 76;
        foreach (uint field in new uint[] { 32, 0x41, 0, 32, 0xff, 0xff00, 0xff0000, 0xff000000, 0x1000 })
            writer.Write(field);
        return atlas;
    }
}
