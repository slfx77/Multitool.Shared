using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source-image ownership, declared conversions and the structural/legacy interpretation boundary.</summary>
public sealed class SceneImageSourceTests
{
    private static readonly int[] RepeatedInputIndices = [0, 0];

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aGZkAAAAASUVORK5CYII=");

    /// <summary>Original format and channels survive a separate standard payload and an unbaked display interpretation.</summary>
    [Fact]
    public void OriginalStandardAndDisplayStateRemainIndependent()
    {
        var original = new SceneImagePayload("DDX", [0x33, 0x58, 0x44, 0x4f]);
        var descriptor = new SceneTextureDescriptor(4, 4, bitsPerPixel: 8, channels: SceneTextureChannels.Rg,
            compression: "BC5", pixelFormatNamespace: "Xenos", pixelFormatCode: "0x71", layout: "tiled");
        var standard = new SceneStandardImagePayload(new SceneImagePayload("DDS", [1, 2, 3]),
            new SceneTextureDescriptor(4, 4, channels: SceneTextureChannels.Rg, compression: "BC5", layout: "linear"),
            "exact block relayout", "synthetic reader admission evidence");
        var transform =
            new SceneNormalZReconstruction(provenance: SceneValueProvenance.ReverseEngineered, evidence: "fixture");
        SceneImageDisplayTransform[] transforms = [transform];
        var location = new SceneSourceLocation("archive-entry", "texture", 9, 4);
        var source = new SceneImageSource("DDX", descriptor, original, location, standard, transforms,
            origin: SceneImageOrigin.PlatformCompanion);
        transforms[0] = new SceneNormalZReconstruction(true);

        Assert.Same(original, source.Original);
        Assert.Same(descriptor, source.Descriptor);
        Assert.Same(standard, source.StandardPayload);
        Assert.Same(transform, Assert.Single(source.DisplayTransforms));
        Assert.Same(location, source.Location);
        Assert.Equal(SceneImageOrigin.PlatformCompanion, source.Origin);
        Assert.Equal(SceneTextureChannels.Rg, source.Descriptor.Channels);
        Assert.Equal("tiled", source.Descriptor.Layout);
        Assert.NotNull(source.StandardPayload);
        Assert.NotNull(source.Original);
        Assert.Equal("linear", source.StandardPayload.Descriptor.Layout);
        Assert.NotEqual(source.Original.Sha256, source.StandardPayload.Payload.Sha256);
    }

    /// <summary>Lossless declarations cannot conceal a crop, a dropped level or fabricated replacement for a missing level.</summary>
    [Fact]
    public void StandardPayloadRejectsKnownDimensionAndMipLosses()
    {
        var descriptor = new SceneTextureDescriptor(4, 4, mipLevels:
        [
            new SceneTextureMip(0, SceneTextureMipPresence.Authored, 4, 4),
            new SceneTextureMip(1, SceneTextureMipPresence.Missing, 2, 2)
        ]);
        var original = new SceneImagePayload("DDX", [1]);
        var standardBytes = new SceneImagePayload("DDS", [2]);

        // <summary>Wraps the captured candidate DDS bytes with a requested descriptor and literal relayout evidence for structural-loss admission checks.</summary>
        // <param name="result">The candidate descriptor whose dimensions and mip declarations are tested.</param>
        // <returns>The standard-payload candidate, without changing the original source descriptor.</returns>
        SceneStandardImagePayload Standard(SceneTextureDescriptor result)
        {
            return new SceneStandardImagePayload(standardBytes, result, "relayout", "fixture");
        }

        Assert.Throws<ArgumentException>(() => new SceneImageSource("DDX", descriptor, original,
            standardPayload: Standard(new SceneTextureDescriptor(2, 2))));
        Assert.Throws<ArgumentException>(() => new SceneImageSource("DDX", descriptor, original,
            standardPayload: Standard(new SceneTextureDescriptor(4, 4))));
        Assert.Throws<ArgumentException>(() => new SceneImageSource("DDX", descriptor, original,
            standardPayload: Standard(new SceneTextureDescriptor(4, 4, mipLevels:
            [
                new SceneTextureMip(0, SceneTextureMipPresence.Authored, 4, 4),
                new SceneTextureMip(1, SceneTextureMipPresence.Authored, 2, 2)
            ]))));
        Assert.Throws<ArgumentException>(() =>
            new SceneStandardImagePayload(standardBytes, descriptor, "relayout", " "));
    }

