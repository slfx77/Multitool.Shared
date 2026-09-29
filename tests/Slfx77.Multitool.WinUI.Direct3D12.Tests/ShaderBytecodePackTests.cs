using System.Buffers.Binary;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks donor wire compatibility and compiler-free pack admission against frozen independent bytes.</summary>
public sealed class ShaderBytecodePackTests
{
    private const string FirstKey = "a|main|ps_5_1|";
    private const string SecondKey = "z|main|vs_5_1|";
    private const string Contract = "fxc-fixture-v1";
    private const string FingerprintHex = "d3eff61aa5192cb94c61f1da9c2b523e9cc18830f15085d4b6b583926bfca479";

    // Independently assembled from the donor's v1 wire definition, with SHA-256 calculated outside
    // the production implementation. Each record is LE key length, UTF-8 key, LE DXBC length,
    // payload, then SHA-256(length-prefixed key || length-prefixed payload). This deliberately
    // retains the donor magic and fingerprint domain string after the implementation moves.
    private const string PackHex =
        "424d54445842433101000000" + FingerprintHex + "02000000" +
        "0e000000617c6d61696e7c70735f355f317c0800000044584243000180ff" +
        "7cc0e1c56db989b7974824aa65d451bd2d8224a4bcf9b40ecbf5ad07812bb9ee" +
        "0e0000007a7c6d61696e7c76735f355f317c080000004458424310203040" +
        "20e3d2fd21a546acd0f63540c31565d3beca76fac88a5627e5087210e1e4e0fd";

    /// <summary>Preserves the donor fingerprint while covering source text, resource names, inventory and compiler identity.</summary>
    [Fact]
    public void FingerprintMatchesFrozenDonorIdentityAndTracksEveryInput()
    {
        KeyValuePair<string, string>[] sources =
        [
            new("z.hlsli", "#define VALUE 1"),
            new("a.hlsl", "float4 main():SV_Target{return 1;}")
        ];
        string[] keys = [SecondKey, FirstKey];
        var expected = Convert.FromHexString(FingerprintHex);
        Assert.Equal(expected, ShaderBytecodePack.ComputeFingerprint(sources, keys, Contract));
        Assert.Equal(expected, ShaderBytecodePack.ComputeFingerprint(sources.Reverse(), keys.Reverse(), Contract));
        Assert.False(expected.SequenceEqual(ShaderBytecodePack.ComputeFingerprint(
            [sources[0], new(sources[1].Key, sources[1].Value + "\n")], keys, Contract)));
        Assert.False(expected.SequenceEqual(ShaderBytecodePack.ComputeFingerprint(
            [new("renamed.hlsli", sources[0].Value), sources[1]], keys, Contract)));
        Assert.False(expected.SequenceEqual(ShaderBytecodePack.ComputeFingerprint(sources, [FirstKey], Contract)));
        Assert.False(expected.SequenceEqual(ShaderBytecodePack.ComputeFingerprint(sources, keys, Contract + "-changed")));
    }

    /// <summary>Reads frozen donor records and owns their payloads independently of the caller's borrowed input.</summary>
    /// <param name="forwardOnly">Whether seek, length and position are unavailable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenDonorPackReadsWithoutOwningInput(bool forwardOnly)
    {
        var bytes = Convert.FromHexString(PackHex);
        using MemoryStream input = forwardOnly ? new ForwardOnlyStream(bytes) : new MemoryStream(bytes);
        var fingerprint = Convert.FromHexString(FingerprintHex);
        var pack = ShaderBytecodePack.Read(input, fingerprint, [SecondKey, FirstKey]);
        Assert.True(input.CanRead);
        Assert.Equal(2, pack.Count);
        Assert.True(pack.TryGetBytecode(FirstKey, out var first));
        Assert.Equal(new byte[] { 68, 88, 66, 67, 0, 1, 128, 255 }, first.ToArray());
        Assert.True(pack.TryGetBytecode(SecondKey, out var second));
        Assert.Equal(new byte[] { 68, 88, 66, 67, 16, 32, 48, 64 }, second.ToArray());
        Assert.False(pack.TryGetBytecode("A|main|ps_5_1|", out _));
        Assert.False(pack.TryGetBytecode("absent", out _));
        Array.Fill(bytes, (byte)0);
        Array.Fill(fingerprint, (byte)0);
        Assert.Equal(new byte[] { 68, 88, 66, 67, 0, 1, 128, 255 }, first.ToArray());
        input.Dispose();
        Assert.True(pack.TryGetBytecode(SecondKey, out var retained));
        Assert.Equal(second.ToArray(), retained.ToArray());
    }

