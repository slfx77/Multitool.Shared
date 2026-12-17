namespace SharpGLTF.Reflection;

/// <summary>
///     Signals that an object contains a variable collection of <see cref="FieldInfo" />
/// </summary>
public interface IReflectionArray : IReflectionObject
{
    int Count { get; }
    FieldInfo GetField(int index);
}
