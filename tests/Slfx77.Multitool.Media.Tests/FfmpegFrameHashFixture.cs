namespace Slfx77.Multitool.Media.Tests;

/// <summary>Tiny independently generated framehash transcripts with unequal GIF delays and float PCM.</summary>
internal static class FfmpegFrameHashFixture
{
    internal const string RedHash = "fec0f57de0b19bc7dacb5b0fc3de7b56fc68dfdbeeebc8f9f4c506bf6e821c77";
    internal const string BlueHash = "40ec232d5d5d799b4ef08c2459b1109491948123c89ebf704636d85aede601d6";

    internal const string VideoHeader = """
                                        #format: frame checksums
                                        #version: 2
                                        #hash: SHA256
                                        #software: Lavf63.1.101
                                        #tb 0: 1/100
                                        #media_type 0: video
                                        #codec_id 0: rawvideo
                                        #dimensions 0: 4x4
                                        #sar 0: 0/1
                                        #stream#, dts,        pts, duration,     size, hash
                                        """ + "\n";

    internal const string AudioHeader = """
                                        #format: frame checksums
                                        #version: 2
                                        #hash: SHA256
                                        #software: Lavf63.1.101
                                        #tb 0: 1/8000
                                        #media_type 0: audio
                                        #codec_id 0: pcm_f32le
                                        #sample_rate 0: 8000
                                        #channel_layout_name 0: mono
                                        #stream#, dts,        pts, duration,     size, hash
                                        """ + "\n";

    internal const string RedPacket = "0, 0, 0, 10, 64, " + RedHash + "\n";
    internal const string BluePacket = "0, 10, 10, 70, 64, " + BlueHash + "\n";

    /// <summary>Creates the known four-by-four opaque primary-color RGBA payload independently of parser output.</summary>
    /// <param name="red">True selects the first red GIF frame; false selects the final blue frame.</param>
    /// <returns>Exactly 64 owned pixel bytes.</returns>
    internal static byte[] Pixels(bool red)
    {
        var bytes = new byte[64];
        for (var index = 0; index < bytes.Length; index += 4)
        {
            bytes[index + (red ? 0 : 2)] = 255;
            bytes[index + 3] = 255;
        }

        return bytes;
    }
}
