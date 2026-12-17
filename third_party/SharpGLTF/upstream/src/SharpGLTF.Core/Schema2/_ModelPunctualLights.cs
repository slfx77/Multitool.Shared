using System.Collections.Generic;
using SharpGLTF.Collections;

namespace SharpGLTF.Schema2;

internal partial class _ModelPunctualLights
{
    internal _ModelPunctualLights(ModelRoot root)
    {
        _lights = new ChildrenList<PunctualLight, ModelRoot>(root);
    }

    public IReadOnlyList<PunctualLight> Lights => _lights;

    public PunctualLight CreateLight(string name, PunctualLightType ltype)
    {
        var light = new PunctualLight(ltype);
        light.Name = name;

        _lights.Add(light);

        return light;
    }
}
