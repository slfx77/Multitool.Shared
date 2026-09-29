using System;

namespace SharpGLTF.Schema2;

internal readonly struct _MaterialTexture
{
    public static implicit operator _MaterialTexture(Func<bool, TextureInfo> getOrUse)
    {
        return new _MaterialTexture(getOrUse);
    }

    public _MaterialTexture(Func<TextureInfo> getter, Action initialize)
    {
        _Getter = getter;
        _Using = () =>
        {
            if (getter == null) return null;
            var value = getter.Invoke();
            if (value != null) return value;
            initialize?.Invoke();
            return getter.Invoke();
        };
    }

    public _MaterialTexture(Func<bool, TextureInfo> getOrUse)
    {
        _Getter = () => getOrUse(false);
        _Using = () => getOrUse(true);
    }

    private readonly Func<TextureInfo> _Getter;
    private readonly Func<TextureInfo> _Using;
    public bool IsEmpty => _Getter == null;
    public TextureInfo Info => _Getter?.Invoke();

    /// <summary>
    ///     Gets the index of texture's TEXCOORD_[index] attribute used for texture coordinate mapping.
    /// </summary>
    public int TextureCoordinate => _Getter?.Invoke()?.TextureCoordinate ?? 0;

    public TextureTransform TextureTransform => _Getter?.Invoke()?.Transform;

    public TextureInfo Use()
    {
        return _Using?.Invoke();
    }
}