    /// <summary>Recovery bytes and their loss counters remain separate from both original data and lossless claims.</summary>
    [Fact]
    public void RecoveryRetainsOriginalAndProducedBytes()
    {
        var original = new SceneImagePayload("DDX", [9, 8, 7]);
        var recovered = new SceneImagePayload("PNG", Png);
        var derivation = new SceneImageDerivation("ddx-recovery", [], "{\"missingBlocks\":3}",
            "Three source blocks were unavailable.", recovered, new SceneTextureDescriptor(1, 1));
        var source = new SceneImageSource("DDX", new SceneTextureDescriptor(1, 1), original, derivation: derivation);

        SceneValidation.ValidateStructure(Document(new SceneImage("damaged", source)),
            TestContext.Current.CancellationToken);
        Assert.Same(original, source.Original);
        Assert.Null(source.StandardPayload);
        Assert.Same(recovered, source.Derivation!.Payload);
        Assert.Equal("{\"missingBlocks\":3}", source.Derivation.DetailsJson);
        Assert.Throws<ArgumentException>(() => new SceneImageDerivation("recovery", [], payload: recovered));
        Assert.Throws<ArgumentException>(() =>
            new SceneImageDerivation("recovery", [], descriptor: new SceneTextureDescriptor()));
    }

    /// <summary>Source bytes cannot reach a PNG-only writer or evaluator merely because their container is named PNG.</summary>
    /// <param name="container">A native or ordinary image container retained as exact source state.</param>
    [Theory]
    [InlineData("DDS")]
    [InlineData("PNG")]
    public void SourceImagesRequireExplicitLowering(string container)
    {
        var image = SourceImage(container);
        var document = Document(image);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => image.CopyContent());
        Assert.Equal(0, image.ByteLength);
        Assert.NotNull(image.Source!.Original);
    }

    /// <summary>Missing files and newly produced images have distinct explicit representations.</summary>
    [Fact]
    public void MissingAndDerivedImagesDoNotInventOriginalBytes()
    {
        var missing = new SceneImageSource("DDS", new SceneTextureDescriptor(), null,
            missingReason: "Companion not found.");
        Assert.Null(missing.Original);
        Assert.Equal("Companion not found.", missing.MissingReason);
        Assert.ThrowsAny<ArgumentException>(() => new SceneImageSource("DDS", new SceneTextureDescriptor(), null));
        var produced = new SceneImageDerivation("constant-image", [], payload: new SceneImagePayload("PNG", Png),
            descriptor: new SceneTextureDescriptor(1, 1));
        var generated = new SceneImageSource("generated", new SceneTextureDescriptor(1, 1), null,
            derivation: produced, origin: SceneImageOrigin.Derived);
        Assert.Null(generated.Original);
        Assert.Null(generated.MissingReason);
        Assert.Same(produced, generated.Derivation);
        SceneValidation.ValidateStructure(
            Document(new SceneImage("missing", missing), new SceneImage("generated", generated)),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Image references preserve repeated operands but reject stale indices and direct or indirect cycles.</summary>
    [Fact]
    public void DerivationReferencesAreScopedAndAcyclic()
    {
        var inputs = new[] { 0, 0 };
        var derived = SourceImage("PNG", new SceneImageDerivation("combine", inputs));
        inputs[0] = 999;
        var document = Document(SourceImage("PNG"), derived, SourceImage("PNG", new SceneImageDerivation("next", [1])));
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(RepeatedInputIndices, derived.Source!.Derivation!.InputImageIndices);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(SourceImage("PNG", new SceneImageDerivation("stale", [1]))),
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(SourceImage("PNG", new SceneImageDerivation("self", [0]))),
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(
            SourceImage("PNG", new SceneImageDerivation("one", [1])),
            SourceImage("PNG", new SceneImageDerivation("two", [0]))), TestContext.Current.CancellationToken));
    }

    /// <summary>Long derivation chains use iterative validation, and caller cancellation takes precedence over graph work.</summary>
    [Fact]
    public void DerivationTraversalDoesNotRecurseAndHonorsCancellation()
    {
        var payload = new SceneImagePayload("PNG", Png);
        var descriptor = new SceneTextureDescriptor(1, 1);
        var images = Enumerable.Range(0, 4096).Select(index => new SceneImage("same", new SceneImageSource("PNG",
            descriptor,
            payload, derivation: index == 4095 ? null : new SceneImageDerivation("link", [index + 1])))).ToArray();
        var document = Document(images);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure =
            Assert.Throws<OperationCanceledException>(() =>
                SceneValidation.ValidateStructure(document, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Declared row limits stop lazy metadata producers and dispose their enumerators.</summary>
    [Fact]
    public void SourceMetadataLimitsDisposeLazyEnumerators()
    {
        var transformRows = 0;
        var transformsDisposed = false;

        // <summary>Yields display transforms indefinitely while counting each row and records enumerator disposal in a finally block.</summary>
        // <returns>The lazy sequence used to verify that metadata admission stops at its limit and disposes the enumerator.</returns>
        IEnumerable<SceneImageDisplayTransform> Transforms()
        {
            try
            {
                while (true)
                {
                    transformRows++;
                    yield return new SceneNormalZReconstruction();
                }
            }
            finally
            {
                transformsDisposed = true;
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneImageSource("PNG", new SceneTextureDescriptor(),
            new SceneImagePayload("PNG", Png), displayTransforms: Transforms()));
        Assert.Equal(SceneImageSource.MaximumDisplayTransforms + 1, transformRows);
        Assert.True(transformsDisposed);

        var inputRows = 0;
        var inputsDisposed = false;

        // <summary>Yields zero-valued input indices indefinitely while counting each row and records enumerator disposal in a finally block.</summary>
        // <returns>The lazy sequence used to verify bounded derivation-input admission and enumerator cleanup.</returns>
        IEnumerable<int> Inputs()
        {
            try
            {
                while (true)
                {
                    inputRows++;
                    yield return 0;
                }
            }
            finally
            {
                inputsDisposed = true;
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneImageDerivation("unbounded", Inputs()));
        Assert.Equal(SceneImageDerivation.MaximumInputs + 1, inputRows);
        Assert.True(inputsDisposed);
    }

    /// <summary>The old PNG constructor preserves bytes and both existing validation paths.</summary>
    [Fact]
    public void LegacyPngRemainsUnchanged()
    {
        var image = new SceneImage("legacy", Png);
        var document = Document(image);
        Assert.Null(image.Source);
        Assert.Equal(Png, image.CopyContent());
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates owned encoded source state without pretending its bytes have undergone format validation.</summary>
    /// <param name="container">The declared source family.</param>
    /// <param name="derivation">Optional reference graph.</param>
    /// <returns>A source image whose strict interpretation requires explicit lowering.</returns>
    private static SceneImage SourceImage(string container, SceneImageDerivation? derivation = null)
    {
        return new SceneImage("source", new SceneImageSource(container, new SceneTextureDescriptor(1, 1),
            new SceneImagePayload(container, Png), derivation: derivation));
    }

    /// <summary>Places exact images into an otherwise valid untextured triangle document.</summary>
    /// <param name="images">The image domain, including unreferenced images that must still validate.</param>
    /// <returns>A small complete model with immutable source images.</returns>
    private static ModelDocument Document(params SceneImage[] images)
    {
        var triangle = ScenePoseTestScenes.Single();
        return new ModelDocument("fixture", "images", triangle.Scenes, triangle.Nodes, triangle.Meshes, images: images);
    }
}
