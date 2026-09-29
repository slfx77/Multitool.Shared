using System;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <remarks>
///     Mapped straight away to <see cref="Material.IndexOfRefraction" />
/// </remarks>
internal sealed partial class MaterialIOR
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialIOR(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public static float DefaultIndexOfRefraction => (float)_iorDefault;

    public float IndexOfRefraction
    {
        get => (float)(_ior ?? _iorDefault);
        set => _ior = ((double)value).AsNullable(_iorDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_ior == 0) return; // a value of 0 is allowed by the spec as a special value
        if (_ior < 1) throw new ArgumentOutOfRangeException(nameof(IndexOfRefraction));
    }
}
