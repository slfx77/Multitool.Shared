using System.Collections.Generic;
using System.Diagnostics;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("TextureSampler[{LogicalIndex}] {Name}")]
public sealed partial class TextureSampler
{
    #region lifecycle

    internal TextureSampler()
    {
    }

    internal TextureSampler(TextureMipMapFilter min, TextureInterpolationFilter mag, TextureWrapMode ws,
        TextureWrapMode wt)
    {
        _magFilter = mag.AsNullable(TextureInterpolationFilter.DEFAULT);
        _minFilter = min.AsNullable(TextureMipMapFilter.DEFAULT);
        _wrapS = ws.AsNullable(_wrapSDefault);
        _wrapT = wt.AsNullable(_wrapTDefault);
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets the texture minification filter.
    /// </summary>
    /// <remarks>
    ///     If value is Default, it must be interpreted by the runtime as "best fit"
    /// </remarks>
    public TextureMipMapFilter MinFilter => _minFilter.AsValue(TextureMipMapFilter.DEFAULT);

    /// <summary>
    ///     Gets the texture magnification filter.
    /// </summary>
    /// <remarks>
    ///     If value is Default, it must be interpreted by the runtime as "best fit"
    /// </remarks>
    public TextureInterpolationFilter MagFilter => _magFilter.AsValue(TextureInterpolationFilter.DEFAULT);

    public TextureWrapMode WrapS => _wrapS.AsValue(_wrapSDefault);

    public TextureWrapMode WrapT => _wrapT.AsValue(_wrapTDefault);

    #endregion

    #region API

    internal static bool IsDefault(TextureMipMapFilter min, TextureInterpolationFilter mag, TextureWrapMode ws,
        TextureWrapMode wt)
    {
        if (min != TextureMipMapFilter.DEFAULT) return false;
        if (mag != TextureInterpolationFilter.DEFAULT) return false;
        if (ws != _wrapSDefault) return false;
        if (wt != _wrapTDefault) return false;
        return true;
    }

    public static bool AreEqualByContent(TextureSampler x, TextureSampler y)
    {
#pragma warning disable IDE0041 // Use 'is null' check
        if (ReferenceEquals(x, y)) return true;
        if (ReferenceEquals(x, null)) return false;
        if (ReferenceEquals(y, null)) return false;
#pragma warning restore IDE0041 // Use 'is null' check

        if (x._minFilter != y._minFilter) return false;
        if (x._magFilter != y._magFilter) return false;
        if (x._wrapS != y._wrapS) return false;
        if (x._wrapT != y._wrapT) return false;

        return true;
    }

    internal bool IsEqualTo(TextureMipMapFilter min, TextureInterpolationFilter mag, TextureWrapMode ws,
        TextureWrapMode wt)
    {
        if (_minFilter != min) return false;
        if (_magFilter != mag) return false;
        if (_wrapS != ws) return false;
        if (_wrapT != wt) return false;

        return true;
    }

    public int GetContentHashCode()
    {
        var h = 0;
        h ^= MinFilter.GetHashCode();
        h ^= MagFilter.GetHashCode();
        h ^= WrapS.GetHashCode();
        h ^= WrapT.GetHashCode();
        return h;
    }

    #endregion

    #region nested types

    public static IEqualityComparer<TextureSampler> ContentComparer { get; private set; } = new _ContentComparer();

    private class _ContentComparer : IEqualityComparer<TextureSampler>
    {
        public bool Equals(TextureSampler x, TextureSampler y)
        {
            return AreEqualByContent(x, y);
        }

        public int GetHashCode(TextureSampler obj)
        {
            return obj == null ? 0 : obj.GetContentHashCode();
        }
    }

    #endregion
}
