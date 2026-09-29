namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Mesh" /> instance
    ///     and appends it to <see cref="ModelRoot.LogicalMeshes" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Mesh" /> instance.</returns>
    public Mesh CreateMesh(string name = null)
    {
        var mesh = new Mesh();
        mesh.Name = name;

        _meshes.Add(mesh);

        return mesh;
    }
}
