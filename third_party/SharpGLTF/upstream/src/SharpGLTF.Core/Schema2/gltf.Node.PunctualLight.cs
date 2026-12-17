namespace SharpGLTF.Schema2;

partial class Node
{
    /// <summary>
    ///     Gets or sets the <see cref="Schema2.PunctualLight" /> of this <see cref="Node" />.
    /// </summary>
    /// <remarks>
    ///     This is part of
    ///     <see href="https://github.com/KhronosGroup/glTF/tree/master/extensions/2.0/Khronos/KHR_lights_punctual" />
    ///     extension.
    /// </remarks>
    public PunctualLight PunctualLight
    {
        get
        {
            var ext = GetExtension<_NodePunctualLight>();
            if (ext == null) return null;

            return LogicalParent.LogicalPunctualLights[ext.LightIndex];
        }
        set
        {
            if (value == null)
            {
                RemoveExtensions<_NodePunctualLight>();
                return;
            }

            Guard.MustShareLogicalParent(this, value, nameof(value));

            // this.UsingExtension(typeof(_NodePunctualLight));

            var ext = new _NodePunctualLight(this);
            ext.LightIndex = value.LogicalIndex;

            SetExtension(ext);
        }
    }
}
