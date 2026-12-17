namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Captures an explicitly registered reader and its format identity at registry construction time.</summary>
public sealed class ModelSourceRegistration
{
    /// <summary>Captures a validated format identity without taking ownership of the reader.</summary>
    internal ModelSourceRegistration(string formatId, IModelSourceReader reader)
    {
        FormatId = formatId;
        Reader = reader;
    }

    /// <summary>The original exact registered identifier, unaffected by later reader mutation.</summary>
    public string FormatId { get; }

    /// <summary>The application-owned reader instance.</summary>
    public IModelSourceReader Reader { get; }
}
