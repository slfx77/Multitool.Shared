namespace Slfx77.Multitool.Media.Playback;

/// <summary>One independently owned raw decoded packet paired with its verified exact timing metadata.</summary>
/// <param name="Metadata">The admitted integer timing, raw size and SHA256 association.</param>
/// <param name="Bytes">Exactly one verified raw packet; ownership passes to the consuming decoder.</param>
internal sealed record FfmpegDecodedPacket(FfmpegFrameHashPacket Metadata, byte[] Bytes);
