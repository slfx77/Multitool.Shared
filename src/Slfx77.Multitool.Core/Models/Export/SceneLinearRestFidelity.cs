// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Measures and reports how a writer that writes linear-slot nodes as translation, rotation and scale approximates
///     their exact rest; the document is never changed.
/// </summary>
/// <remarks>
///     A writer that cannot hold a linear-slot node's exact rest matrix beside its component, Euler or basis channels
///     writes the stored translation and scale with the slot's proper polar rotation; a reflected slot is written with the
///     proper polar rotation of the negated slot and every scale component negated. Both model writers call the same
///     members here, so they write the same bits and report the same rows. A clip whose quaternion or Euler channel
///     replaces the slot is exact for that node when the writer composes each sampled rotation with the source's own
///     scale: the sampled scale where the clip drives scale, else the stored scale. Every other pose of the node uses the
///     written rotation in place of the stored slot. For a reflected slot the written scale carries the reflection, so a
///     writer negates every scale it composes with the written rotation, sampled scale keys included, and keys the stored
///     scale in each slot-replacing clip that leaves scale undriven; otherwise those poses are point-mirrored. A writer
///     detects a reflected slot by comparing the scale that <see cref="WrittenComponents" /> returns with the stored
///     scale of <see cref="SceneNode.LocalLinearTrs" />, since only a reflected slot's written scale is negated. The
///     rows are reports, never refusals: the writer writes Degraded rows as well.
/// </remarks>
public static class SceneLinearRestFidelity
{
    /// <summary>The accepted direction change of any local vector or normal, in degrees (the writers' rotation budget).</summary>
    public const double MaximumAngleDegrees = 0.1;

    /// <summary>
    ///     The accepted rest position displacement as a fraction of the rest extent: 2^-11, about 0.94 px of a 1,920 px
    ///     frame the model fills (precedent: Blender's skin-displacement extent ratio).
    /// </summary>
    public const double MaximumExtentRatio = 1d / 2048;

    /// <summary>The refusal for a channel or basis whose node index lies outside the document.</summary>
    private const string TargetsMessage = "Linear-rest targets require validated node indices.";

    /// <summary>The refusal for a measurement whose nodes or lists are missing.</summary>
    private const string IncompleteMessage =
        "A linear-rest measurement requires non-null nodes, singular values and slot-replacing clip lists.";

    /// <summary>The per-node feature identity, distinct from the transform/matrix feature.</summary>
    private const string NodeFeature = "transform/linear-rest";

    /// <summary>The document feature identity, distinct from the transform/static-world-positions feature.</summary>
    private const string DocumentFeature = "transform/linear-rest-positions";

    /// <summary>The quantity bounded by every node row.</summary>
    private const string AngleDomain =
        "direction change of any local vector or normal where the written rotation stands in for the stored slot";

    /// <summary>The quantity bounded by the document row.</summary>
    private const string RatioDomain = "rest position displacement / rest extent";

    /// <summary>
    ///     What a reflected slot requires of a writer. Every node row states it, because the measurement does not record
    ///     whether the written scale was negated.
    /// </summary>
    private const string ReflectionText =
        "A reflected slot's written scale carries the reflection: a writer negates every scale it composes with the written rotation, sampled scale keys included, and composes each replacing rotation sample with the source's own scale, keying the stored scale where such a clip leaves scale undriven; otherwise those poses are point-mirrored.";

    /// <summary>Converts radians to degrees with the same constant as the C library's degree conversion.</summary>
    private const double DegreesPerRadian = 180 / Math.PI;

    /// <summary>
    ///     The most slot-replacing clip indices a node row lists; further clips are counted, so the row text stays within
    ///     the fidelity row's 8,192-character description limit for any clip count.
    /// </summary>
    private const int ListedClips = 32;

