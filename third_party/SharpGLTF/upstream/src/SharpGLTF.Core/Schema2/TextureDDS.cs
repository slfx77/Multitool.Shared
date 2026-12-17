namespace SharpGLTF.Schema2;

internal partial class TextureDDS
{
    private readonly Texture _Parent;

    internal TextureDDS(Texture parent)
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
                Guard.IsTrue(value.Content.IsDds, nameof(value));
            }

            _source = value?.LogicalIndex;
        }
    }
}
