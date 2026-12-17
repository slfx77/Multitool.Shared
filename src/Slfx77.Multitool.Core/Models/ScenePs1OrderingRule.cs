// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     How one PlayStation build placed a face in its ordering table, and how a PS1 GPU route turns that place into a
///     depth key so a strictly-less depth test keeps the face the console's painter leaves on top.
/// </summary>
/// <remarks>
///     <para>
///         The console sorts every face into one of <see cref="EntryCount" /> entries by its corner depth
///         (<see cref="CornerDepth" />) plus its bias, shifted right by <see cref="EntryShift" />; it paints the entries
///         far to near, and within an entry the later submission first. A face's key is its entry above
///         <see cref="RankBits" /> bits, then its submission rank: the face with the smaller key is painted later and
///         covers the other. <see cref="Depth" /> maps a key to a normal depth below one whose order is the key's.
///     </para>
///     <para>
///         A face whose biased depth passes the table's reach (<see cref="TableReach" />) shares the console's last
///         entry, where the game's camera never leaves such faces in view. A viewer's camera can stand outside the
///         level, and one shared entry would then paint the whole level by submission alone, so such a face takes one of
///         <see cref="FarEntries" /> entries behind the table by the logarithm of its depth
///         (<see cref="FarEntriesPerDoubling" /> per doubling); zero far entries keeps the console's single last
///         entry. A sky face sits at <see cref="BackgroundDepth" />; when that is the console's last entry, where the
///         sky is painted first, it takes <see cref="BackgroundEntry" />, behind every far entry. Within the table's
///         reach every key is the console's.
///     </para>
///     <para>
///         Ported from owned NeversoftMultitool code (PsxSceneOrdering, PsxOrderingTable); see ScenePs1Gpu.NOTICE.md.
///         Value equality lets primitives of one document share a rule without sharing an instance.
///     </para>
/// </remarks>
public sealed record ScenePs1OrderingRule
{
    /// <summary>The rank bits of a key; the entry sits above them.</summary>
    public const int RankBits = 17;

    /// <summary>One past the largest rank a key holds.</summary>
    public const int RankLimit = 1 << RankBits;

    /// <summary>The largest entry whose key's depth stays below one.</summary>
    public const int MaximumEntry = (int)((OneBits - 1 - SmallestNormalBits) >> RankBits);

    /// <summary>The largest bias magnitude, in raw depth units, so biased depths stay exact in single precision.</summary>
    public const int MaximumBias = 1 << 20;

    /// <summary>The ordering-table entries of the builds on hand.</summary>
    public const int ConsoleEntryCount = 4096;

    /// <summary>The raw depth units one entry spans in the builds on hand, as a shift.</summary>
    public const int ConsoleEntryShift = 2;

    /// <summary>The depth the background vertex routine of the builds on hand stores for every sky vertex.</summary>
    public const int ConsoleBackgroundDepth = 0x7FFF;

    // Every key maps above the smallest normal float, so no depth is denormal, and below one.
    private const uint SmallestNormalBits = 0x00800000;
    private const uint OneBits = 0x3F800000;

