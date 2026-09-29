namespace SharpGLTF.Schema2;

internal partial class TextureKTX2
{
    private readonly Texture _Parent;

    internal TextureKTX2(Texture parent)
    {
        _Parent = parent;
    }

    public Image Image
    {
        get => _source.HasValue ? _Parent.LogicalParent.LogicalImages[_source.Value] : null;
        set
        {
            if (value != null)
            {
                Guard.MustShareLogicalParent(_Parent, value, nameof(value));
                Guard.IsTrue(value.Content.IsKtx2, nameof(value));
            }

            _source = value?.LogicalIndex;
        }
    }
}
