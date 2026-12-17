namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Pairs one registered format with its recognized bounded-content result.</summary>
public sealed class ModelSourceMatch
{
    /// <summary>Retains a registry-owned immutable registration and validated probe result.</summary>
    internal ModelSourceMatch(ModelSourceRegistration registration, ModelProbeResult result)
    {
        Registration = registration;
        Result = result;
    }

    /// <summary>The registration whose reader recognized the content.</summary>
    public ModelSourceRegistration Registration { get; }

    /// <summary>The exact registered format identity.</summary>
    public string FormatId => Registration.FormatId;

    /// <summary>The recognized outcome, confidence, byte evidence and fixed reason.</summary>
    public ModelProbeResult Result { get; }
}
