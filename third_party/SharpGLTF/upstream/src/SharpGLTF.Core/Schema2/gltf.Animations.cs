namespace SharpGLTF.Schema2;

public sealed partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Animation" /> instance and adds it to <see cref="ModelRoot.LogicalAnimations" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Animation" /> instance.</returns>
    public Animation CreateAnimation(string name = null)
    {
        var anim = new Animation
        {
            Name = name
        };

        _animations.Add(anim);

        return anim;
    }
}