    /// <summary>Writes the exact frozen donor bytes regardless of insertion order or output seek support.</summary>
    /// <param name="forwardOnly">Whether the borrowed output forbids seeking and position access.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WriterMatchesFrozenWireAndLeavesOutputOpen(bool forwardOnly)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [SecondKey] = [68, 88, 66, 67, 16, 32, 48, 64],
            [FirstKey] = [68, 88, 66, 67, 0, 1, 128, 255]
        };
        using MemoryStream output = forwardOnly ? new ForwardOnlyStream() : new MemoryStream();
        ShaderBytecodePack.Write(output, Convert.FromHexString(FingerprintHex), entries);
        Assert.True(output.CanWrite);
        Assert.Equal(Convert.FromHexString(PackHex), output.ToArray());
        output.WriteByte(0xAA);
        Assert.Equal(173, output.ToArray().Length);
    }

    /// <summary>Rejects every truncated prefix, including short reads inside keys, payloads and digests, without taking the stream.</summary>
    [Fact]
    public void EveryTruncatedPrefixFailsClosedOnForwardOnlyInput()
    {
        var bytes = Convert.FromHexString(PackHex);
        for (var length = 0; length < bytes.Length; length++)
        {
            using var input = new ForwardOnlyStream(bytes[..length]);
            Assert.Throws<InvalidDataException>(() => ShaderBytecodePack.Read(input,
                Convert.FromHexString(FingerprintHex), [FirstKey, SecondKey]));
            Assert.True(input.CanRead);
        }
    }

    /// <summary>Rejects corruption in each independent admission boundary before publishing any bytecode.</summary>
    /// <param name="field">The malformed field or record-order condition.</param>
    [Theory]
    [InlineData("magic")]
    [InlineData("version")]
    [InlineData("fingerprint")]
    [InlineData("count")]
    [InlineData("key-length")]
    [InlineData("utf8")]
    [InlineData("bytecode-length")]
    [InlineData("dxbc")]
    [InlineData("payload")]
    [InlineData("digest")]
    [InlineData("order")]
    [InlineData("duplicate")]
    [InlineData("trailing")]
    public void CorruptPackFailsClosed(string field)
    {
        var bytes = Convert.FromHexString(PackHex);
        switch (field)
        {
            case "magic": bytes[0] ^= 1; break;
            case "version": bytes[8] = 2; break;
            case "fingerprint": bytes[12] ^= 1; break;
            case "count": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(44), 4097); break;
            case "key-length": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(48), 16 * 1024 + 1); break;
            case "utf8": bytes[52] = 0xFF; break;
            case "bytecode-length": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(66), 64 * 1024 * 1024 + 1); break;
            case "dxbc": bytes[70] ^= 1; break;
            case "payload": bytes[74] ^= 1; break;
            case "digest": bytes[78] ^= 1; break;
            case "order": bytes = [.. bytes[..48], .. bytes[110..], .. bytes[48..110]]; break;
            case "duplicate": bytes = [.. bytes[..110], .. bytes[48..110]]; break;
            case "trailing": bytes = [.. bytes, 0]; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
        using var input = new ForwardOnlyStream(bytes);
        Assert.Throws<InvalidDataException>(() => ShaderBytecodePack.Read(input,
            Convert.FromHexString(FingerprintHex), [FirstKey, SecondKey]));
        Assert.True(input.CanRead);
    }

    /// <summary>Requires the exact expected inventory and fingerprint rather than accepting a valid but unrelated pack.</summary>
    [Fact]
    public void InventoryAndExpectedFingerprintMustMatchExactly()
    {
        foreach (var keys in new string[][] { [FirstKey], [FirstKey, "other|main|vs_5_1|"], [FirstKey, SecondKey, "extra"] })
        {
            using var input = new MemoryStream(Convert.FromHexString(PackHex));
            Assert.Throws<InvalidDataException>(() => ShaderBytecodePack.Read(input,
                Convert.FromHexString(FingerprintHex), keys));
            Assert.True(input.CanRead);
        }
        using var duplicate = new MemoryStream(Convert.FromHexString(PackHex));
        Assert.Throws<ArgumentException>(() => ShaderBytecodePack.Read(duplicate,
            Convert.FromHexString(FingerprintHex), [FirstKey, FirstKey]));
        using var stale = new MemoryStream(Convert.FromHexString(PackHex));
        Assert.Throws<InvalidDataException>(() => ShaderBytecodePack.Read(stale, new byte[32], [FirstKey, SecondKey]));
        Assert.True(stale.CanRead);
    }

    /// <summary>Rejects invalid caller fingerprints and non-DXBC payloads without closing the caller's output.</summary>
    [Fact]
    public void InvalidWriteInputsRemainCallerOwned()
    {
        using var output = new ForwardOnlyStream();
        Assert.Throws<ArgumentException>(() => ShaderBytecodePack.Write(output, new byte[31],
            new Dictionary<string, byte[]>()));
        Assert.Empty(output.ToArray());
        Assert.Throws<InvalidDataException>(() => ShaderBytecodePack.Write(output,
            Convert.FromHexString(FingerprintHex), new Dictionary<string, byte[]> { [FirstKey] = [0, 1, 2, 3] }));
        Assert.True(output.CanWrite);
    }

    /// <summary>Supplies bounded memory while forbidding seek-dependent admission and limiting each read to three bytes.</summary>
    private sealed class ForwardOnlyStream : MemoryStream
    {
        /// <summary>Creates an empty caller-owned forward-only output.</summary>
        internal ForwardOnlyStream() { }

        /// <summary>Borrows the supplied fixture bytes without permitting seeking or length inspection.</summary>
        /// <param name="bytes">The independently owned fixture buffer.</param>
        internal ForwardOnlyStream(byte[] bytes) : base(bytes) { }

        /// <summary>Reports that all position-dependent operations are unavailable.</summary>
        public override bool CanSeek => false;

        /// <summary>Rejects length queries, as a nonseekable transport would.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects both reading and setting the stream position.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Rejects seeking without modifying the borrowed buffer.</summary>
        /// <param name="offset">The unsupported requested offset.</param><param name="loc">The unsupported origin.</param>
        /// <returns>No result; seeking always throws.</returns>
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();

        /// <summary>Returns at most three bytes to exercise complete-read handling without an artificial EOF.</summary>
        /// <param name="buffer">The destination array.</param><param name="offset">Its first writable index.</param>
        /// <param name="count">The requested maximum bytes.</param><returns>The actual short read, or zero at EOF.</returns>
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 3));

        /// <summary>Returns a bounded short span read under the same forward-only behavior.</summary>
        /// <param name="buffer">The writable destination.</param><returns>The actual bytes copied, or zero at EOF.</returns>
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 3)]);
    }
}
