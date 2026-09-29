using SharpGLTF.IO;

namespace SharpGLTF.Validation;

/// <summary>
///     Represents an exception produced by invalid objects relationships.
/// </summary>
public class LinkException : ModelException
{
    internal LinkException(JsonSerializable target, string message)
        : base(target, message)
    {
    }
}
