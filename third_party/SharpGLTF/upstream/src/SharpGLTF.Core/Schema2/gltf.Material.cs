namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Material" /> instance and appends it to <see cref="ModelRoot.LogicalMaterials" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Material" /> instance.</returns>
    public Material CreateMaterial(string name = null)
    {
        var mat = new Material();
        mat.Name = name;

        _materials.Add(mat);

        return mat;
    }
}
