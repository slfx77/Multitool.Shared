namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Owns the complete recognized-match snapshot, preserving ambiguity and unsupported reasons.</summary>
public sealed class ModelSourceSelection
{
    /// <summary>Copies the registry's bounded match list and classifies it without confidence or order tie breaking.</summary>
    internal ModelSourceSelection(List<ModelSourceMatch> matches)
    {
        Matches = matches.AsReadOnly();
        Kind = matches.Count switch
        {
            0 => ModelSourceSelectionKind.NotAModel,
            1 => matches[0].Result.Kind == ModelProbeKind.Supported
                ? ModelSourceSelectionKind.Supported
                : ModelSourceSelectionKind.Unsupported,
            _ => ModelSourceSelectionKind.Ambiguous
        };
    }

    /// <summary>The registry-wide selection outcome.</summary>
    public ModelSourceSelectionKind Kind { get; }

    /// <summary>Every recognized format, including unsupported formats, in registration order.</summary>
    public IReadOnlyList<ModelSourceMatch> Matches { get; }

    /// <summary>The reader only when exactly one recognized format is supported; otherwise null.</summary>
    public IModelSourceReader? Reader => Kind == ModelSourceSelectionKind.Supported
        ? Matches[0].Registration.Reader
        : null;
}
