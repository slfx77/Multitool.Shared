namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>One element in the source-declared census, independent of the reader's yielded classifications.</summary>
public sealed class ModelSourceElement
{
    /// <summary>Records an original element identity and kind without case folding, trimming or label inference.</summary>
    /// <param name="identity">Exact unique element identity within the source, such as block:17; at most 4096 characters.</param>
    /// <param name="kind">Declared source element type, such as NiNode; at most 256 characters.</param>
    /// <exception cref="ArgumentException">An identity or kind is blank or exceeds its text budget.</exception>
    public ModelSourceElement(string identity, string kind)
    {
        ModelSourceGuard.Text(identity, nameof(identity), 4096);
        ModelSourceGuard.Text(kind, nameof(kind), 256);
        Identity = identity;
        Kind = kind;
    }

    /// <summary>The exact original source element identity.</summary>
    public string Identity { get; }

    /// <summary>The source-declared type, independently available before interpretation.</summary>
    public string Kind { get; }
}
