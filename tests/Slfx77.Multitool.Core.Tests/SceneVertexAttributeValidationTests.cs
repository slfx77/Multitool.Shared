// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks narrow auxiliary-channel admission independently of any renderer or interchange encoding.</summary>
public sealed class SceneVertexAttributeValidationTests
{
    /// <summary>Retains ordered, duplicate-named raw channels without changing ordinary color or legacy admission.</summary>
    /// <param name="pose">Whether the existing pre-facing pose rules apply instead of ordinary scene rules.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VertexChannelsPreserveBytesAndLeaveLegacyAdmissionStrict(bool pose)
    {
        byte[] flags = [0, 1, 0];
        byte[] padded = [1, 0, 2, 0, 99, 98, 3, 0, 4, 0, 97, 96, 5, 0, 6, 0, 95, 94];
        var signedZero = new byte[24];
        signedZero[7] = 128;
        SceneAttributeStream[] channels =
        [
            new("same name", "source.flag", SceneAttributeDomain.Vertex, SceneAttributeComponentType.UInt8,
                1, 3, flags),
            new("same name", "source.pair", SceneAttributeDomain.Vertex, SceneAttributeComponentType.UInt16,
                2, 3, padded, byteStride: 6),
            new("opaque double", "source.scalar", SceneAttributeDomain.Vertex, SceneAttributeComponentType.Float64,
                1, 3, signedZero)
        ];
        var primitive = new ScenePrimitive("triangle", Vertices(), [0, 1, 2]) { Attributes = channels };
        var document = Document(primitive);

        Validate(document, pose, TestContext.Current.CancellationToken);

        Assert.Same(channels[0], primitive.Attributes[0]);
        Assert.Same(channels[1], primitive.Attributes[1]);
        Assert.Equal(flags, primitive.Attributes[0].CopyContent());
        Assert.Equal(padded, primitive.Attributes[1].CopyContent());
        Assert.Equal(signedZero, primitive.Attributes[2].CopyContent());
        Assert.Null(primitive.PrimaryColorAttributeIndex);
        Assert.All(primitive.Vertices, static vertex => Assert.Equal(Vector4.One, vertex.Color));
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(document));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(document));
    }

    /// <summary>Retaining vertex channels does not admit unlowered source topology or implicit color interpretation.</summary>
    /// <param name="field">The independent source declaration requiring explicit lowering.</param>
    /// <param name="pose">Whether pre-facing pose admission is selected.</param>
    [Theory]
    [InlineData("faces", false)]
    [InlineData("faces", true)]
    [InlineData("points", false)]
    [InlineData("points", true)]
    [InlineData("purpose", false)]
    [InlineData("purpose", true)]
    [InlineData("normal-provenance", false)]
    [InlineData("normal-provenance", true)]
    [InlineData("primary-color", false)]
    [InlineData("primary-color", true)]
    public void OtherSourceDeclarationsStillRequireLowering(string field, bool pose)
    {
        var channel = field == "primary-color"
            ? new SceneAttributeStream("authored color", "source.color", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 3, 3, new byte[9], true)
            : new SceneAttributeStream("flag", "source.flag", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 3, new byte[3]);
        var primitive = new ScenePrimitive("triangle", Vertices(), [0, 1, 2])
        {
            Attributes = [channel],
            Faces = field == "faces" ? new SceneFaceList([3], [0, 1, 2]) : null,
            PointIndices = field == "points" ? new ScenePointIndices(3, [0, 1, 2]) : null,
            Purpose = field == "purpose" ? ScenePrimitivePurpose.Collision : ScenePrimitivePurpose.Render,
            NormalProvenance = field == "normal-provenance"
                ? new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
                : null,
            PrimaryColorAttributeIndex = field == "primary-color" ? 0 : null
        };
        var document = Document(primitive);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() => Validate(document, pose, TestContext.Current.CancellationToken));
    }

    /// <summary>Both profiles retain exact vertex-count and finite-value checks before returning a usable scene.</summary>
    /// <param name="pose">Whether pre-facing pose admission is selected.</param>
    /// <param name="nonfinite">Whether storage contains NaN rather than an incorrect tuple count.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MalformedCountsAndFloatingValuesRemainRejected(bool pose, bool nonfinite)
    {
        var bytes = new byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(bytes, float.NaN);
        var channel = nonfinite
            ? new SceneAttributeStream("value", "source.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.Float32, 1, 3, bytes)
            : new SceneAttributeStream("value", "source.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 2, new byte[2]);
        var document = Document(new ScenePrimitive("triangle", Vertices(), [0, 1, 2]) { Attributes = [channel] });

        Assert.Throws<InvalidDataException>(() => Validate(document, pose, TestContext.Current.CancellationToken));
    }

    /// <summary>Caller cancellation remains visible without changing the channel data or returning a partial result.</summary>
    /// <param name="pose">Whether pre-facing pose admission is selected.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreCanceledAdmissionRetainsTheOriginalToken(bool pose)
    {
        var document = Document(new ScenePrimitive("triangle", Vertices(), [0, 1, 2]));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var failure = Assert.Throws<OperationCanceledException>(() => Validate(document, pose, canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Invokes one of the two new profiles without changing the source or its owner.</summary>
    /// <param name="document">The complete immutable fixture.</param>
    /// <param name="pose">Selects existing pose rather than ordinary scene admission.</param>
    /// <param name="token">The original cancellation token.</param>
    private static void Validate(ModelDocument document, bool pose, CancellationToken token)
    {
        if (pose)
        {
            SceneValidation.ValidatePoseWithVertexAttributes(document, token);
        }
        else
        {
            SceneValidation.ValidateWithVertexAttributes(document, token);
        }
    }

    /// <summary>Creates three finite vertices without inferring a source channel's interpretation.</summary>
    /// <returns>A valid triangle with unchanged normalized-field defaults.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Places one primitive in a complete document with no material, skin or coordinate conversions.</summary>
    /// <param name="primitive">The exact source primitive retained by the fixture.</param>
    /// <returns>A complete immutable model suitable for either validation profile.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("fixture", "vertex attributes", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])], [], [], []);
    }
}
