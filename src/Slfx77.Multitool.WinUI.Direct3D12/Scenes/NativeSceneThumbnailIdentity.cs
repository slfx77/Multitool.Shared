using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Combines source identity with the shared renderer revision and exact common capture inputs.</summary>
/// <remarks>
///     Adapters still identify selected scenes, source/companion bytes, appearance resolution and
///     custom framing and application program revisions. Delegate identity, localized labels and session generations are
///     never hashed.
///     Normal conditioning and display filtering can change successful pixels. Distance-filtered recipes also
///     include retained-pixel and texture limits because those budgets can select optional display mip levels.
///     Other allocation limits only govern admission and do not invalidate successfully rendered artwork.
/// </remarks>
internal static class NativeSceneThumbnailIdentity
{
    /// <summary>Changes when shared sampling, geometry preparation, materials, shaders or capture output change pixels.</summary>
    /// <remarks>
    ///     Includes authored visibility, view-depth ordering, sample-preserving transmission,
    ///     four-sample edges, derivative-smoothed cutouts when supported, and the explicit whole-scene color domain.
    ///     Renderer changes invalidate all consumers here; they do not depend on application recipe revisions.
    /// </remarks>
    private const string RendererRevision = "shared-native-scene-thumbnail-v14";

    /// <summary>Leaves bounded space for the source digest, revision and fixed scalar capture state.</summary>
    private const int FixedAllowance = 640;

    /// <summary>Bounds the optional encoded-blend digest without reducing undeclared recipes' layer allowance.</summary>
    private const int DisplayBlendsAllowance = 72;

    /// <summary>Each ordered layer contributes its original index, time and weight as three four-byte fields.</summary>
    private const int LayerBytes = 12;

    /// <summary>Bounds the optional framing-policy string and exact Float64 ratio without changing legacy identity limits.</summary>
    private const int FramingAllowance = 64;

    /// <summary>Bounds the optional layer-state tag and its SHA-256 digest; requests without layer states add nothing.</summary>
    private const int LayerVisibilityAllowance = 64;

