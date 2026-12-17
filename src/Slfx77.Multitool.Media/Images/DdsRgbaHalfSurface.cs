using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>A validated borrowed single-surface DDS containing tightly packed little-endian RGBA binary16 words.</summary>
/// <remarks>
///     No pixel is decoded, copied, sanitized or interpreted as UNORM. The caller keeps the original memory alive
///     and unchanged until the final consumer releases this view. This type neither owns nor disposes that memory.
///     Source admission does not qualify Blender, an encoder, transfer functions or material interpretation.
/// </remarks>
public sealed class DdsRgbaHalfSurface
{
    private const uint Dx10 = 0x30315844;
    private const uint PitchFlag = 0x8;
    private const uint MipCountFlag = 0x20000;
    private const uint DepthFlag = 0x800000;
    private const uint CubeFlag = 0x200;
    private const uint CubeFaces = 0xfc00;
    private const uint VolumeFlag = 0x200000;

    /// <summary>Only the validated factory may publish a source view.</summary>
    private DdsRgbaHalfSurface()
    {
    }

    /// <summary>Exact caller-owned original DDS bytes; no header field or source sample is rewritten.</summary>
    public ReadOnlyMemory<byte> Original { get; private init; }

    /// <summary>Exact borrowed 128-byte legacy or 148-byte DX10 header, including unprojected/reserved words.</summary>
    public ReadOnlyMemory<byte> Header { get; private init; }

    /// <summary>Exact borrowed interleaved RGBA binary16 bytes, little-endian, top row first, without padding.</summary>
    public ReadOnlyMemory<byte> Pixels { get; private init; }

    /// <summary>The explicitly requested and header-verified source identity.</summary>
    public DdsRgbaHalfStorage Storage { get; private init; }

    /// <summary>Positive admitted width in texels.</summary>
    public int Width { get; private init; }

    /// <summary>Positive admitted height in texels.</summary>
    public int Height { get; private init; }

    /// <summary>Exact payload offset within Original.</summary>
    public int PayloadOffset => Header.Length;

    /// <summary>Effective tight row extent; this does not invent a DDSD_PITCH source declaration.</summary>
    public int RowPitch { get; private init; }

    /// <summary>Original DDS_HEADER flags, including accepted historical omissions.</summary>
    public uint HeaderFlags { get; private init; }

    /// <summary>Whether the source explicitly declares a row pitch.</summary>
    public bool HasDeclaredPitch => (HeaderFlags & PitchFlag) != 0;

    /// <summary>Unmodified pitch/linear-size word, including its uninterpreted value when DDSD_PITCH is absent.</summary>
    public uint DeclaredPitchOrLinearSize { get; private init; }

    /// <summary>Unmodified source depth word; no depth is inferred from an unused zero.</summary>
    public uint DeclaredDepth { get; private init; }

    /// <summary>Unmodified mip count; zero remains unspecified, not a fabricated authored level count.</summary>
    public uint DeclaredMipCount { get; private init; }

    /// <summary>Whether DDSD_MIPMAPCOUNT was actually present.</summary>
    public bool HasMipCountFlag => (HeaderFlags & MipCountFlag) != 0;

    /// <summary>Unmodified source surface capability flags.</summary>
    public uint Caps { get; private init; }

    /// <summary>Unmodified source cube/volume capability flags.</summary>
    public uint Caps2 { get; private init; }

    /// <summary>Original DX10 resource dimension (3 for admitted 2D data), or absent for legacy storage.</summary>
    public uint? Dx10ResourceDimension { get; private init; }

    /// <summary>Original DX10 array size (1 for this profile), or absent rather than invented for legacy storage.</summary>
    public uint? Dx10ArraySize { get; private init; }

    /// <summary>Original DX10 miscellaneous resource flags (zero for this profile), or absent for legacy storage.</summary>
    public uint? Dx10MiscFlags { get; private init; }

    /// <summary>Original DX10 alpha declaration: 0 unknown, 1 straight, 2 premultiplied, 3 opaque, 4 custom; null for legacy.</summary>
    /// <remarks>
    ///     Custom is not automatically assigned material semantics; declared opaque does not rewrite or inspect alpha
    ///     samples.
    /// </remarks>
    public uint? Dx10AlphaModeCode { get; private init; }

