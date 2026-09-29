namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Accessor" /> instance
    ///     and adds it to <see cref="ModelRoot.LogicalAccessors" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Accessor" /> instance.</returns>
    public Accessor CreateAccessor(string name = null)
    {
        var accessor = new Accessor
        {
            Name = name
        };

        _accessors.Add(accessor);

        return accessor;
    }
}
