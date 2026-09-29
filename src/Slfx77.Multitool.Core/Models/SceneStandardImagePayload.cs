namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains a reader-declared lossless re-containerization separately from the original bytes.</summary>
/// <remarks>
///     Evidence records the reader's admission decision; this contract does not decode pixels or prove
///     losslessness. Recovery output with discarded or fabricated data belongs in a derivation, not this type.
/// </remarks>
public sealed class SceneStandardImagePayload
{
    /// <summary>Records an owned standard payload and the evidence for its unchanged image content.</summary>
    /// <param name="payload">Immutable output bytes with their own container and digest.</param>
    /// <param name="descriptor">The output storage description, independent of the original container's layout.</param>
    /// <param name="note">Nonblank description of the re-containerization.</param>
    /// <param name="evidence">Nonblank reader evidence identifying its lossless admission checks.</param>
    /// <exception cref="ArgumentException">A required payload, descriptor, note or evidence is absent.</exception>
    public SceneStandardImagePayload(SceneImagePayload payload, SceneTextureDescriptor descriptor, string note,
        string evidence)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidence);
        Payload = payload;
        Descriptor = descriptor;
        Note = note;
        Evidence = evidence;
    }

    /// <summary>The independently owned standard-container bytes.</summary>
    public SceneImagePayload Payload { get; }

    /// <summary>The standard payload's declared storage, without replacing original format metadata.</summary>
    public SceneTextureDescriptor Descriptor { get; }

    /// <summary>The reader's exact conversion description.</summary>
    public string Note { get; }

    /// <summary>The reader's exact evidence; writers do not infer losslessness merely from a filename.</summary>
    public string Evidence { get; }
}
