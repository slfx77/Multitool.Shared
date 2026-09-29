namespace SharpGLTF.Schema2;

partial class Node
{
    public bool TryGetVisibility(out bool isVisible)
    {
        var ext = GetExtension<_NodeVisibility>();
        if (ext == null)
        {
            isVisible = true;
            return false;
        }

        isVisible = ext.IsVisible;
        return true;
    }

    public void SetVisibility(bool? isVisible)
    {
        if (isVisible == null)
        {
            RemoveExtensions<_NodeVisibility>();
        }
        else
        {
            UseExtension<_NodeVisibility>().IsVisible = isVisible == true;
        }
    }
}
