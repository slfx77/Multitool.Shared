namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Camera" /> instance.
    ///     and appends it to <see cref="ModelRoot.LogicalCameras" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Camera" /> instance.</returns>
    public Camera CreateCamera(string name = null)
    {
        var camera = new Camera
        {
            Name = name
        };

        _cameras.Add(camera);

        return camera;
    }
}
