namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Separates non-model input from recognized supported and explicitly unsupported content.</summary>
public enum ModelProbeKind
{
    /// <summary>No model format was recognized from the supplied content.</summary>
    NotAModel,

    /// <summary>The content is recognized and this reader can parse it.</summary>
    Supported,

    /// <summary>The content is recognized but this reader declines it for an explicit reason.</summary>
    Unsupported
}
