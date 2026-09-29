// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

#pragma warning disable CA1720 // Encoding names intentionally identify exact scalar types and bit widths.

/// <summary>Declares an exact little-endian source attribute scalar representation.</summary>
/// <remarks>Floating-point encodings retain their original bits, including NaN payloads and signed zero.</remarks>
public enum SceneAttributeComponentType
{
    /// <summary>A signed eight-bit two's-complement integer.</summary>
    Int8 = 0,

    /// <summary>An unsigned eight-bit integer.</summary>
    UInt8 = 1,

    /// <summary>A signed sixteen-bit two's-complement integer.</summary>
    Int16 = 2,

    /// <summary>An unsigned sixteen-bit integer.</summary>
    UInt16 = 3,

    /// <summary>A signed thirty-two-bit two's-complement integer.</summary>
    Int32 = 4,

    /// <summary>An unsigned thirty-two-bit integer.</summary>
    UInt32 = 5,

    /// <summary>A signed sixty-four-bit two's-complement integer, without conversion through floating point.</summary>
    Int64 = 6,

    /// <summary>An unsigned sixty-four-bit integer, without conversion through floating point.</summary>
    UInt64 = 7,

    /// <summary>An IEEE 754 binary32 floating-point value.</summary>
    Float32 = 8,

    /// <summary>An IEEE 754 binary64 floating-point value.</summary>
    Float64 = 9
}

#pragma warning restore CA1720
