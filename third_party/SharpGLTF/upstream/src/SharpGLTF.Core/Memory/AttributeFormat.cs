using System;
using System.Diagnostics;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

using DIMENSIONS = DimensionType;
using ENCODING = EncodingType;

/// <summary>
///     Defines the formatting in which a byte sequence can be encoded/decoded to attribute elements.
/// </summary>
[DebuggerDisplay("{_GetDebuggerDisplay(),nq}")]
public readonly struct AttributeFormat : IEquatable<AttributeFormat>
{
    #region debug

    internal string _GetDebuggerDisplay()
    {
        var txt = $"{Encoding}";

        switch (Dimensions)
        {
            case DIMENSIONS.SCALAR: break;
            case DIMENSIONS.VEC2: txt += "2"; break;
            case DIMENSIONS.VEC3: txt += "3"; break;
            case DIMENSIONS.VEC4: txt += "4"; break;
            case DIMENSIONS.MAT2: txt += "2x2"; break;
            case DIMENSIONS.MAT3: txt += "3x3"; break;
            case DIMENSIONS.MAT4: txt += "4x4"; break;
            default: txt += "?"; break;
        }

        if (Normalized) txt += " Normalized";
        return txt;
    }

    #endregion

    #region predefined values

    public static readonly AttributeFormat Byte1 = new(ENCODING.UNSIGNED_BYTE);

    public static readonly AttributeFormat Float1 = new(ENCODING.FLOAT);
    public static readonly AttributeFormat Float2 = new(DIMENSIONS.VEC2, ENCODING.FLOAT);
    public static readonly AttributeFormat Float3 = new(DIMENSIONS.VEC3, ENCODING.FLOAT);
    public static readonly AttributeFormat Float4 = new(DIMENSIONS.VEC4, ENCODING.FLOAT);
    public static readonly AttributeFormat Float2x2 = new(DIMENSIONS.MAT2, ENCODING.FLOAT);
    public static readonly AttributeFormat Float3x3 = new(DIMENSIONS.MAT3, ENCODING.FLOAT);
    public static readonly AttributeFormat Float4x4 = new(DIMENSIONS.MAT4, ENCODING.FLOAT);

    #endregion

    #region constructors

    public static implicit operator AttributeFormat(IndexEncodingType indexer)
    {
        return new AttributeFormat(indexer);
    }

    public static implicit operator AttributeFormat(ENCODING enc)
    {
        return new AttributeFormat(enc);
    }

    public static implicit operator AttributeFormat(DIMENSIONS dim)
    {
        return new AttributeFormat(dim);
    }

    public static implicit operator AttributeFormat((DIMENSIONS dim, ENCODING enc) fmt)
    {
        return new AttributeFormat(fmt.dim, fmt.enc);
    }

    public static implicit operator AttributeFormat((DIMENSIONS dim, ENCODING enc, bool nrm) fmt)
    {
        return new AttributeFormat(fmt.dim, fmt.enc, fmt.nrm);
    }

    public AttributeFormat(IndexEncodingType enc)
    {
        Dimensions = DIMENSIONS.SCALAR;
        Encoding = enc.ToComponent();
        Normalized = false;
        ByteSize = Dimensions.DimCount() * Encoding.ByteLength();
    }

    public AttributeFormat(ENCODING enc)
    {
        Dimensions = DIMENSIONS.SCALAR;
        Encoding = enc;
        Normalized = false;
        ByteSize = Dimensions.DimCount() * Encoding.ByteLength();
    }

    public AttributeFormat(DIMENSIONS dim)
    {
        Dimensions = dim;
        Encoding = ENCODING.FLOAT;
        Normalized = false;
        ByteSize = Dimensions.DimCount() * Encoding.ByteLength();
    }

    public AttributeFormat(DIMENSIONS dim, ENCODING enc)
    {
        Dimensions = dim;
        Encoding = enc;
        Normalized = false;
        ByteSize = Dimensions.DimCount() * Encoding.ByteLength();
    }

    public AttributeFormat(DIMENSIONS dim, ENCODING enc, bool nrm)
    {
        if (nrm)
        {
            Guard.IsFalse(enc == ENCODING.FLOAT, nameof(nrm), "Float encoding must not be normalized");
        }

        Dimensions = dim;
        Encoding = enc;
        Normalized = nrm;
        ByteSize = Dimensions.DimCount() * Encoding.ByteLength();
    }

    #endregion

    #region data

    public readonly ENCODING Encoding;
    public readonly DIMENSIONS Dimensions;
    public readonly bool Normalized;
    public readonly int ByteSize;

    public override int GetHashCode()
    {
        return Dimensions.GetHashCode()
               ^ Encoding.GetHashCode()
               ^ Normalized.GetHashCode();
    }

    public static bool AreEqual(AttributeFormat a, AttributeFormat b)
    {
        if (a.Encoding != b.Encoding) return false;
        if (a.Dimensions != b.Dimensions) return false;
        if (a.Normalized != b.Normalized) return false;
        return true;
    }

    public int ByteSizePadded => ByteSize.WordPadded();

    #endregion

    #region API

    public override bool Equals(object obj)
    {
        return obj is AttributeFormat other ? AreEqual(this, other) : false;
    }

    public bool Equals(AttributeFormat other)
    {
        return AreEqual(this, other);
    }

    public static bool operator ==(AttributeFormat a, AttributeFormat b)
    {
        return AreEqual(a, b);
    }

    public static bool operator !=(AttributeFormat a, AttributeFormat b)
    {
        return !AreEqual(a, b);
    }

    #endregion
}
