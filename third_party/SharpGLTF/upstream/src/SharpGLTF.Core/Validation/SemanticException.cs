using SharpGLTF.IO;

namespace SharpGLTF.Validation;

/// <summary>
///     Represents an esception produced by invalid values.
/// </summary>
public class SemanticException : ModelException
{
    internal SemanticException(JsonSerializable target, string message)
        : base(target, message)
    {
    }
}
