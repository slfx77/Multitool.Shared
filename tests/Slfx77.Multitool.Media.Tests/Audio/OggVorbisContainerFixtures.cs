using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Authors small Ogg framing fixtures without using the production parser or checksum implementation.</summary>
internal static class OggVorbisContainerFixtures
{
    /// <summary>Gets the fixed serial used by the independently authored logical stream.</summary>
    internal const uint Serial = 0x12345678;

    /// <summary>Builds the exact thirty-byte identification declaration used by the fixtures.</summary>
    /// <param name="sampleRate">The literal signed sample-rate field.</param>
    /// <param name="channels">The literal channel count.</param>
    /// <param name="blocks">The literal packed small and large block exponents.</param>
    /// <returns>An identification packet with version zero and framing byte one.</returns>
    internal static byte[] Identification(int sampleRate = 24000, byte channels = 2, byte blocks = 0xb8)
    {
        var packet = new byte[30];
        packet[0] = 1;
        "vorbis"u8.CopyTo(packet.AsSpan(1));
        packet[11] = channels;
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(12), sampleRate);
        packet[28] = blocks;
        packet[29] = 1;
        return packet;
    }

    /// <summary>Builds a comment or setup identity with intentionally opaque remaining codec bytes.</summary>
    /// <param name="type">The literal Vorbis packet type.</param>
    /// <param name="length">The complete packet length, at least seven.</param>
    /// <returns>A packet carrying the requested signature and arbitrary remaining bytes.</returns>
    internal static byte[] Header(byte type, int length = 7)
    {
        var packet = new byte[length];
        packet.AsSpan().Fill(0xa6);
        packet[0] = type;
        "vorbis"u8.CopyTo(packet.AsSpan(1));
        return packet;
    }

    /// <summary>Builds a page from complete packets, including the terminating zero lace of exact 255-byte multiples.</summary>
    /// <param name="flags">The stored header-type byte.</param>
    /// <param name="sequence">The stored sequence number.</param>
    /// <param name="granule">The stored granule position.</param>
    /// <param name="packets">Complete packets in their original order.</param>
    /// <returns>An independently checksummed page.</returns>
    internal static byte[] Packets(byte flags, uint sequence, long granule, params byte[][] packets)
    {
        var laces = new List<byte>();
        foreach (var packet in packets)
        {
            var remaining = packet.Length;
            while (remaining >= 255)
            {
                laces.Add(255);
                remaining -= 255;
            }

            laces.Add((byte)remaining);
        }

        return Page(flags, sequence, granule, laces.ToArray(), Join(packets));
    }

    /// <summary>
    ///     Builds one page from explicit lacing and payload so continuation and malformed cases remain independently
    ///     controllable.
    /// </summary>
    /// <param name="flags">The exact header-type byte.</param>
    /// <param name="sequence">The exact page sequence.</param>
    /// <param name="granule">The exact granule position.</param>
    /// <param name="laces">The segment table, without inferred packet boundaries.</param>
    /// <param name="payload">The literal payload, which may deliberately disagree with the laces.</param>
    /// <returns>The independently checksummed page bytes.</returns>
    internal static byte[] Page(byte flags, uint sequence, long granule, byte[] laces, byte[] payload)
    {
        var result = new byte[27 + laces.Length + payload.Length];
        "OggS"u8.CopyTo(result);
        result[5] = flags;
        BinaryPrimitives.WriteInt64LittleEndian(result.AsSpan(6), granule);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(14), Serial);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(18), sequence);
        result[26] = checked((byte)laces.Length);
        laces.CopyTo(result, 27);
        payload.CopyTo(result, 27 + laces.Length);
        Seal(result);
        return result;
    }

    /// <summary>Gets three fresh pages declaring 24 kHz stereo and exactly 48,000 sample frames.</summary>
    /// <returns>Identification, opaque comment/setup identities and one opaque audio packet.</returns>
    internal static byte[][] ValidPages()
    {
        return
        [
            Packets(2, 0, 0, Identification()),
            Packets(0, 1, 0, Header(3), Header(5)),
            Packets(4, 2, 48000, [0x11])
        ];
    }

    /// <summary>Concatenates fixture pages or packet fragments without invoking container parsing.</summary>
    /// <param name="parts">Ordered byte sequences.</param>
    /// <returns>One owned fixture containing their exact concatenation.</returns>
    internal static byte[] Join(params byte[][] parts)
    {
        var bytes = new byte[parts.Sum(static part => part.Length)];
        var offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(bytes, offset);
            offset += part.Length;
        }

        return bytes;
    }

    /// <summary>Updates only a page's checksum after a deliberate field mutation.</summary>
    /// <param name="page">The independently authored mutable fixture.</param>
    internal static void Seal(byte[] page)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(22), ReferenceChecksum(page));
    }

    /// <summary>
    ///     Divides the message polynomial with four appended zero bytes, independently of the production byte-table or
    ///     CRC recurrence.
    /// </summary>
    /// <param name="message">The message; the four Ogg checksum positions contribute zero coefficients.</param>
    /// <returns>
    ///     The remainder for polynomial x^32 + x^26 + x^23 + x^22 + x^16 + x^12 + x^11 + x^10 + x^8 + x^7 + x^5 + x^4 +
    ///     x^2 + x + 1.
    /// </returns>
    internal static uint ReferenceChecksum(ReadOnlySpan<byte> message)
    {
        ulong remainder = 0;
        const ulong polynomial = 0x104c11db7;
        for (var index = 0; index < message.Length + 4; index++)
        {
            var value = index >= message.Length || index is >= 22 and <= 25 ? 0 : message[index];
            remainder = (remainder << 8) | (uint)value;
            for (var degree = 39; degree >= 32; degree--)
            {
                if ((remainder & (1UL << degree)) != 0)
                {
                    remainder ^= polynomial << (degree - 32);
                }
            }
        }

        return (uint)remainder;
    }

    /// <summary>Constructs one violated framing or Vorbis identity rule while keeping unrelated page checksums valid.</summary>
    /// <param name="kind">The named admission boundary to violate.</param>
    /// <returns>The deliberately malformed complete or truncated carrier.</returns>
    internal static byte[] Malformed(string kind)
    {
        var pages = ValidPages();
        switch (kind)
        {
            case "magic": pages[0][0] = 0; break;
            case "version": pages[0][4] = 1; break;
            case "reserved-flags": pages[0][5] = 10; break;
            case "missing-bos": pages[0][5] = 0; break;
            case "repeated-bos": pages[1][5] = 2; break;
            case "initial-continuation": pages[0][5] = 3; break;
            case "unexpected-continuation": pages[1][5] = 1; break;
            case "serial": BinaryPrimitives.WriteUInt32LittleEndian(pages[1].AsSpan(14), Serial + 1); break;
            case "initial-sequence": BinaryPrimitives.WriteUInt32LittleEndian(pages[0].AsSpan(18), 1); break;
            case "sequence-gap": BinaryPrimitives.WriteUInt32LittleEndian(pages[1].AsSpan(18), 3); break;
            case "sequence-repeat": BinaryPrimitives.WriteUInt32LittleEndian(pages[2].AsSpan(18), 1); break;
            case "crc":
                pages[2][^1] ^= 1;
                return Join(pages);
            case "missing-eos": pages[2][5] = 0; break;
            case "premature-eos": pages[0][5] = 6; break;
            case "chained": return Join(Join(pages), Join(ValidPages()));
            case "trailing": return Join(Join(pages), [0xff]);
            case "truncated-header": return Join(pages)[..70];
            case "truncated-lacing": return Join(pages)[..86];
            case "truncated-payload": return Join(pages)[..^1];
            case "negative-granule": BinaryPrimitives.WriteInt64LittleEndian(pages[1].AsSpan(6), -2); break;
            case "decreasing-granule":
                BinaryPrimitives.WriteInt64LittleEndian(pages[1].AsSpan(6), 48001);
                break;
            case "eos-unknown-granule": BinaryPrimitives.WriteInt64LittleEndian(pages[2].AsSpan(6), -1); break;
            case "zero-final-granule": BinaryPrimitives.WriteInt64LittleEndian(pages[2].AsSpan(6), 0); break;
            case "only-three-packets":
                return Join(pages[0], Packets(4, 1, 48000, Header(3), Header(5)));
            case "unfinished-eos":
                return Join(pages[0], pages[1], Page(4, 2, 48000, [255], new byte[255]));
            case "missing-continuation":
                return Join(pages[0], Page(0, 1, -1, [255], Header(3, 255)),
                    Packets(4, 2, 48000, [0xa6], Header(5), [0x11]));
            case "continued-identification":
                return Join(Page(2, 0, -1, [255], Join(Identification(), new byte[225])),
                    Packets(5, 1, 48000, [0], Header(3), Header(5), [0x11]));
            case "identification-type": pages[0][28] = 3; break;
            case "identification-signature": pages[0][29] ^= 1; break;
            case "identification-short":
                return Join(Packets(2, 0, 0, Identification()[..29]), pages[1], pages[2]);
            case "identification-long":
                return Join(Packets(2, 0, 0, Join(Identification(), [0])), pages[1], pages[2]);
            case "identification-version": pages[0][35] = 1; break;
            case "identification-framing": pages[0][57] = 0; break;
            case "comment-type": pages[1][29] = 5; break;
            case "comment-signature": pages[1][30] ^= 1; break;
            case "comment-short": return Join(pages[0], Packets(0, 1, 0, Header(3)[..6], Header(5)), pages[2]);
            case "setup-type": pages[1][36] = 3; break;
            case "setup-signature": pages[1][37] ^= 1; break;
            case "setup-short": return Join(pages[0], Packets(0, 1, 0, Header(3), Header(5)[..6]), pages[2]);
            default: throw new ArgumentException("Unknown malformed Ogg fixture.", nameof(kind));
        }

        foreach (var page in pages)
        {
            Seal(page);
        }

        return Join(pages);
    }
}