    /// <summary>Hashes a complete bounded capture recipe, or disables persistence when it cannot identify all its pixels.</summary>
    /// <param name="key">The adapter's complete source, scene, companion and custom recipe digest.</param>
    /// <param name="request">Immutable capture state; custom callbacks are identified by the adapter without invocation.</param>
    /// <param name="cancellationToken">Cancellation before allocation, during layer encoding and before publishing the digest.</param>
    /// <returns>A stable storage key, or null for an enabled collision overlay or an unbounded layer identity.</returns>
    /// <exception cref="ArgumentNullException">The source key or request is null.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before the complete identity was published.</exception>
    /// <remarks>
    ///     Time and temporary space are O(layers), bounded by the common 64 KiB identity ceiling.
    ///     No source, cache, callback, native device or background task is opened while calculating identity.
    /// </remarks>
    internal static ThumbnailCacheKey? Create(ThumbnailCacheKey key, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(request);
        NativeSceneColorPolicy.ValidateCapture(request);
        cancellationToken.ThrowIfCancellationRequested();
        // A caller's scene recipe does not necessarily identify the optional collision geometry and color runs.
        if (request.ShowCollisionOverlay)
        {
            return null;
        }

        var layers = request.AnimationLayers;
        var count = layers?.Count ?? 0;
        var allowance = FixedAllowance + (request.Appearance.PreferredAspectRatio is null ? 0 : FramingAllowance) +
                        (request.DisplayBlendsDigest is null ? 0 : DisplayBlendsAllowance) +
                        (request.LayerVisibility is null ? 0 : LayerVisibilityAllowance);
        if (count > (ThumbnailCacheKey.MaximumIdentityBytes - allowance) / LayerBytes)
        {
            return null;
        }

        using var identity = new MemoryStream(allowance + count * LayerBytes);
        using (var writer = new BinaryWriter(identity, Encoding.UTF8, true))
        {
            writer.Write(RendererRevision);
            writer.Write(key.Digest);
            writer.Write(request.Width);
            writer.Write(request.Height);
            var appearance = request.Appearance;
            if (appearance.PreferredAspectRatio is { } aspect)
            {
                writer.Write("preferred-aspect-integer-fit-v1");
                writer.Write(aspect);
            }

            WriteVector(writer, appearance.Camera.Position);
            WriteVector(writer, appearance.Camera.Forward);
            WriteVector(writer, appearance.Camera.Right);
            WriteVector(writer, appearance.Camera.Up);
            writer.Write(appearance.Lens.IsPerspective);
            writer.Write(appearance.Lens.VerticalExtent);
            writer.Write(appearance.Lens.Near);
            writer.Write(appearance.Lens.Far);
            if (appearance.Lens.IsAuthored)
            {
                writer.Write("authored-uniform-crop-v1");
                writer.Write(appearance.Lens.SourceNear);
                writer.Write(appearance.Lens.SourceFar ?? double.PositiveInfinity);
                writer.Write(appearance.Lens.AuthoredFieldOfViewRadians ?? 0);
                writer.Write(appearance.Lens.AuthoredAspectRatio ?? 0);
                writer.Write(appearance.Lens.AuthoredHorizontalHalfExtent ?? 0);
                writer.Write(appearance.Lens.AuthoredVerticalHalfExtent ?? 0);
            }

            WriteVector(writer, appearance.Background);
            WriteVector(writer, appearance.LightDirection);
            writer.Write(appearance.LightIntensity);
            WriteVector(writer, appearance.Ambient);
            writer.Write(appearance.Wireframe);
            writer.Write(request.BackgroundAlpha);
            writer.Write(request.IgnoreOutputAlpha);
            writer.Write((int)request.ColorDomain);
            writer.Write((int)request.DepthFormat);
            writer.Write(request.DrawScheduleDigest ?? string.Empty);
            writer.Write(request.ApplicationTextureDigest ?? string.Empty);
            writer.Write(request.DisplayBlendsDigest ?? string.Empty);
            writer.Write(request.ClipIndex ?? -1);
            writer.Write(request.TimeSeconds);
            writer.Write(request.LoopClip);
            writer.Write(request.FrameCamera is not null);
            writer.Write(request.MeasureBounds is not null);
            writer.Write(request.FrameFromRestPose);
            writer.Write(request.Preparation.MinimumReciprocalCondition);
            var filtering = request.Preparation.DisplayFiltering;
            writer.Write(filtering.MaximumAnisotropy);
            if (filtering.FiltersDistance)
            {
                writer.Write(request.Preparation.MaximumPixelBytes);
                writer.Write(request.Limits.TextureBytes);
            }

            writer.Write(layers?.Count ?? -1);
            if (layers is not null)
            {
                for (var index = 0; index < layers.Count; index++)
                {
                    if ((index & 255) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    var layer = layers[index];
                    writer.Write(layer.ClipIndex);
                    writer.Write(layer.TimeSeconds);
                    writer.Write(layer.Weight);
                }
            }

            if (request.LayerVisibility is { } states)
            {
                writer.Write("layer-visibility-v1");
                writer.Write(LayerStatesDigest(states, cancellationToken));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = new ThumbnailCacheKey(identity.GetBuffer().AsSpan(0, checked((int)identity.Length)));
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Digests named layer-set states in ordinal identity order, independently of the table's own order.</summary>
    /// <param name="states">The request's copied states by layer-set identity.</param>
    /// <param name="cancellationToken">Cancellation checked while entries are hashed.</param>
    /// <returns>The 32-byte SHA-256 digest of each identity's exact UTF-16 code units and its state.</returns>
    private static byte[] LayerStatesDigest(IReadOnlyDictionary<string, bool> states,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> scalar = stackalloc byte[sizeof(int)];
        var index = 0;
        foreach (var (id, shown) in states.OrderBy(static entry => entry.Key, StringComparer.Ordinal))
        {
            if ((index++ & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            BinaryPrimitives.WriteInt32LittleEndian(scalar, id.Length);
            hash.AppendData(scalar);
            hash.AppendData(MemoryMarshal.AsBytes(id.AsSpan()));
            scalar[0] = shown ? (byte)1 : (byte)0;
            hash.AppendData(scalar[..1]);
        }

        return hash.GetHashAndReset();
    }

    /// <summary>Writes exact finite rendering components independently of locale and display formatting.</summary>
    /// <param name="writer">The bounded identity writer, borrowed until this method returns.</param>
    /// <param name="value">An already validated immutable camera or lighting vector.</param>
    private static void WriteVector(BinaryWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }
}
