namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Proof supplied by the device owner before native resource release.</summary>
public enum NativeViewportRetirement
{
    /// <summary>Work might still reference resources; ownership must be retained.</summary>
    Uncertain,

    /// <summary>All submitted work referencing the owned resources has completed.</summary>
    Drained,

    /// <summary>The device owner has established a terminal device boundary.</summary>
    DeviceTerminal
}
