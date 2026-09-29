namespace SharpGLTF.Schema2;

internal partial class _NodeVisibility
{
    #region data (not serializable)

    private readonly Node _Owner;

    #endregion

    // https://github.com/KhronosGroup/glTF/issues/1314

    #region lifecycle

    internal _NodeVisibility(Node node)
    {
        _Owner = node;
    }

    #endregion

    #region properties

    public bool IsVisible
    {
        get => _visible ?? _visibleDefault;
        set => _visible = value == _visibleDefault ? null : value;
    }

    #endregion
}