    /// <summary>Validates the narrow source layout and returns byte slices without allocating pixel storage.</summary>
    /// <param name="source">Stable caller-owned complete DDS bytes, without a prefix or trailing container payload.</param>
    /// <param name="storage">Explicit interpretation; legacy numeric 113 requires caller-established D3D9 provenance.</param>
    /// <param name="maximumSurfaceBytes">Positive inclusive payload allowance; no copied output is allocated.</param>
    /// <param name="cancellationToken">Cancels before source access and before publishing a view.</param>
    /// <returns>A borrowed exact one-surface view; the caller retains the source lifetime.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Storage is undefined or the payload budget is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     Header/extent declarations are truncated, internally contradictory, or exceed
    ///     the budget.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The source identity, layout or reserved declaration is outside this narrow
    ///     profile.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents view publication.</exception>
    /// <remarks>
    ///     Unsupported layouts are not decoded or fully validated. Their refusal is not an assertion that all source
    ///     payload bytes are well formed. Nonfinite HALF words remain unmodified source data; encoders set their own policy.
    /// </remarks>
    public static DdsRgbaHalfSurface Read(ReadOnlyMemory<byte> source, DdsRgbaHalfStorage storage,
        long maximumSurfaceBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(storage))
        {
            throw new ArgumentOutOfRangeException(nameof(storage));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSurfaceBytes);
        Require(source.Length >= 128, "The DDS header is truncated.");
        Require((long)source.Length - 148 <= maximumSurfaceBytes, "The DDS exceeds the source byte allowance.");
        var bytes = source.Span;
        cancellationToken.ThrowIfCancellationRequested();
        Require(U32(bytes, 0) == 0x20534444 && U32(bytes, 4) == 124 && U32(bytes, 76) == 32,
            "The DDS magic or header structure size is invalid.");
        var pixelFlags = U32(bytes, 80);
        var fourCc = U32(bytes, 84);
        var dx10 = (pixelFlags & 4) != 0 && fourCc == Dx10;
        Require(!dx10 || source.Length >= 148, "The declared DX10 header is truncated.");
        Support(pixelFlags == 4, "This profile requires an unambiguous FourCC-only pixel-format declaration.");
        Support(storage == DdsRgbaHalfStorage.DxgiR16G16B16A16Float
                ? dx10 && U32(bytes, 128) == 10
                : fourCc == 113,
            "The DDS does not match the caller's explicit HALF storage interpretation.");
        var widthRaw = U32(bytes, 16);
        var heightRaw = U32(bytes, 12);
        Require(widthRaw != 0 && heightRaw != 0, "DDS surface dimensions must be positive.");
        Require(widthRaw <= int.MaxValue && heightRaw <= int.MaxValue,
            "DDS dimensions exceed the managed source domain.");
        var width = (int)widthRaw;
        var height = (int)heightRaw;
        var flags = U32(bytes, 8);
        var depth = U32(bytes, 24);
        var mips = U32(bytes, 28);
        var caps = U32(bytes, 108);
        var caps2 = U32(bytes, 112);
        var alpha = RequireDeclarations(bytes, dx10, width, height, flags, depth, mips, caps2);
        Support((flags & ~0x8a100fu) == 0 && (caps & ~0x401008u) == 0 && (caps2 & ~0x20fe00u) == 0,
            "Unknown DDS flags/caps need a separately qualified layout.");
        Support((flags & 6) == 6, "Width/height declaration flags are outside the narrow admitted profile.");
        Require((flags & 0x80000) == 0,
            "A compressed linear-size declaration contradicts this uncompressed HALF profile.");
        Support((flags & DepthFlag) == 0 && depth <= 1 && (caps2 & (CubeFlag | CubeFaces | VolumeFlag)) == 0 &&
                (!dx10 || (U32(bytes, 132) == 3 && U32(bytes, 140) == 1 && U32(bytes, 136) == 0)),
            "Only one two-dimensional surface is exposed; cubes, volumes, arrays and 1D layouts remain unsupported.");
        Support(mips <= 1 && (mips == 1 || (caps & 0x400000) == 0),
            "Authored or ambiguously declared mip chains cannot be discarded.");
        var rowBytes = (long)width * 8;
        var declaredPitch = U32(bytes, 20);
        var storedPitch = (flags & PitchFlag) != 0 ? declaredPitch : rowBytes;
        Require(storedPitch >= rowBytes, "The declared DDS row pitch is shorter than its HALF samples.");
        var offset = dx10 ? 148 : 128;
        Require(storedPitch <= maximumSurfaceBytes / height, "The DDS surface exceeds its byte allowance.");
        var length = storedPitch * height;
        Require(length == source.Length - offset, "The DDS surface is truncated or has unaccounted trailing bytes.");
        Support(storedPitch == rowBytes,
            "Padded HALF rows require a separately qualified compaction; no bytes are discarded here.");
        cancellationToken.ThrowIfCancellationRequested();
        var result = new DdsRgbaHalfSurface
        {
            Original = source, Header = source[..offset], Pixels = source[offset..], Storage = storage,
            Width = width, Height = height, RowPitch = (int)rowBytes, HeaderFlags = flags,
            DeclaredPitchOrLinearSize = declaredPitch, DeclaredDepth = depth, DeclaredMipCount = mips,
            Caps = caps, Caps2 = caps2, Dx10AlphaModeCode = alpha,
            Dx10ResourceDimension = dx10 ? U32(bytes, 132) : null,
            Dx10ArraySize = dx10 ? U32(bytes, 140) : null,
            Dx10MiscFlags = dx10 ? U32(bytes, 136) : null
        };
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Rejects contradictory known shape declarations before independently refusing unsupported layouts.</summary>
    private static uint? RequireDeclarations(ReadOnlySpan<byte> bytes, bool dx10, int width, int height,
        uint flags, uint depth, uint mips, uint caps2)
    {
        Require((flags & MipCountFlag) == 0 || mips != 0,
            "An explicit mip-count declaration cannot contain zero levels.");
        var cube = (caps2 & CubeFlag) != 0;
        var faces = caps2 & CubeFaces;
        var volume = (caps2 & VolumeFlag) != 0;
        var maximumDimension = (uint)Math.Max(width, height);
        if (volume || (flags & DepthFlag) != 0)
        {
            maximumDimension = Math.Max(maximumDimension, depth);
        }

        var maximumMips = 1;
        for (var size = maximumDimension; size > 1; size >>= 1)
        {
            maximumMips++;
        }

        Require(mips <= maximumMips, "The declared mip count exceeds the source dimensions.");
        Require(!cube || !volume, "A DDS cannot simultaneously declare a legacy cube and volume.");
        if (!dx10)
        {
            Require(faces == 0 || cube, "Legacy cube-face declarations omit their cube identity.");
            Require(!cube || faces != 0, "A legacy cube declaration has no stored faces.");
            Require(!volume || ((flags & DepthFlag) != 0 && depth > 0), "A volume omits its explicit positive depth.");
            return null;
        }

        var dimension = U32(bytes, 132);
        var misc = U32(bytes, 136);
        var arrays = U32(bytes, 140);
        var alpha = U32(bytes, 144);
        Require(dimension is 2 or 3 or 4 && arrays != 0, "The DX10 resource dimension or array count is invalid.");
        Require(dimension != 2 || height == 1, "A DX10 1D texture cannot declare multiple rows.");
        Require(dimension != 4 || (arrays == 1 && (flags & DepthFlag) != 0 && depth > 0),
            "A DX10 volume requires one array entry and an explicit positive depth.");
        Require(dimension == 4 || (!volume && (flags & DepthFlag) == 0),
            "DX10 resource dimension contradicts the volume/depth declaration.");
        var dxCube = (misc & 4) != 0;
        Require(!(dxCube || cube) || dimension == 3, "A DX10 cube must be a two-dimensional resource.");
        Require(faces == 0 || cube || dxCube, "Cube faces have no source cube identity.");
        Require(!dxCube || faces is 0 or CubeFaces, "DX10 cube declarations cannot contain only a subset of faces.");
        Support((misc & ~4u) == 0, "Reserved DX10 miscellaneous resource flags remain unsupported.");
        Support((alpha & ~7u) == 0 && (alpha & 7u) <= 4,
            "Reserved DX10 alpha codes or metadata bits are not assigned invented semantics.");
        return alpha;
    }

    /// <summary>Reads one already-bounded original little-endian header word.</summary>
    private static uint U32(ReadOnlySpan<byte> bytes, int at)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);
    }

    /// <summary>Reports a malformed, contradictory or out-of-budget admitted-source declaration.</summary>
    private static void Require(bool condition, string diagnostic)
    {
        if (!condition)
        {
            throw new InvalidDataException(diagnostic);
        }
    }

    /// <summary>Refuses an unimplemented representation without claiming the remainder of that layout was validated.</summary>
    private static void Support(bool condition, string diagnostic)
    {
        if (!condition)
        {
            throw new NotSupportedException(diagnostic);
        }
    }
}
