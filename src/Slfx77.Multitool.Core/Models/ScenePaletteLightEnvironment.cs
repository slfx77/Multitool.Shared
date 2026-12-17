// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Everything palette light programs read per presentation: tables, palettes, lights, scalars and states.</summary>
/// <remarks>
///     <para>
///         Built off the UI thread by the consumer and handed to the route factory. Programs name its entries by id. A
///         new environment needs a new presentation; a state switch happens inside one. <see cref="EngineFromWorld" />
///         maps the composed document's world space (row vectors, as <see cref="Vector3.Transform(Vector3, Matrix4x4)" />)
///         to the engine's frame and units; it must be a similarity (an orthogonal matrix times one positive scale plus
///         a translation), so view depth maps by <see cref="EngineScale" />.
///     </para>
///     <para>
///         <see cref="Images" /> holds the decoded index image of every programmed base PNG by its SHA-256, so the route
///         never decodes on the render thread. <see cref="Digest" /> is a SHA-256 of a canonical serialization of every
///         member (images by digest), which capture receipts record beside <see cref="Revision" />.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightEnvironment
{
    /// <summary>The most states.</summary>
    public const int MaximumStates = 8;

    /// <summary>The most tables, palettes and light sets each.</summary>
    public const int MaximumEntries = 4096;

    /// <summary>The most placement records, the composer's own placement bound.</summary>
    public const int MaximumPlacements = 4096;

    /// <summary>The most table bytes in one environment.</summary>
    public const long MaximumTableBytes = 32L * 1024 * 1024;

    private readonly Dictionary<string, ScenePaletteLightPalette> _palettes;
    private readonly Dictionary<(ulong, int), ScenePaletteLightPlacement> _placements;
    private readonly Dictionary<string, ScenePaletteLightSet> _sets;

    private readonly Dictionary<string, ScenePaletteLightTable> _tables;

    /// <summary>Retains an environment, checks its structure and computes its digest.</summary>
    /// <param name="id">The nonblank environment id programs name.</param>
    /// <param name="engineFromWorld">The similarity from world to engine frame and units.</param>
    /// <param name="states">One to eight states; the first is the default.</param>
    /// <param name="tables">Tables with distinct ids.</param>
    /// <param name="palettes">Palettes with distinct ids.</param>
    /// <param name="lightSets">Light sets with distinct ids.</param>
    /// <param name="scalars">Default scalar values by id.</param>
    /// <param name="stateSelector">The optional per-frame state selector.</param>
    /// <param name="placements">Placement records with distinct (instance id, ordinal) identities.</param>
    /// <param name="images">Decoded index images, keyed by their PNG's SHA-256.</param>
    /// <param name="revision">The consumer's nonblank revision of the mapping that built this environment.</param>
    /// <param name="depthScale">
    ///     The optional view-space depth scale the vertex stage applies, or null for none; its art map, when it has
    ///     one, names an image of <paramref name="images" />.
    /// </param>
    /// <exception cref="ArgumentException">An id repeats, a reference does not resolve or a bound is exceeded.</exception>
    /// <exception cref="ArgumentNullException">A collection is null.</exception>
    public ScenePaletteLightEnvironment(string id, Matrix4x4 engineFromWorld,
        IEnumerable<ScenePaletteLightState> states, IEnumerable<ScenePaletteLightTable>? tables = null,
        IEnumerable<ScenePaletteLightPalette>? palettes = null, IEnumerable<ScenePaletteLightSet>? lightSets = null,
        IReadOnlyDictionary<string, long>? scalars = null, ScenePaletteLightStateSelector? stateSelector = null,
        IEnumerable<ScenePaletteLightPlacement>? placements = null,
        IEnumerable<ScenePaletteIndexImage>? images = null, string revision = "1",
        ScenePaletteLightDepthScale? depthScale = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentException.ThrowIfNullOrWhiteSpace(revision);
        EngineScale = SimilarityScale(engineFromWorld);
        var stateList = states.Take(MaximumStates + 1).ToArray();
        if (stateList.Length is < 1 or > MaximumStates || stateList.Any(static state => state is null))
        {
            throw new ArgumentException("An environment has one to eight non-null states.", nameof(states));
        }

        if (stateList.Select(static state => state.Id).Distinct(StringComparer.Ordinal).Count() != stateList.Length)
        {
            throw new ArgumentException("State ids repeat.", nameof(states));
        }

        _tables = Index(tables, static table => table.Id, nameof(tables));
        _palettes = Index(palettes, static palette => palette.Id, nameof(palettes));
        _sets = Index(lightSets, static set => set.Id, nameof(lightSets));
        if (_tables.Values.Sum(static table => (long)table.Content.ByteLength) > MaximumTableBytes)
        {
            throw new ArgumentException("The environment's tables exceed 32 MiB.", nameof(tables));
        }

        var scalarCopy = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var (key, value) in scalars ?? new Dictionary<string, long>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key, nameof(scalars));
            scalarCopy.Add(key, value);
        }

        if (stateSelector is not null && stateList.All(state => state.Id != stateSelector.State))
        {
            throw new ArgumentException("The state selector names an unknown state.", nameof(stateSelector));
        }

        foreach (var state in stateList)
        {
            foreach (var replacement in state.Tables.Values)
            {
                if (!_tables.ContainsKey(replacement))
                {
                    throw new ArgumentException($"State {state.Id} substitutes the unknown table {replacement}.",
                        nameof(states));
                }
            }
        }

        _placements = new Dictionary<(ulong, int), ScenePaletteLightPlacement>();
        foreach (var placement in placements ?? [])
        {
            ArgumentNullException.ThrowIfNull(placement, nameof(placements));
            if (!_placements.TryAdd((placement.InstanceId, placement.Ordinal), placement))
            {
                throw new ArgumentException("A placement identity (instance id, ordinal) repeats.",
                    nameof(placements));
            }

            if (_placements.Count > MaximumPlacements)
            {
                throw new ArgumentException("An environment holds at most 4,096 placement records.",
                    nameof(placements));
            }
        }

        var imageCopy = new SortedDictionary<string, ScenePaletteIndexImage>(StringComparer.Ordinal);
        foreach (var image in images ?? [])
        {
            ArgumentNullException.ThrowIfNull(image, nameof(images));
            imageCopy.TryAdd(image.PngSha256, image);
        }

        Id = id;
        EngineFromWorld = engineFromWorld;
        States = Array.AsReadOnly(stateList);
        Tables = Array.AsReadOnly(_tables.Values.OrderBy(static table => table.Id, StringComparer.Ordinal).ToArray());
        Palettes = Array.AsReadOnly(_palettes.Values.OrderBy(static palette => palette.Id, StringComparer.Ordinal)
            .ToArray());
        LightSets = Array.AsReadOnly(_sets.Values.OrderBy(static set => set.Id, StringComparer.Ordinal).ToArray());
        Scalars = new ReadOnlyDictionary<string, long>(scalarCopy);
        StateSelector = stateSelector;
        Placements = Array.AsReadOnly(_placements.Values.OrderBy(static placement => placement.InstanceId)
            .ThenBy(static placement => placement.Ordinal).ToArray());
        if (depthScale?.ArtMap is { } artMap && !imageCopy.ContainsKey(artMap.ImageDigest))
        {
            throw new ArgumentException(
                $"The depth scale's art map names image {artMap.ImageDigest}, which the environment does not hold.",
                nameof(depthScale));
        }

        Images = new ReadOnlyDictionary<string, ScenePaletteIndexImage>(imageCopy);
        Revision = revision;
        DepthScale = depthScale;
        Digest = ComputeDigest();
    }

    /// <summary>The environment id.</summary>
    public string Id { get; }

    /// <summary>The similarity from world to engine frame.</summary>
    public Matrix4x4 EngineFromWorld { get; }

    /// <summary>The similarity's positive scale: one world unit is this many engine units.</summary>
    public double EngineScale { get; }

    /// <summary>The states; the first is the default.</summary>
    public IReadOnlyList<ScenePaletteLightState> States { get; }

    /// <summary>The tables, ordered by id.</summary>
    public IReadOnlyList<ScenePaletteLightTable> Tables { get; }

    /// <summary>The palettes, ordered by id.</summary>
    public IReadOnlyList<ScenePaletteLightPalette> Palettes { get; }

    /// <summary>The light sets, ordered by id.</summary>
    public IReadOnlyList<ScenePaletteLightSet> LightSets { get; }

    /// <summary>The default scalar values.</summary>
    public IReadOnlyDictionary<string, long> Scalars { get; }

    /// <summary>The optional per-frame state selector.</summary>
    public ScenePaletteLightStateSelector? StateSelector { get; }

    /// <summary>The placement records, ordered by instance id and ordinal.</summary>
    public IReadOnlyList<ScenePaletteLightPlacement> Placements { get; }

    /// <summary>The decoded index images by PNG SHA-256.</summary>
    public IReadOnlyDictionary<string, ScenePaletteIndexImage> Images { get; }

    /// <summary>The consumer's revision of the mapping.</summary>
    public string Revision { get; }

    /// <summary>
    ///     The optional view-space depth scale (see <see cref="ScenePaletteLightDepthScale" />), or null.
    /// </summary>
    public ScenePaletteLightDepthScale? DepthScale { get; }

    /// <summary>The lowercase hexadecimal SHA-256 of the canonical serialization.</summary>
    public string Digest { get; }

    /// <summary>Maps a world point to the engine frame.</summary>
    /// <param name="world">The world point.</param>
    /// <returns>The engine point.</returns>
    public Vector3 ToEngine(Vector3 world)
    {
        return Vector3.Transform(world, EngineFromWorld);
    }

    /// <summary>Finds a state's index by id.</summary>
    /// <param name="stateId">The state id.</param>
    /// <returns>The index, or -1.</returns>
    public int StateIndex(string stateId)
    {
        for (var index = 0; index < States.Count; index++)
        {
            if (string.Equals(States[index].Id, stateId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Resolves a scalar in a state.</summary>
    /// <param name="scalarId">The scalar id.</param>
    /// <param name="stateIndex">The state index.</param>
    /// <param name="value">The value when found.</param>
    /// <returns>Whether the scalar resolves.</returns>
    public bool TryGetScalar(string scalarId, int stateIndex, out long value)
    {
        if (States[stateIndex].Scalars.TryGetValue(scalarId, out value))
        {
            return true;
        }

        return Scalars.TryGetValue(scalarId, out value);
    }

    /// <summary>Resolves a table in a state, after the state's substitution.</summary>
    /// <param name="tableId">The program's table id.</param>
    /// <param name="stateIndex">The state index.</param>
    /// <returns>The drawn table, or null.</returns>
    public ScenePaletteLightTable? FindTable(string tableId, int stateIndex)
    {
        var drawn = States[stateIndex].Tables.TryGetValue(tableId, out var replaced) ? replaced : tableId;
        return _tables.GetValueOrDefault(drawn);
    }

    /// <summary>Finds a palette by id.</summary>
    /// <param name="paletteId">The palette id.</param>
    /// <returns>The palette, or null.</returns>
    public ScenePaletteLightPalette? FindPalette(string paletteId)
    {
        return _palettes.GetValueOrDefault(paletteId);
    }

    /// <summary>The overrides a palette shows in a state.</summary>
    /// <param name="palette">The palette.</param>
    /// <param name="stateIndex">The state index.</param>
    /// <returns>The state's replacement overrides, else the palette's own.</returns>
    public IReadOnlyDictionary<int, ScenePaletteEntry> PaletteOverrides(ScenePaletteLightPalette palette,
        int stateIndex)
    {
        ArgumentNullException.ThrowIfNull(palette);
        return States[stateIndex].PaletteOverrides.TryGetValue(palette.Id, out var replaced)
            ? replaced
            : palette.Overrides;
    }

    /// <summary>Finds a light set by id; a set the state disables reads as empty.</summary>
    /// <param name="setId">The set id.</param>
    /// <param name="stateIndex">The state index.</param>
    /// <param name="set">The set when it resolves.</param>
    /// <returns>Whether the id resolves; a disabled set resolves with <paramref name="set" /> null.</returns>
    public bool TryGetLightSet(string setId, int stateIndex, out ScenePaletteLightSet? set)
    {
        if (!_sets.TryGetValue(setId, out var found))
        {
            set = null;
            return false;
        }

        set = States[stateIndex].DisabledLightSets.Contains(setId) ? null : found;
        return true;
    }

    /// <summary>Finds a placement record by its full occurrence identity.</summary>
    /// <param name="instanceId">The world instance id.</param>
    /// <param name="ordinal">The placement ordinal.</param>
    /// <returns>The record, or null.</returns>
    public ScenePaletteLightPlacement? FindPlacement(ulong instanceId, int ordinal)
    {
        return _placements.GetValueOrDefault((instanceId, ordinal));
    }

    /// <summary>Selects the frame's state at the uncorrected eye.</summary>
    /// <param name="eyeWorld">The uncorrected eye in world space.</param>
    /// <returns>The state index.</returns>
    public int SelectState(Vector3 eyeWorld)
    {
        if (StateSelector is null)
        {
            return 0;
        }

        var eye = ToEngine(eyeWorld);
        var coordinate = StateSelector.Axis switch
        {
            ScenePaletteLightAxis.X => eye.X,
            ScenePaletteLightAxis.Y => eye.Y,
            _ => eye.Z
        };
        return coordinate > StateSelector.Height ? StateIndex(StateSelector.State) : 0;
    }

    /// <summary>Returns the positive scale of a similarity, or throws.</summary>
    /// <param name="matrix">The candidate.</param>
    /// <returns>The scale.</returns>
    /// <exception cref="ArgumentException">The matrix is not a finite similarity.</exception>
    private static double SimilarityScale(Matrix4x4 matrix)
    {
        double[,] m =
        {
            { matrix.M11, matrix.M12, matrix.M13 }, { matrix.M21, matrix.M22, matrix.M23 },
            { matrix.M31, matrix.M32, matrix.M33 }
        };
        if (!float.IsFinite(matrix.M41) || !float.IsFinite(matrix.M42) || !float.IsFinite(matrix.M43) ||
            matrix.M14 != 0 || matrix.M24 != 0 || matrix.M34 != 0 || matrix.M44 != 1)
        {
            throw new ArgumentException("EngineFromWorld must be a finite affine matrix.", nameof(matrix));
        }

        var squared = m[0, 0] * m[0, 0] + m[0, 1] * m[0, 1] + m[0, 2] * m[0, 2];
        if (!double.IsFinite(squared) || squared <= 0)
        {
            throw new ArgumentException("EngineFromWorld must have a positive scale.", nameof(matrix));
        }

        for (var row = 0; row < 3; row++)
        {
            for (var other = 0; other < 3; other++)
            {
                var dot = m[row, 0] * m[other, 0] + m[row, 1] * m[other, 1] + m[row, 2] * m[other, 2];
                var expected = row == other ? squared : 0;
                if (!double.IsFinite(dot) || Math.Abs(dot - expected) > squared * 1e-5)
                {
                    throw new ArgumentException("EngineFromWorld must be a similarity: one uniform scale.",
                        nameof(matrix));
                }
            }
        }

        return Math.Sqrt(squared);
    }

    /// <summary>Indexes entries by id, refusing repeats and nulls.</summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="entries">The entries, or null.</param>
    /// <param name="key">The id selector.</param>
    /// <param name="parameterName">The parameter named by a failure.</param>
    /// <returns>The index.</returns>
    private static Dictionary<string, T> Index<T>(IEnumerable<T>? entries, Func<T, string> key,
        string parameterName) where T : class
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var entry in entries ?? [])
        {
            if (entry is null)
            {
                throw new ArgumentException("An entry cannot be null.", parameterName);
            }

            if (!result.TryAdd(key(entry), entry))
            {
                throw new ArgumentException($"The id {key(entry)} repeats.", parameterName);
            }

            if (result.Count > MaximumEntries)
            {
                throw new ArgumentException("An environment holds at most 4,096 entries of a kind.", parameterName);
            }
        }

        return result;
    }

    /// <summary>Hashes the canonical serialization of every member.</summary>
    /// <returns>The digest.</returns>
    private string ComputeDigest()
    {
        using var writer = new ScenePaletteLightCanonicalWriter();
        writer.Section(ScenePaletteLightProgram.Revision + "/environment");
        writer.WriteString(Id);
        writer.WriteString(Revision);
        writer.WriteMatrix(EngineFromWorld);
        writer.WriteInt32(States.Count);
        foreach (var state in States)
        {
            state.Write(writer);
        }

        writer.WriteInt32(Tables.Count);
        foreach (var table in Tables)
        {
            table.Write(writer);
        }

        writer.WriteInt32(Palettes.Count);
        foreach (var palette in Palettes)
        {
            palette.Write(writer);
        }

        writer.WriteInt32(LightSets.Count);
        foreach (var set in LightSets)
        {
            set.Write(writer);
        }

        writer.WriteInt32(Scalars.Count);
        foreach (var (key, value) in Scalars)
        {
            writer.WriteString(key);
            writer.WriteInt64(value);
        }

        if (StateSelector is null)
        {
            writer.WriteString(null);
        }
        else
        {
            StateSelector.Write(writer);
        }

        writer.WriteInt32(Placements.Count);
        foreach (var placement in Placements)
        {
            placement.Write(writer);
        }

        writer.WriteInt32(Images.Count);
        foreach (var digest in Images.Keys)
        {
            writer.WriteString(digest);
        }

        // Written only when present, so an environment without one keeps the digest it had before the member existed.
        if (DepthScale is not null)
        {
            writer.Section(ScenePaletteLightProgram.Revision + "/depth-scale");
            DepthScale.Write(writer);
        }

        return writer.Finish();
    }
}
