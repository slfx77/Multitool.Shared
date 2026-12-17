// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Inspection;

/// <summary>Checks exact payload token boundaries in all surrounding JSON writer contexts.</summary>
public sealed class ModelDumpPayloadPlaceholderTests
{
    /// <summary>
    ///     Cancellation and callback failures after a committed span preserve the original exception and borrowed
    ///     destination.
    /// </summary>
    [Fact]
    public void PayloadPlaceholderCallbackFailureAndMidwriteCancellationLeaveOutputOpen()
    {
        var payload = new SceneImagePayload("source", [0, 1, 2]);
        var image = new SceneImage("source", new SceneImageSource("source", new SceneTextureDescriptor(), payload));
        var document = new ModelDocument("source", "callback", [], [], [], images: [image, image]);
        using var failedOutput = new MemoryStream();
        var sentinel = new InvalidOperationException("callback sentinel");
        var failure = Assert.Throws<InvalidOperationException>(() =>
            ModelDocumentJsonWriter.WriteWithImagePayloadPlaceholders(
                failedOutput, document, (_, _) => throw sentinel, TestContext.Current.CancellationToken));
        Assert.Same(sentinel, failure);
        Assert.True(failedOutput.CanWrite);
        Assert.True(failedOutput.Length > 0);
        using var cancellation = new CancellationTokenSource();
        using var canceledOutput = new MemoryStream();
        var callbacks = 0;
        var canceled = Assert.Throws<OperationCanceledException>(() =>
            ModelDocumentJsonWriter.WriteWithImagePayloadPlaceholders(
                canceledOutput, document, (_, _) =>
                {
                    callbacks++;
                    cancellation.Cancel();
                }, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(1, callbacks);
        Assert.True(canceledOutput.CanWrite);
        Assert.True(canceledOutput.Length > 0);
    }

    /// <summary>
    ///     Adjacent array values, nested properties and unrelated nulls keep their original punctuation and byte
    ///     encoding.
    /// </summary>
    [Fact]
    public void PayloadPlaceholdersReplayExactArrayAndObjectValueContexts()
    {
        var payload = new SceneImagePayload("source\"\\\n" + (char)0xD800, [0, 1, 127, 255]);
        using var ordinary = new MemoryStream();
        using var skeleton = new MemoryStream();
        var offsets = new List<long>();
        Write(ordinary, null);
        Write(skeleton, (value, offset) =>
        {
            Assert.Same(payload, value);
            // The callback observes committed destination bytes, including any preceding comma/colon.
            Assert.Equal("null"u8.ToArray(), skeleton.ToArray().AsSpan((int)offset, 4).ToArray());
            offsets.Add(offset);
        });
        Assert.Equal(3, offsets.Count);
        using var fragment = new MemoryStream();
        ModelDocumentJsonWriter.WriteImagePayload(fragment, payload, TestContext.Current.CancellationToken);
        var structure = skeleton.ToArray();
        using var replay = new MemoryStream();
        var position = 0;
        foreach (var offset in offsets)
        {
            replay.Write(structure.AsSpan(position, (int)offset - position));
            replay.Write(fragment.ToArray());
            position = (int)offset + 4;
        }

        replay.Write(structure.AsSpan(position));
        Assert.Equal(ordinary.ToArray(), replay.ToArray());
        Assert.True(ordinary.CanWrite && skeleton.CanWrite && fragment.CanWrite);

        void Write(Stream output, Action<SceneImagePayload, long>? placeholder)
        {
            var token = TestContext.Current.CancellationToken;
            using var buffered = new ModelDumpBufferedStream(output, token);
            using var session = new ModelDumpJsonSession(token, placeholder, buffered.Complete);
            using var writer = new Utf8JsonWriter(buffered, new JsonWriterOptions { MaxDepth = 128 });
            writer.WriteStartArray();
            writer.WriteNullValue();
            session.WriteValue(writer, payload);
            session.WriteValue(writer, payload);
            writer.WriteStartObject();
            writer.WriteNull("unrelated");
            writer.WritePropertyName("nested");
            session.WriteValue(writer, payload);
            writer.WriteEndObject();
            writer.WriteNullValue();
            writer.WriteEndArray();
            writer.Flush();
            buffered.Complete();
        }
    }
}
