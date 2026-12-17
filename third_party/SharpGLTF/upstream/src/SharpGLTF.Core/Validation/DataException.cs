using SharpGLTF.IO;

namespace SharpGLTF.Validation;

/// <summary>
///     Represents an exception produced by invalid data.
/// </summary>
public class DataException : ModelException
{
    internal DataException(JsonSerializable target, string message)
        : base(target, message)
    {
    }
}
