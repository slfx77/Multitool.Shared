namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Skin" /> instance
    ///     and adds it to <see cref="ModelRoot.LogicalSkins" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Skin" /> instance.</returns>
    public Skin CreateSkin(string name = null)
    {
        var skin = new Skin();
        skin.Name = name;

        _skins.Add(skin);

        return skin;
    }
}