    /// <summary>Retains a rule.</summary>
    /// <param name="rule">The provenance of the consumer's reading of the build.</param>
    /// <param name="depthScale">The raw depth units per document unit (the level's translation divisor).</param>
    /// <param name="negativeDepth">Where a negative biased depth goes.</param>
    /// <param name="cornerDepth">Which corner depths decide the entry.</param>
    /// <param name="entryCount">The table's entries.</param>
    /// <param name="entryShift">The right shift from a biased depth to its entry.</param>
    /// <param name="backgroundDepth">The depth of every sky corner.</param>
    /// <param name="farEntries">The entries behind the table for faces past its reach; zero keeps the console's last.</param>
    /// <param name="farEntriesPerDoubling">The far entries one doubling of depth spans.</param>
    /// <param name="backgroundEntry">
    ///     The entry of a sky face in the console's last entry; null takes <paramref name="entryCount" /> plus
    ///     <paramref name="farEntries" />, the first entry behind every far one.
    /// </param>
    /// <exception cref="ArgumentNullException">The provenance is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is undefined, not finite or outside the key's range.</exception>
    public ScenePs1OrderingRule(SceneMaterialRule rule, float depthScale, ScenePs1OrderingNegativeDepth negativeDepth,
        ScenePs1OrderingCornerDepth cornerDepth = ScenePs1OrderingCornerDepth.FarthestCorner,
        int entryCount = ConsoleEntryCount, int entryShift = ConsoleEntryShift,
        int backgroundDepth = ConsoleBackgroundDepth, int farEntries = MaximumEntry - ConsoleEntryCount,
        float farEntriesPerDoubling = 256, int? backgroundEntry = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!float.IsFinite(depthScale) || depthScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depthScale));
        }

        if (!Enum.IsDefined(negativeDepth))
        {
            throw new ArgumentOutOfRangeException(nameof(negativeDepth));
        }

        if (!Enum.IsDefined(cornerDepth))
        {
            throw new ArgumentOutOfRangeException(nameof(cornerDepth));
        }

        if (entryCount < 1 || entryShift is < 0 or > 15 || ((long)entryCount << entryShift) - 1 > short.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(entryCount),
                "The table's reach must stay within a signed halfword depth.");
        }

        if (backgroundDepth is < short.MinValue or > short.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(backgroundDepth));
        }

        if (farEntries < 0 || !float.IsFinite(farEntriesPerDoubling) || farEntriesPerDoubling <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(farEntries));
        }

        var background = backgroundEntry ?? (long)entryCount + farEntries;
        if (background < (long)entryCount + farEntries || background > MaximumEntry)
        {
            throw new ArgumentOutOfRangeException(nameof(backgroundEntry),
                "The sky's entry must lie behind every far entry and keep its key's depth below one.");
        }

        Rule = rule;
        DepthScale = depthScale;
        NegativeDepth = negativeDepth;
        CornerDepth = cornerDepth;
        EntryCount = entryCount;
        EntryShift = entryShift;
        BackgroundDepth = backgroundDepth;
        FarEntries = farEntries;
        FarEntriesPerDoubling = farEntriesPerDoubling;
        BackgroundEntry = (int)background;
    }

    /// <summary>The provenance of the reading.</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>The raw depth units per document unit.</summary>
    public float DepthScale { get; }

    /// <summary>Where a negative biased depth goes.</summary>
    public ScenePs1OrderingNegativeDepth NegativeDepth { get; }

    /// <summary>Which corner depths decide the entry.</summary>
    public ScenePs1OrderingCornerDepth CornerDepth { get; }

    /// <summary>The table's entries.</summary>
    public int EntryCount { get; }

    /// <summary>The right shift from a biased depth to its entry.</summary>
    public int EntryShift { get; }

    /// <summary>The depth of every sky corner.</summary>
    public int BackgroundDepth { get; }

    /// <summary>The entries behind the table for faces past its reach.</summary>
    public int FarEntries { get; }

    /// <summary>The far entries one doubling of depth spans.</summary>
    public float FarEntriesPerDoubling { get; }

    /// <summary>The entry of a sky face in the console's last entry.</summary>
    public int BackgroundEntry { get; }

    /// <summary>The farthest entry of the table.</summary>
    public int LastEntry => EntryCount - 1;

    /// <summary>The largest biased depth that keeps its own entry.</summary>
    public int TableReach => (EntryCount << EntryShift) - 1;

    /// <summary>
    ///     A corner's depth as the GTE leaves it in IR3: its depth along the camera's forward axis in raw units,
    ///     truncated toward minus infinity and saturated to a signed halfword.
    /// </summary>
    /// <param name="rawDepth">The view depth in raw units.</param>
    /// <returns>The depth, -0x8000 to 0x7FFF.</returns>
    public static int SaturatedDepth(double rawDepth)
    {
        return (int)Math.Clamp(Math.Floor(rawDepth), short.MinValue, short.MaxValue);
    }

    /// <summary>The entry the console inserts a face at.</summary>
    /// <param name="depth">The face's saturated depth.</param>
    /// <param name="bias">Its bias in raw units.</param>
    /// <returns>The entry, 0 to <see cref="LastEntry" />.</returns>
    public int Entry(int depth, int bias)
    {
        var biased = (long)depth + bias;
        if (biased < 0)
        {
            return NegativeDepth == ScenePs1OrderingNegativeDepth.FirstEntry ? 0 : LastEntry;
        }

        return (int)(Math.Min(biased, TableReach) >> EntryShift);
    }

    /// <summary>The entry behind the table of a biased depth past its reach.</summary>
    /// <param name="biased">The face's farthest corner depth plus its bias, over <see cref="TableReach" />.</param>
    /// <returns>An entry from <see cref="EntryCount" /> on, at most the last far entry.</returns>
    public int FarEntry(float biased)
    {
        return (int)(EntryCount + MathF.Min(FarEntries - 1,
            MathF.Floor(MathF.Log2(biased / (TableReach + 1)) * FarEntriesPerDoubling)));
    }

    /// <summary>Computes the key a PS1 GPU route's pixel stage computes for one face.</summary>
    /// <param name="corners">The face's four corners, x, y, z each, in its primitive's vertex space.</param>
    /// <param name="world">The placing node's world matrix.</param>
    /// <param name="bias">The face's bias in raw units.</param>
    /// <param name="rank">The face's submission rank.</param>
    /// <param name="background">Whether the face is drawn by a sky node.</param>
    /// <param name="eye">The camera position in the world.</param>
    /// <param name="forward">The camera's unit forward axis.</param>
    /// <returns>The entry above <see cref="RankBits" />, then the rank.</returns>
    /// <exception cref="ArgumentException">The corners are not twelve values.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The rank is outside the key.</exception>
    public uint Key(ReadOnlySpan<float> corners, Matrix4x4 world, int bias, int rank, bool background, Vector3 eye,
        Vector3 forward)
    {
        if (corners.Length != ScenePs1Ordering.CornerValues)
        {
            throw new ArgumentException("A face has four corners of three values.", nameof(corners));
        }

        if ((uint)rank >= RankLimit)
        {
            throw new ArgumentOutOfRangeException(nameof(rank));
        }

        if (background)
        {
            var entry = Entry(BackgroundDepth, bias);
            return (uint)(entry == LastEntry ? BackgroundEntry : entry) << RankBits | (uint)rank;
        }

        var reach = float.MinValue;
        for (var corner = 0; corner < 4; corner++)
        {
            var placed = Vector3.Transform(
                new Vector3(corners[corner * 3], corners[corner * 3 + 1], corners[corner * 3 + 2]), world);
            reach = MathF.Max(reach, MathF.Floor(Vector3.Dot(placed - eye, forward) * DepthScale));
        }

        var depth = SaturatedDepth(reach);
        var far = FarEntries != 0 && depth + bias >= 0 && reach + bias > TableReach;
        return (uint)(far ? FarEntry(reach + bias) : Entry(depth, bias)) << RankBits | (uint)rank;
    }

    /// <summary>The depth value of a key: increasing with the key, normal, and below one.</summary>
    /// <param name="key">An entry and rank from <see cref="Key" />.</param>
    /// <returns>The value a PS1 GPU route writes as the pixel's depth.</returns>
    public static float Depth(uint key)
    {
        return BitConverter.UInt32BitsToSingle(SmallestNormalBits + key);
    }
}
