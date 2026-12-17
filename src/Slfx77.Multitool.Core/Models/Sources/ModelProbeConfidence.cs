namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>States the strength of content recognition without authorizing ambiguous reader selection.</summary>
public enum ModelProbeConfidence
{
    /// <summary>No model content was recognized.</summary>
    None,

    /// <summary>Content suggests the format but the bounded prefix cannot fully establish it.</summary>
    Tentative,

    /// <summary>A content signature and required bounded header fields establish the format.</summary>
    Confirmed
}
