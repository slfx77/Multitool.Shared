namespace SharpGLTF.Schema2;

/// <summary>
///     Specifies if the accessor's elements are scalars, vectors, or matrices.
/// </summary>
public enum DimensionType
{
    SCALAR,
    VEC2,
    VEC3,
    VEC4,
    MAT2,
    MAT3,
    MAT4,
    CUSTOM
}
