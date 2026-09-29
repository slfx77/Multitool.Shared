namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Identifies an existing executable and any metadata read during discovery.</summary>
/// <param name="ExecutablePath">The normalized, fully qualified executable path.</param>
/// <param name="Source">The selection's origin.</param>
/// <param name="Version">The metadata observation, or null when no version read was requested.</param>
public sealed record ExternalToolLocation(
    string ExecutablePath,
    ExternalToolSource Source,
    ExternalToolVersionResult? Version);
