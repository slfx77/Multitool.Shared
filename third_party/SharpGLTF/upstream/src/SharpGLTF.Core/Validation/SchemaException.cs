using System.Text.Json;
using SharpGLTF.IO;

namespace SharpGLTF.Validation;

/// <summary>
///     Represents an exception produced by an invalid JSON document.
/// </summary>
public class SchemaException : ModelException
{
    internal SchemaException(JsonSerializable target, string message)
        : base(target, message)
    {
    }

    internal SchemaException(JsonSerializable target, JsonException rex)
        : base(target, rex)
    {
    }
}
