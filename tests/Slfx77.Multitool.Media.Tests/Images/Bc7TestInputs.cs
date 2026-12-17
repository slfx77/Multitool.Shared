// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Provides independently packed BC7 blocks and minimal DDS headers without using a codec encoder.</summary>
internal static class Bc7TestInputs
{
    // Mode 6: endpoints RGBA=(0,64,128,192)/(255,191,127,63), p-bits 0/1,
    // anchor index 0 followed by indices 1 through 15 in raster order.
    internal const string Ramp = "40C01FF405FEC01F1132547698BADCFE";

    internal const string RampPixels =
        "004080C0104880B8245280AE345A80A64462809E546A80966874808C787C8084" +
        "87837F7B978B7F73AB957F69BB9D7F61CBA57F59DBAD7F51EFB77F47FFBF7F3F";

    internal const string First = "C04241A1783C28140000000000000000"; // (10,20,30,40)
    internal const string Second = "C04CC6E3198D50280000000000000000"; // (50,60,70,80)
    internal const string Third = "C0564B26BBDD783C0000000000000000"; // (90,100,110,120)
    internal const string Fourth = "C060D0685C2EA1500000000000000000"; // (130,140,150,160)

    /// <summary>Writes a standalone DX10 header with explicit dimensions, mip count and straight alpha.</summary>
    /// <param name="width">The positive base width.</param>
    /// <param name="height">The positive base height.</param>
    /// <param name="mips">The declared number of authored levels.</param>
    /// <param name="format">The DXGI identity, normally 98 or 99.</param>
    /// <returns>The 148-byte header without pixel storage.</returns>
    internal static byte[] Header(int width, int height, uint mips = 1, uint format = 98)
    {
        var header = new byte[148];
        "DDS "u8.CopyTo(header);
        Write(header, 4, 124);
        Write(header, 8, 0x21007);
        Write(header, 12, (uint)height);
        Write(header, 16, (uint)width);
        Write(header, 28, mips);
        Write(header, 76, 32);
        Write(header, 80, 4);
        "DX10"u8.CopyTo(header.AsSpan(84));
        Write(header, 108, 0x1000);
        Write(header, 128, format);
        Write(header, 132, 3);
        Write(header, 140, 1);
        Write(header, 144, 1);
        return header;
    }

    /// <summary>Writes one explicit little-endian field in test-owned DDS storage.</summary>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, 4), value);
    }
}