    /// <summary>
    ///     Lists, ascending, every node with <see cref="SceneNode.LocalLinearTrs" /> that a driven transform channel, an
    ///     Euler channel or a transform basis of any clip targets. Matrix channels do not count.
    /// </summary>
    /// <param name="document">The source document; channel node indices must lie inside it.</param>
    /// <param name="cancellationToken">Cancels per clip and per channel.</param>
    /// <returns>A new ascending array of distinct node indices, empty when no clip targets a linear slot.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A transform channel, Euler channel or basis names a node outside the document.</exception>
    /// <exception cref="OperationCanceledException">Traversal was canceled.</exception>
    /// <remarks>
    ///     A transform channel counts whatever its component when its state is Keyed or Constant; a NotDriven channel drives
    ///     nothing. Every Euler channel and transform basis counts.
    /// </remarks>
    public static IReadOnlyList<int> Targets(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var nodes = document.Nodes;
        HashSet<int>? found = null;
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsLinear(nodes, track.NodeIndex) && track.State != SceneAnimationChannelState.NotDriven)
                {
                    (found ??= []).Add(track.NodeIndex);
                }
            }

            foreach (var node in clip.EulerRotationTracks.Select(static track => track.NodeIndex))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsLinear(nodes, node))
                {
                    (found ??= []).Add(node);
                }
            }

            foreach (var node in clip.TransformBases.Select(static basis => basis.NodeIndex))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsLinear(nodes, node))
                {
                    (found ??= []).Add(node);
                }
            }
        }

        if (found is null)
        {
            return [];
        }

        var result = new int[found.Count];
        found.CopyTo(result);
        Array.Sort(result);
        return result;
    }

    /// <summary>
    ///     The components a TRS-only writer writes: the stored translation, the slot's proper polar rotation and the stored
    ///     scale. For a reflected slot it uses the proper factor of the negated slot with every scale component negated;
    ///     for a singular slot, a proper completion. Deterministic, so every writer writes the same bits.
    /// </summary>
    /// <param name="components">Validated linear-slot components; a default value is rejected.</param>
    /// <returns>
    ///     The stored translation bits, the polar rotation as a quaternion and the stored (or negated) scale bits.
    /// </returns>
    /// <exception cref="ArgumentException">The components are invalid, including a default value.</exception>
    /// <remarks>
    ///     The polar rotation comes from <see cref="SceneLinearSlotPolar.ProperPolar" /> in binary64. Its quaternion uses the
    ///     System.Numerics CreateFromRotationMatrix formulas and branch order in binary64, is normalized in binary64 and
    ///     rounds each component once to Float32, with no sign canonicalization. Only a reflected slot's written scale
    ///     differs from the stored scale; the class remarks give what that requires of clips that drive the node.
    /// </remarks>
    public static SceneTrs WrittenComponents(SceneLinearTrs components)
    {
        SceneLinearTrs.Validate(components, nameof(components));
        Span<double> slot = stackalloc double[9];
        Upper(components.RotationSlot, slot);
        Span<double> rotation = stackalloc double[9];
        Span<double> singularValues = stackalloc double[3];
        var reflected = SceneLinearSlotPolar.ProperPolar(slot, rotation, singularValues);
        return new SceneTrs(components.Translation, RotationQuaternion(rotation),
            reflected ? -components.Scale : components.Scale);
    }

    /// <summary>Measures every target and the rest displacement of writing all targets with their written components.</summary>
    /// <param name="document">
    ///     A validated document; positions follow every scene-reachable node origin and mesh instance at default morph
    ///     weights.
    /// </param>
    /// <param name="cancellationToken">Cancels per clip, node, primitive and vertex block.</param>
    /// <returns>
    ///     The node bounds and the position comparison, or an empty measurement without any geometry work when nothing
    ///     targets a linear slot.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">The document is not a validated single-parent forest.</exception>
    /// <exception cref="OperationCanceledException">Measurement was canceled; no partial measurement is returned.</exception>
    public static SceneLinearRestMeasurement Measure(ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var targets = Targets(document, cancellationToken);
        if (targets.Count == 0)
        {
            return new SceneLinearRestMeasurement([], 0, null, 0, null);
        }

        var clips = ReplacingClips(document, targets, cancellationToken);
        var nodes = new List<SceneLinearRestNode>(targets.Count);
        var written = new Dictionary<int, Matrix4x4>(targets.Count);
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[target];
            if (node.LocalLinearTrs is not { } linear)
            {
                continue;
            }

            var components = WrittenComponents(linear);
            nodes.Add(Node(target, node.LocalTransform, linear, components, clips[target]));
            written[target] = components.ToMatrix();
        }

        var positions = SceneLinearRestPositions.Measure(document, written, cancellationToken);
        return new SceneLinearRestMeasurement(nodes.AsReadOnly(), positions.MaximumDisplacement, positions.WorstNode,
            positions.RestExtent, positions.Limitation);
    }

    /// <summary>
    ///     One row per target and one document row; Approximated within budget, else Degraded. Never a writer limitation:
    ///     the writer writes and reports.
    /// </summary>
    /// <param name="measurement">The measurement of the document the writer writes.</param>
    /// <param name="outputMetersPerSourceUnit">
    ///     The writer's declared unit factor times its scale, for text only; null when the document declares no units.
    /// </param>
    /// <param name="cancellationToken">Cancels before and between rows.</param>
    /// <returns>
    ///     A built read-only list: no rows for an empty measurement, otherwise one node row per entry in ascending node
    ///     index followed by one document row.
    /// </returns>
    /// <exception cref="ArgumentNullException">The measurement is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The unit factor is set but not finite and positive.</exception>
    /// <exception cref="ArgumentException">The measurement has a null node or list, or a bound outside its domain.</exception>
    /// <exception cref="OperationCanceledException">Row construction was canceled.</exception>
    /// <remarks>
    ///     A node row is Approximated ("transform.linear-rest-polar") when its angle bound is at most
    ///     <see cref="MaximumAngleDegrees" />, Degraded with the same code above it, and Degraded
    ///     ("transform.linear-rest-unbounded") with no observed bound when the bound is infinite. The document row is
    ///     Approximated ("transform.linear-rest-positions-measured") when the extent ratio is at most
    ///     <see cref="MaximumExtentRatio" />, Degraded ("transform.linear-rest-positions-exceeded") above it or when no
    ///     finite ratio exists, and Degraded ("transform.linear-rest-positions-unmeasured") without bounds when positions
    ///     were not measured.
    /// </remarks>
    public static IEnumerable<ModelFidelityRow> CreateRows(SceneLinearRestMeasurement measurement,
        double? outputMetersPerSourceUnit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        if (outputMetersPerSourceUnit is { } factor && (!double.IsFinite(factor) || factor <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(outputMetersPerSourceUnit));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var entries = measurement.Nodes ?? throw new ArgumentException(IncompleteMessage, nameof(measurement));
        if (entries.Count == 0)
        {
            return [];
        }

        var nodes = new SceneLinearRestNode[entries.Count];
        for (var index = 0; index < nodes.Length; index++)
        {
            var node = entries[index];
            if (node?.SingularValues is null || node.SlotReplacingClips is null)
            {
                throw new ArgumentException(IncompleteMessage, nameof(measurement));
            }

            nodes[index] = node;
        }

        var rows = new List<ModelFidelityRow>(nodes.Length + 1);
        foreach (var node in nodes.OrderBy(static entry => entry.NodeIndex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(NodeRow(node));
        }

        cancellationToken.ThrowIfCancellationRequested();
        rows.Add(DocumentRow(measurement, outputMetersPerSourceUnit));
        return rows.AsReadOnly();
    }

    /// <summary>Checks one channel target and reports whether it retains linear-slot components.</summary>
    /// <param name="nodes">The document's nodes.</param>
    /// <param name="index">The channel's node index.</param>
    /// <returns>Whether the node has <see cref="SceneNode.LocalLinearTrs" />.</returns>
    /// <exception cref="InvalidDataException">The index lies outside the document.</exception>
    private static bool IsLinear(IReadOnlyList<SceneNode> nodes, int index)
    {
        if ((uint)index >= (uint)nodes.Count)
        {
            throw new InvalidDataException(TargetsMessage);
        }

        return nodes[index].LocalLinearTrs is not null;
    }

    /// <summary>Collects, per target, the ascending clips whose quaternion or Euler rotation replaces the slot.</summary>
    /// <param name="document">The document whose targets were already listed.</param>
    /// <param name="targets">The ascending linear-slot targets.</param>
    /// <param name="cancellationToken">Cancels per clip and per channel.</param>
    /// <returns>One ascending, distinct clip list per target.</returns>
    private static Dictionary<int, List<int>> ReplacingClips(ModelDocument document, IReadOnlyList<int> targets,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, List<int>>(targets.Count);
        foreach (var target in targets)
        {
            result[target] = [];
        }

        for (var clip = 0; clip < document.Animations.Count; clip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var animation = document.Animations[clip];
            foreach (var track in animation.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.Property == SceneTransformProperty.Rotation &&
                    track.State != SceneAnimationChannelState.NotDriven)
                {
                    AddClip(result, track.NodeIndex, clip);
                }
            }

            foreach (var track in animation.EulerRotationTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AddClip(result, track.NodeIndex, clip);
            }
        }

        return result;
    }

    /// <summary>Appends a clip to a target's list once; clips arrive in ascending order.</summary>
    /// <param name="clips">The per-target lists.</param>
    /// <param name="node">The channel's node, which may not be a target.</param>
    /// <param name="clip">The clip index.</param>
    private static void AddClip(Dictionary<int, List<int>> clips, int node, int clip)
    {
        if (clips.TryGetValue(node, out var list) && (list.Count == 0 || list[^1] != clip))
        {
            list.Add(clip);
        }
    }

    /// <summary>Measures one target's slot, written linear part and local direction bounds.</summary>
    /// <param name="nodeIndex">The target node.</param>
    /// <param name="composite">The node's exact rest matrix, its LocalTransform.</param>
    /// <param name="linear">The node's stored components.</param>
    /// <param name="written">The components a TRS-only writer writes.</param>
    /// <param name="clips">The ascending clips that replace the slot.</param>
    /// <returns>The pose-independent node measurement.</returns>
    private static SceneLinearRestNode Node(int nodeIndex, Matrix4x4 composite, SceneLinearTrs linear,
        SceneTrs written, List<int> clips)
    {
        Span<double> slot = stackalloc double[9];
        Upper(linear.RotationSlot, slot);
        Span<double> left = stackalloc double[9];
        Span<double> right = stackalloc double[9];
        var singularValues = new double[3];
        SceneLinearSlotPolar.Decompose(slot, left, singularValues, right);
        Span<double> exact = stackalloc double[9];
        Upper(composite, exact);
        Span<double> approximation = stackalloc double[9];
        WrittenLinear(written, approximation);
        var maximumElementError = 0d;
        for (var index = 0; index < 9; index++)
        {
            maximumElementError = Math.Max(maximumElementError, Math.Abs(exact[index] - approximation[index]));
        }

        var direction = singularValues[0] > 0
            ? Math.Asin((singularValues[0] - singularValues[2]) / (singularValues[0] + singularValues[2])) *
              DegreesPerRadian
            : 90;
        return new SceneLinearRestNode(nodeIndex, written, Array.AsReadOnly(singularValues), maximumElementError,
            AngleBound(exact, approximation, written.Scale), direction, Array.AsReadOnly(clips.ToArray()));
    }

    /// <summary>
    ///     Bounds the direction change of local vectors and normals when the written linear part B stands in for the exact
    ///     one A, for row vectors.
    /// </summary>
    /// <param name="exact">The exact upper 3x3, A.</param>
    /// <param name="approximation">The written upper 3x3, B.</param>
    /// <param name="writtenScale">The written scale, whose zero component makes B singular.</param>
    /// <returns>
    ///     asin(epsilon) in degrees with epsilon = max(||B^-1 A - I||, ||B^T A^-T - I||) (spectral norms) when epsilon is
    ///     below one; 180 otherwise; positive infinity when A or B has a zero singular value or A is not finite.
    /// </returns>
    private static double AngleBound(ReadOnlySpan<double> exact, ReadOnlySpan<double> approximation,
        Vector3 writtenScale)
    {
        foreach (var value in exact)
        {
            if (!double.IsFinite(value))
            {
                return double.PositiveInfinity;
            }
        }
#pragma warning disable S1244 // Only an exactly zero scale component makes the written linear part singular.
        if (writtenScale.X == 0 || writtenScale.Y == 0 || writtenScale.Z == 0 || !(Smallest(exact) > 0))
        {
            return double.PositiveInfinity;
        }
#pragma warning restore S1244
        Span<double> exactInverse = stackalloc double[9];
        Span<double> approximationInverse = stackalloc double[9];
        if (!Invert(exact, exactInverse) || !Invert(approximation, approximationInverse))
        {
            return 180;
        }

        Span<double> product = stackalloc double[9];
        Multiply(approximationInverse, exact, product);
        var vectors = DistanceFromIdentity(product);
        Span<double> approximationTransposed = stackalloc double[9];
        Span<double> exactInverseTransposed = stackalloc double[9];
        Transpose(approximation, approximationTransposed);
        Transpose(exactInverse, exactInverseTransposed);
        Multiply(approximationTransposed, exactInverseTransposed, product);
        var normals = DistanceFromIdentity(product);
        var epsilon = Math.Max(vectors, normals);
        return epsilon < 1 ? Math.Asin(epsilon) * DegreesPerRadian : 180;
    }

    /// <summary>Returns the smallest singular value of a finite row-major 3x3 matrix.</summary>
    /// <param name="matrix">Nine finite entries.</param>
    /// <returns>The third singular value.</returns>
    private static double Smallest(ReadOnlySpan<double> matrix)
    {
        Span<double> left = stackalloc double[9];
        Span<double> singularValues = stackalloc double[3];
        Span<double> right = stackalloc double[9];
        SceneLinearSlotPolar.Decompose(matrix, left, singularValues, right);
        return singularValues[2];
    }

    /// <summary>Returns ||M - I|| as a spectral norm, or positive infinity when M has a nonfinite entry.</summary>
    /// <param name="matrix">A row-major 3x3 product; it is changed to M - I.</param>
    /// <returns>The spectral distance from the identity.</returns>
    private static double DistanceFromIdentity(Span<double> matrix)
    {
        matrix[0] -= 1;
        matrix[4] -= 1;
        matrix[8] -= 1;
        foreach (var value in matrix)
        {
            if (!double.IsFinite(value))
            {
                return double.PositiveInfinity;
            }
        }

        return SceneLinearSlotPolar.SpectralNorm(matrix);
    }

    /// <summary>Inverts a row-major 3x3 matrix through its adjugate in binary64.</summary>
    /// <param name="matrix">The matrix to invert.</param>
    /// <param name="inverse">Receives the inverse.</param>
    /// <returns>False when the determinant is zero or the inverse is not finite.</returns>
    private static bool Invert(ReadOnlySpan<double> matrix, Span<double> inverse)
    {
        double a = matrix[0], b = matrix[1], c = matrix[2];
        double d = matrix[3], e = matrix[4], f = matrix[5];
        double g = matrix[6], h = matrix[7], i = matrix[8];
        var cofactor0 = e * i - f * h;
        var cofactor1 = f * g - d * i;
        var cofactor2 = d * h - e * g;
        var determinant = a * cofactor0 + b * cofactor1 + c * cofactor2;
        if (!double.IsFinite(determinant) || !(Math.Abs(determinant) > 0))
        {
            return false;
        }

        inverse[0] = cofactor0 / determinant;
        inverse[1] = (c * h - b * i) / determinant;
        inverse[2] = (b * f - c * e) / determinant;
        inverse[3] = cofactor1 / determinant;
        inverse[4] = (a * i - c * g) / determinant;
        inverse[5] = (c * d - a * f) / determinant;
        inverse[6] = cofactor2 / determinant;
        inverse[7] = (b * g - a * h) / determinant;
        inverse[8] = (a * e - b * d) / determinant;
        foreach (var value in inverse)
        {
            if (!double.IsFinite(value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Multiplies two row-major 3x3 matrices, summing each element's products in index order.</summary>
    /// <param name="left">The left factor.</param>
    /// <param name="right">The right factor.</param>
    /// <param name="product">Receives left * right; it must not overlap either factor.</param>
    private static void Multiply(ReadOnlySpan<double> left, ReadOnlySpan<double> right, Span<double> product)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                product[3 * row + column] = left[3 * row] * right[column] + left[3 * row + 1] * right[3 + column] +
                                            left[3 * row + 2] * right[6 + column];
            }
        }
    }

    /// <summary>Transposes a row-major 3x3 matrix.</summary>
    /// <param name="matrix">The source matrix.</param>
    /// <param name="transposed">Receives the transpose; it must not overlap the source.</param>
    private static void Transpose(ReadOnlySpan<double> matrix, Span<double> transposed)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                transposed[3 * column + row] = matrix[3 * row + column];
            }
        }
    }

    /// <summary>Copies a matrix's upper 3x3 into a row-major span as binary64.</summary>
    /// <param name="matrix">The Float32 source matrix.</param>
    /// <param name="target">Receives nine row-major entries.</param>
    private static void Upper(Matrix4x4 matrix, Span<double> target)
    {
        target[0] = matrix.M11;
        target[1] = matrix.M12;
        target[2] = matrix.M13;
        target[3] = matrix.M21;
        target[4] = matrix.M22;
        target[5] = matrix.M23;
        target[6] = matrix.M31;
        target[7] = matrix.M32;
        target[8] = matrix.M33;
    }

    /// <summary>
    ///     Evaluates the written linear part diag(scale) * Q(rotation) in binary64 from the Float32 components, with the
    ///     System.Numerics CreateFromQuaternion formula.
    /// </summary>
    /// <param name="written">The written components.</param>
    /// <param name="target">Receives nine row-major entries.</param>
    private static void WrittenLinear(SceneTrs written, Span<double> target)
    {
        double x = written.Rotation.X, y = written.Rotation.Y, z = written.Rotation.Z, w = written.Rotation.W;
        double xx = x * x, yy = y * y, zz = z * z;
        double xy = x * y, wz = z * w, xz = z * x, wy = y * w, yz = y * z, wx = x * w;
        double scaleX = written.Scale.X, scaleY = written.Scale.Y, scaleZ = written.Scale.Z;
        target[0] = scaleX * (1 - 2 * (yy + zz));
        target[1] = scaleX * (2 * (xy + wz));
        target[2] = scaleX * (2 * (xz - wy));
        target[3] = scaleY * (2 * (xy - wz));
        target[4] = scaleY * (1 - 2 * (zz + xx));
        target[5] = scaleY * (2 * (yz + wx));
        target[6] = scaleZ * (2 * (xz + wy));
        target[7] = scaleZ * (2 * (yz - wx));
        target[8] = scaleZ * (1 - 2 * (yy + xx));
    }

    /// <summary>
    ///     Converts a proper rotation to a quaternion with the System.Numerics CreateFromRotationMatrix formulas and branch
    ///     order, evaluated and normalized in binary64 and rounded once per component to Float32.
    /// </summary>
    /// <param name="matrix">A row-major proper rotation for row vectors.</param>
    /// <returns>The written quaternion, without sign canonicalization.</returns>
    private static Quaternion RotationQuaternion(ReadOnlySpan<double> matrix)
    {
        double x, y, z, w;
        var trace = matrix[0] + matrix[4] + matrix[8];
        if (trace > 0)
        {
            var root = Math.Sqrt(trace + 1);
            w = root * 0.5;
            var half = 0.5 / root;
            x = (matrix[5] - matrix[7]) * half;
            y = (matrix[6] - matrix[2]) * half;
            z = (matrix[1] - matrix[3]) * half;
        }
        else if (matrix[0] >= matrix[4] && matrix[0] >= matrix[8])
        {
            var root = Math.Sqrt(1 + matrix[0] - matrix[4] - matrix[8]);
            var half = 0.5 / root;
            x = 0.5 * root;
            y = (matrix[1] + matrix[3]) * half;
            z = (matrix[2] + matrix[6]) * half;
            w = (matrix[5] - matrix[7]) * half;
        }
        else if (matrix[4] > matrix[8])
        {
            var root = Math.Sqrt(1 + matrix[4] - matrix[0] - matrix[8]);
            var half = 0.5 / root;
            x = (matrix[3] + matrix[1]) * half;
            y = 0.5 * root;
            z = (matrix[7] + matrix[5]) * half;
            w = (matrix[6] - matrix[2]) * half;
        }
        else
        {
            var root = Math.Sqrt(1 + matrix[8] - matrix[0] - matrix[4]);
            var half = 0.5 / root;
            x = (matrix[6] + matrix[2]) * half;
            y = (matrix[7] + matrix[5]) * half;
            z = 0.5 * root;
            w = (matrix[1] - matrix[3]) * half;
        }

        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }

    /// <summary>Builds one target's row from its angle bound.</summary>
    /// <param name="node">The node measurement.</param>
    /// <returns>An Approximated or Degraded node row.</returns>
    private static ModelFidelityRow NodeRow(SceneLinearRestNode node)
    {
        var target = new SceneElementRef(SceneElementKind.Node, node.NodeIndex);
        var angle = node.AngleBoundDegrees;
        if (double.IsPositiveInfinity(angle))
        {
            return new ModelFidelityRow(target, NodeFeature, ModelFidelityOutcome.Degraded,
                "transform.linear-rest-unbounded", UnboundedText(node),
                new ModelFidelityBounds(AngleDomain, "degrees", MaximumAngleDegrees));
        }

        return new ModelFidelityRow(target, NodeFeature,
            angle <= MaximumAngleDegrees ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            "transform.linear-rest-polar", PolarText(node),
            new ModelFidelityBounds(AngleDomain, "degrees", MaximumAngleDegrees, angle));
    }

    /// <summary>Builds the document row from the position comparison.</summary>
    /// <param name="measurement">The complete measurement.</param>
    /// <param name="outputMetersPerSourceUnit">The optional output unit factor for text.</param>
    /// <returns>An Approximated or Degraded document row.</returns>
    private static ModelFidelityRow DocumentRow(SceneLinearRestMeasurement measurement,
        double? outputMetersPerSourceUnit)
    {
        var target = new SceneElementRef(SceneElementKind.Document);
        if (measurement.Limitation is { } limitation)
        {
            return new ModelFidelityRow(target, DocumentFeature, ModelFidelityOutcome.Degraded,
                "transform.linear-rest-positions-unmeasured",
                string.Create(CultureInfo.InvariantCulture,
                    $"Rest positions under the written linear-slot components were not measured: {limitation} Each node row still bounds that node's local directions, and the exact slots remain in the source document."));
        }

        double? ratio = measurement.ExtentRatio is { } value && double.IsFinite(value) ? value : null;
        var bounds = new ModelFidelityBounds(RatioDomain, "ratio", MaximumExtentRatio, ratio);
        var text = PositionText(measurement, outputMetersPerSourceUnit);
        return ratio <= MaximumExtentRatio
            ? new ModelFidelityRow(target, DocumentFeature, ModelFidelityOutcome.Approximated,
                "transform.linear-rest-positions-measured", text, bounds)
            : new ModelFidelityRow(target, DocumentFeature, ModelFidelityOutcome.Degraded,
                "transform.linear-rest-positions-exceeded", text, bounds);
    }

    /// <summary>Describes a finite node bound: singular values, exact clips and the offset bounds of every other pose.</summary>
    /// <param name="node">The node measurement.</param>
    /// <returns>Invariant text.</returns>
    /// <remarks>
    ///     The bound holds for every other pose because a sampled scale cancels from both relative errors. A transform
    ///     basis after the components conjugates the error by its linear part, so only a basis that is a uniformly scaled
    ///     rotation keeps the bound; any other can enlarge it by up to its condition number, and the text says so.
    /// </remarks>
    private static string PolarText(SceneLinearRestNode node)
    {
        var angle = node.AngleBoundDegrees;
        var offsets = angle < 90
            ? string.Create(CultureInfo.InvariantCulture,
                $"each offset under the node turns by at most {angle:R} degrees and moves by at most {Math.Sin(angle / DegreesPerRadian):R} times its written length; a transform basis whose linear part is not a uniformly scaled rotation can enlarge both bounds by up to its condition number")
            : string.Create(CultureInfo.InvariantCulture,
                $"each offset under the node can turn by up to {angle:R} degrees, and no relative displacement bound below one offset length is established");
        return string.Create(CultureInfo.InvariantCulture,
            $"Linear-slot node {node.NodeIndex} is written as its stored translation with the proper polar rotation of its stored slot and its stored scale, or of the negated slot with the negated scale when the slot is reflected (singular values {SingularValueText(node)}). {ClipText(node)} In every other pose {offsets}. {ReflectionText} The exact slot remains in the source document.");
    }

    /// <summary>Describes an unbounded node: a zero singular value leaves direction changes unbounded.</summary>
    /// <param name="node">The node measurement.</param>
    /// <returns>Invariant text.</returns>
    private static string UnboundedText(SceneLinearRestNode node)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"Linear-slot node {node.NodeIndex} is written as its stored translation with a proper rotation for its stored slot, completing a singular slot, and its stored scale, negated when the slot is reflected (singular values {SingularValueText(node)}). {ClipText(node)} A zero singular value of the exact or written linear part leaves the direction change of other poses unbounded, so no finite angle or offset bound is established. {ReflectionText} The exact slot remains in the source document.");
    }

    /// <summary>Formats the three singular values with round-trip precision.</summary>
    /// <param name="node">The node measurement.</param>
    /// <returns>The comma-separated values.</returns>
    private static string SingularValueText(SceneLinearRestNode node)
    {
        return string.Join(", ",
            node.SingularValues.Select(static value => value.ToString("R", CultureInfo.InvariantCulture)));
    }

    /// <summary>
    ///     Names the clips that replace the slot and states when they are exact for the node: when the writer composes each
    ///     sampled rotation with the source's own scale.
    /// </summary>
    /// <param name="node">The node measurement.</param>
    /// <returns>Invariant text.</returns>
    /// <remarks>
    ///     The measurement does not record whether the written scale was negated, so the text states the condition rather
    ///     than asserting exactness; <see cref="ReflectionText" /> says what a reflected slot requires. At most
    ///     <see cref="ListedClips" /> clip indices are listed and the remainder is counted; the complete list stays in
    ///     <see cref="SceneLinearRestNode.SlotReplacingClips" />.
    /// </remarks>
    private static string ClipText(SceneLinearRestNode node)
    {
        var count = node.SlotReplacingClips.Count;
        if (count == 0)
        {
            return "No clip replaces the slot with a quaternion or Euler rotation channel.";
        }

        var clips = string.Join(", ", node.SlotReplacingClips.Take(ListedClips)
            .Select(static clip => clip.ToString(CultureInfo.InvariantCulture)));
        var subject = count switch
        {
            1 => string.Create(CultureInfo.InvariantCulture, $"Clip {clips} replaces"),
            > ListedClips => string.Create(CultureInfo.InvariantCulture,
                $"Clips {clips} and {count - ListedClips} more replace"),
            _ => string.Create(CultureInfo.InvariantCulture, $"Clips {clips} replace")
        };
        return string.Create(CultureInfo.InvariantCulture,
            $"{subject} the slot with a quaternion or Euler rotation channel. Such a clip is exact for this node when the writer composes the sampled rotation with the source's own scale: the sampled scale where the clip drives scale, else the stored scale.");
    }

    /// <summary>States the worst displacement, in meters when a unit factor is declared, and the rest extent.</summary>
    /// <param name="measurement">The measured comparison.</param>
    /// <param name="outputMetersPerSourceUnit">The optional output unit factor.</param>
    /// <returns>Invariant text.</returns>
    private static string PositionText(SceneLinearRestMeasurement measurement, double? outputMetersPerSourceUnit)
    {
        var displacement = measurement.MaximumDisplacement;
        var extent = measurement.RestExtent;
        if (measurement.WorstNode is not { } worst || !(displacement > 0))
        {
            return string.Create(CultureInfo.InvariantCulture,
                $"Writing every linear-slot target with its written components moves no measured rest position (rest extent {extent:R} source units). The exact slots remain in the source document.");
        }

        var meters = outputMetersPerSourceUnit is { } factor
            ? string.Create(CultureInfo.InvariantCulture, $" ({displacement * factor:R} m)")
            : string.Empty;
        return string.Create(CultureInfo.InvariantCulture,
            $"Writing every linear-slot target with its written components moves rest positions by at most {displacement:R} source units{meters} at node {worst}, against a rest extent of {extent:R} source units. The exact slots remain in the source document.");
    }
}
