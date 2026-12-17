namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Identifies unsupported CPU scene behavior before a staged preview creates native resources.</summary>
/// <remarks>Acquisition, image-decoder, resource, malformed-input and cleanup failures retain their original categories.</remarks>
public sealed class NativeSceneCapabilityException : NotSupportedException
{
    /// <summary>Creates a capability rejection when no more specific source diagnostic is available.</summary>
    public NativeSceneCapabilityException() : base("Native scene preparation requires unsupported behavior.")
    {
    }

    /// <summary>Retains an unsupported scene or framing requirement.</summary>
    /// <param name="message">The concrete unsupported feature.</param>
    public NativeSceneCapabilityException(string message) : base(message)
    {
    }

    /// <summary>Retains the concrete unsupported scene reason and its optional admission failure.</summary>
    /// <param name="message">The unsupported feature or framing requirement.</param>
    /// <param name="innerException">The original CPU admission failure, if any.</param>
    public NativeSceneCapabilityException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
