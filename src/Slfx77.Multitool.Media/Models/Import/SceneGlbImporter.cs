using System.Text.Json;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Imports self-contained glTF 2.0 binary scenes without baking their pose or flattening instances.</summary>
public static class SceneGlbImporter
{
    /// <summary>Copies admitted source data into the existing normalized scene contracts.</summary>
    /// <param name="bytes">
    ///     The complete self-contained GLB. Keep these bytes unchanged and their memory owner alive
    ///     for this synchronous call; the caller may change or release them after it returns.
    /// </param>
    /// <param name="name">The caller's document label, independent of source index identity.</param>
    /// <param name="sourceIdentity">Optional exact source identity, never inferred from node names.</param>
    /// <param name="limits">Optional bounded import limits; null selects the documented defaults.</param>
    /// <param name="cancellationToken">Cancellation observed during framing, conversion and before publication.</param>
    /// <returns>An owned scene retaining original scene/node/mesh/clip indices and the authored default scene.</returns>
    /// <exception cref="InvalidDataException">Input is malformed or exceeds its admitted budget.</exception>
    /// <exception cref="NotSupportedException">An authored feature cannot be represented faithfully.</exception>
    /// <exception cref="OperationCanceledException">Import was canceled before a document was returned.</exception>
    /// <remarks>
    ///     The input is borrowed without a whole-file copy; the returned scene retains no input memory or stream.
    ///     PNG payloads are retained; embedded JPEG and supported DDS mip pixels become owned PNGs. External files and
    ///     network resources are never read. Unknown extensions and unsupported topology are explicit failures.
    ///     Admitted KHR_mesh_quantization samples expand to their declared float values while node, skin and texture
    ///     transforms remain separate; morph directions retain their delta magnitudes rather than being normalized.
    ///     Known version-one auxiliary vertex declarations retain their actual accessor bytes, source tuple padding
    ///     and identity metadata. Undeclared custom semantics and inconsistent declarations remain explicit failures.
    ///     SharpGLTF's synchronous schema validation is bounded by the admitted source/accessor sizes and is
    ///     followed by cancellation checks; it does not expose an interruptible validation callback.
    /// </remarks>
    public static ModelDocument Read(ReadOnlyMemory<byte> bytes, string name, string? sourceIdentity = null,
        SceneGlbImportLimits? limits = null, CancellationToken cancellationToken = default)
    {
        return Read(bytes, name, sourceIdentity, limits, false, cancellationToken);
    }

    /// <summary>Copies admitted source data, optionally ignoring the native animation and node carriers.</summary>
    /// <param name="bytes">The complete self-contained GLB, borrowed for this synchronous call.</param>
    /// <param name="name">The caller's document label, independent of source index identity.</param>
    /// <param name="sourceIdentity">Optional exact source identity, never inferred from node names.</param>
    /// <param name="limits">Optional bounded import limits; null selects the documented defaults.</param>
    /// <param name="standardChannelsOnly">
    ///     False keeps the ordinary import, which restores native matrix clips, presentation clips, transform bases and
    ///     native rest matrices from Multitool extras. True reads only what any glTF reader uses: the standard
    ///     animation channels in their glTF order, the node hierarchy and its standard transforms, the inverse bind
    ///     matrices and the vertex attributes, and ignores those native carriers even when they are present.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed during framing, conversion and before publication.</param>
    /// <returns>An owned scene retaining original scene/node/mesh indices and the authored default scene.</returns>
    /// <exception cref="InvalidDataException">Input is malformed or exceeds its admitted budget.</exception>
    /// <exception cref="NotSupportedException">An authored feature cannot be represented faithfully.</exception>
    /// <exception cref="OperationCanceledException">Import was canceled before a document was returned.</exception>
    /// <remarks>
    ///     A writer uses the standard form to check its own saved file: a reread through the native carriers would
    ///     replay the source instead of measuring what a glTF consumer sees. Clip indices then follow the glTF
    ///     animations array, so clips that exist only in native carriers are absent.
    /// </remarks>
    internal static ModelDocument Read(ReadOnlyMemory<byte> bytes, string name, string? sourceIdentity,
        SceneGlbImportLimits? limits, bool standardChannelsOnly, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        limits ??= new SceneGlbImportLimits();
        limits.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (bytes.Length > limits.MaximumInputBytes)
        {
            throw new InvalidDataException("GLB input exceeds its byte limit.");
        }

        try
        {
            return ReadCore(bytes, name, sourceIdentity, limits, standardChannelsOnly, cancellationToken);
        }
        catch (Exception error) when (error is JsonException or FormatException or OverflowException or
                                          ArgumentException or InvalidOperationException or IndexOutOfRangeException
                                          or KeyNotFoundException or
                                          ModelException)
        {
            throw new InvalidDataException("Invalid GLB scene: " + error.Message, error);
        }
        catch (NotImplementedException error)
        {
            throw new NotSupportedException("The patched glTF reader does not implement this accessor representation.",
                error);
        }
    }

    /// <summary>Borrows the source during parsing and returns only fully validated, independently owned content.</summary>
    private static ModelDocument ReadCore(ReadOnlyMemory<byte> source, string name, string? identity,
        SceneGlbImportLimits limits, bool standardChannelsOnly, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var jsonBytes = GlbSourceAdmission.JsonChunk(source, limits);
        using var json = JsonDocument.Parse(jsonBytes, new JsonDocumentOptions { MaxDepth = 64 });
        GlbSourceAdmission.Validate(json.RootElement, limits, cancellationToken);
        var context = ReadContext.Create(static _ =>
            throw new NotSupportedException("External GLB resource access is disabled."));
        context.Validation = ValidationMode.Strict;
        using var stream = new BorrowedMemoryReadStream(source);
        var model = context.ReadBinarySchema2(stream);
        cancellationToken.ThrowIfCancellationRequested();
        var budget = new GlbImportBudget(limits.MaximumDecodedBytes);
        budget.Add(checked(4L * jsonBytes.Length));
        var read = new GlbImportContext(model, json.RootElement, limits, budget, cancellationToken);
        var images = GlbImageReader.Read(read);
        var samplers = GlbMaterialReader.ReadSamplers(read);
        var materials = GlbMaterialReader.ReadMaterials(read, samplers.Count - 1);
        var meshes = GlbGeometryReader.ReadMeshes(read);
        var nodes = GlbGeometryReader.ReadNodes(read);
        var skins = GlbGeometryReader.ReadSkins(read);
        var cameras = GlbCameraReader.Read(read);
        var scenes = new List<SceneDefinition>();
        foreach (var scene in GlbJson.Array(read.Root, "scenes"))
        {
            read.Check();
            scenes.Add(new SceneDefinition(GlbJson.Name(scene, ""),
                GlbJson.Array(scene, "nodes").Select(static node => node.GetInt32()),
                GlbJson.Metadata(scene, scenes.Count, read)));
        }

        var animations = GlbAnimationReader.Read(read);
        if (!standardChannelsOnly)
        {
            animations = GlbNativeAnimationReader.Read(read, animations);
            nodes = GlbNativeNodeReader.Apply(read, nodes, animations);
        }

        var document = new ModelDocument("glTF2", name, scenes, nodes, meshes, materials, images, samplers, animations,
            GlbJson.Int(read.Root, "scene", 0), identity, "{\"glTF\":" + read.Root.GetRawText() + "}", skins,
            cameras: cameras);
        SceneValidation.ValidatePoseWithVertexAttributes(document, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return document;
    }
}
