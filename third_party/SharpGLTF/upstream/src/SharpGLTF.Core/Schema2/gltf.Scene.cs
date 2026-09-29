using System.Linq;

namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates or reuses a <see cref="Scene" /> instance
    ///     at <see cref="ModelRoot.LogicalScenes" />.
    /// </summary>
    /// <param name="index">The zero-based index of the <see cref="Scene" /> in <see cref="ModelRoot.LogicalScenes" />.</param>
    /// <returns>A <see cref="Scene" /> instance.</returns>
    public Scene UseScene(int index)
    {
        Guard.MustBeGreaterThanOrEqualTo(index, 0, nameof(index));

        while (index >= _scenes.Count)
        {
            _scenes.Add(new Scene());
        }

        return _scenes[index];
    }

    /// <summary>
    ///     Creates or reuses a <see cref="Scene" /> instance that has the
    ///     same <paramref name="name" /> at <see cref="ModelRoot.LogicalScenes" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Scene" /> instance.</returns>
    public Scene UseScene(string name)
    {
        var scene = _scenes.FirstOrDefault(item => item.Name == name);
        if (scene != null) return scene;

        scene = new Scene
        {
            Name = name
        };

        _scenes.Add(scene);

        return scene;
    }
}
