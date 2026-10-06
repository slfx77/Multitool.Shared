using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Animations;
using SharpGLTF.Collections;
using SharpGLTF.Memory;
using SharpGLTF.Validation;
using ROLIST = System.Collections.Generic.IReadOnlyList<float>;
using SEGMENT = System.ArraySegment<float>;
using SPARSE8 = SharpGLTF.Transforms.SparseWeight8;

namespace SharpGLTF.Schema2;

/// <remarks>
///     This class can be casted to these interfaces:
///     <list type="table">
///         <item><see cref="IAnimationSampler{T}" /> with T: <see cref="Vector3" /> for Scale and Translation keys.</item>
///         <item><see cref="IAnimationSampler{T}" /> with T: <see cref="Quaternion" /> for Rotation keys.</item>
///         <item>
///             <see cref="IAnimationSampler{T}" /> with T: <see cref="SPARSE8" /> for Morph targets (limited to 8
///             weights).
///         </item>
///         <item><see cref="IAnimationSampler{T}" /> with T: <see cref="float" />[] for Morph targets (unlimited weights).</item>
///     </list>
/// </remarks>
internal sealed partial class AnimationSampler :
    IChildOfList<Animation>,
    IAnimationSampler<bool>,
    IAnimationSampler<float>,
    IAnimationSampler<Vector2>,
    IAnimationSampler<Vector3>,
    IAnimationSampler<Vector4>,
    IAnimationSampler<Quaternion>,
    IAnimationSampler<SPARSE8>,
    IAnimationSampler<SEGMENT>,
    IAnimationSampler<float[]>
{
    #region lifecycle

    internal AnimationSampler()
    {
    }

    internal AnimationSampler(AnimationInterpolationMode interpolation)
    {
        _interpolation = interpolation.AsNullable(_interpolationDefault);
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets the <see cref="Animation" /> instance that owns this <see cref="AnimationSampler" /> instance.
    /// </summary>
    public Animation LogicalParent { get; private set; }

    /// <summary>
    ///     Gets the zero-based index of this <see cref="AnimationSampler" /> at <see cref="Animation._samplers" />.
    /// </summary>
    public int LogicalIndex { get; private set; } = -1;

    void IChildOfList<Animation>.SetLogicalParent(Animation parent, int index)
    {
        LogicalParent = parent;
        LogicalIndex = index;
    }

    /// <inheritdoc />
    public AnimationInterpolationMode InterpolationMode
    {
        get => _interpolation.AsValue(_interpolationDefault);
        set => _interpolation = value.AsNullable(_interpolationDefault);
    }

    public Accessor Input => LogicalParent.LogicalParent.LogicalAccessors[_input];

    public Accessor Output => LogicalParent.LogicalParent.LogicalAccessors[_output];

    public float Duration
    {
        get
        {
            IReadOnlyList<float> keys = Input.AsScalarArray();
            return keys.Count == 0 ? 0 : keys[keys.Count - 1];
        }
    }

    #endregion

    #region API

    private Accessor _CreateInputAccessor(ROLIST input)
    {
        Guard.NotNull(input, nameof(input));
        Guard.MustBeGreaterThan(input.Count, 0, nameof(input.Count));

        var root = LogicalParent.LogicalParent;

        var factory = root.AnimationInputBufferFactory;
        BufferView buffer;
        if (factory is null)
        {
            buffer = root.CreateBufferView(input.Count * 4);
        }
        else
        {
            var byteLength = checked(input.Count * 4);
            buffer = factory(input);
            Guard.MustShareLogicalParent(root, nameof(root), buffer, nameof(ModelRoot.AnimationInputBufferFactory));
            Guard.IsTrue(buffer.Content.Count == byteLength, nameof(ModelRoot.AnimationInputBufferFactory),
                "Animation input storage must contain exactly four bytes per key.");
            Guard.IsTrue(buffer.ByteStride == 0 && buffer.IsDataBuffer,
                nameof(ModelRoot.AnimationInputBufferFactory),
                "Animation input storage must have zero stride and no target.");
        }
        var accessor = root.CreateAccessor("Animation.Input");

        accessor.SetData(buffer, 0, input.Count, AttributeFormat.Float1);

        if (factory is null) input._CopyTo(accessor.AsScalarArray());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<bool> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 1 * 1);

        Debug.Assert(buffer.ByteStride == 0);

        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Byte1);

        output._CopyTo(accessor.AsArrayOf<uint>());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<float> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 4 * 1);

        Debug.Assert(buffer.ByteStride == 0);

        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Float1);

        output._CopyTo(accessor.AsScalarArray());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<Vector2> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 4 * 2);

        Debug.Assert(buffer.ByteStride == 0);

        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Float2);

        output._CopyTo(accessor.AsVector2Array());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<Vector3> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 4 * 3);

        Debug.Assert(buffer.ByteStride == 0);

        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Float3);

        output._CopyTo(accessor.AsVector3Array());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<Vector4> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 4 * 4);

        Debug.Assert(buffer.ByteStride == 0);

        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Float4);

        output._CopyTo(accessor.AsVector4Array());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<Quaternion> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(output.Count, 0, nameof(output.Count));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(output.Count * 4 * 4);
        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, output.Count, AttributeFormat.Float4);

        output._CopyTo(accessor.AsQuaternionArray());

        accessor.UpdateBounds();

        return accessor;
    }

    private Accessor _CreateOutputAccessor(IReadOnlyList<SPARSE8> output, int itemsStride)
    {
        return _CreateOutputAccessor(output.Count, itemsStride, (y, x) => output[y][x]);
    }

    private Accessor _CreateOutputAccessor<T>(IReadOnlyList<T> output, int itemsStride)
        where T : ROLIST
    {
        Debug.Assert(output.All(item => item.Count == itemsStride));

        float eval(int y, int x)
        {
            var row = output[y];
            return x < row.Count ? row[x] : 0;
        }

        return _CreateOutputAccessor(output.Count, itemsStride, eval);
    }

    private Accessor _CreateOutputAccessor(int itemCount, int itemsStride, Func<int, int, float> output)
    {
        Guard.NotNull(output, nameof(output));
        Guard.MustBeGreaterThan(itemCount, 0, nameof(itemCount));
        Guard.MustBeGreaterThan(itemsStride, 0, nameof(itemsStride));

        var root = LogicalParent.LogicalParent;

        var buffer = root.CreateBufferView(itemCount * 4 * itemsStride);
        var accessor = root.CreateAccessor("Animation.Output");

        accessor.SetData(buffer, 0, itemCount * itemsStride, AttributeFormat.Float1);

        IList<float> dst = accessor.AsScalarArray();

        for (var y = 0; y < itemCount; ++y)
        {
            for (var x = 0; x < itemsStride; ++x)
            {
                dst[y * itemsStride + x] = output(y, x);
            }
        }

        accessor.UpdateBounds();

        return accessor;
    }

    private static (float[] Keys, TValue[] Values) _Split<TValue>(IReadOnlyDictionary<float, TValue> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));

        var sorted = keyframes
            .OrderBy(item => item.Key)
            .ToList();

        var keys = new float[sorted.Count];
        var vals = new TValue[sorted.Count];

        for (var i = 0; i < keys.Length; ++i)
        {
            keys[i] = sorted[i].Key;
            vals[i] = sorted[i].Value;
        }

        return (keys, vals);
    }

    private static (float[] Keys, TValue[] Values) _Split<TValue>(
        IReadOnlyDictionary<float, (TValue TangentIn, TValue Value, TValue TangentOut)> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));

        var sorted = keyframes
            .OrderBy(item => item.Key)
            .ToList();

        var keys = new float[sorted.Count];
        var vals = new TValue[sorted.Count * 3];

        for (var i = 0; i < keys.Length; ++i)
        {
            keys[i] = sorted[i].Key;
            vals[i * 3 + 0] = sorted[i].Value.TangentIn;
            vals[i * 3 + 1] = sorted[i].Value.Value;
            vals[i * 3 + 2] = sorted[i].Value.TangentOut;
        }

        return (keys, vals);
    }

    internal void SetKeys(IReadOnlyDictionary<float, bool> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, float> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, Vector2> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, Vector3> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, Vector4> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, Quaternion> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetKeys<TWeights>(IReadOnlyDictionary<float, TWeights> keyframes, int itemsStride)
        where TWeights : ROLIST
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));
        GuardAll.MustBeEqualTo(keyframes.Values.Select(item => item.Count), itemsStride, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values, itemsStride).LogicalIndex;
    }

    internal void SetKeys(IReadOnlyDictionary<float, SPARSE8> keyframes, int itemsStride)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var (keys, values) = _Split(keyframes);
        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values, itemsStride).LogicalIndex;
    }

    internal void SetCubicKeys(IReadOnlyDictionary<float, (float TangentIn, float Value, float TangentOut)> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(keyframes.Count, 0, nameof(keyframes.Count));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = 0f;
        values[values.Length - 1] = 0f;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetCubicKeys(
        IReadOnlyDictionary<float, (Vector2 TangentIn, Vector2 Value, Vector2 TangentOut)> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(keyframes.Count, 0, nameof(keyframes.Count));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = Vector2.Zero;
        values[values.Length - 1] = Vector2.Zero;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetCubicKeys(
        IReadOnlyDictionary<float, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut)> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(keyframes.Count, 0, nameof(keyframes.Count));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = Vector3.Zero;
        values[values.Length - 1] = Vector3.Zero;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetCubicKeys(
        IReadOnlyDictionary<float, (Vector4 TangentIn, Vector4 Value, Vector4 TangentOut)> keyframes)
    {
        Guard.NotNull(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(keyframes.Count, 0, nameof(keyframes.Count));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = Vector4.Zero;
        values[values.Length - 1] = Vector4.Zero;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetCubicKeys(
        IReadOnlyDictionary<float, (Quaternion TangentIn, Quaternion Value, Quaternion TangentOut)> keyframes)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = default;
        values[values.Length - 1] = default;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values).LogicalIndex;
    }

    internal void SetCubicKeys<TWeights>(
        IReadOnlyDictionary<float, (TWeights TangentIn, TWeights Value, TWeights TangentOut)> keyframes,
        int expandedCount)
        where TWeights : ROLIST
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(expandedCount, 0, nameof(expandedCount));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values, expandedCount).LogicalIndex;
    }

    internal void SetCubicKeys(
        IReadOnlyDictionary<float, (SPARSE8 TangentIn, SPARSE8 Value, SPARSE8 TangentOut)> keyframes, int expandedCount)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));
        Guard.MustBeGreaterThan(expandedCount, 0, nameof(expandedCount));

        // splits the dictionary into separated input/output collections, also, the output will be flattened to plain Vector3 values.
        var (keys, values) = _Split(keyframes);
        Debug.Assert(keys.Length * 3 == values.Length, "keys and values must have 1 to 3 ratio");

        // fix for first incoming tangent and last outgoing tangent
        // this might not be true for a looped animation, where first and last might be the same
        values[0] = default;
        values[values.Length - 1] = default;

        _input = _CreateInputAccessor(keys).LogicalIndex;
        _output = _CreateOutputAccessor(values, expandedCount).LogicalIndex;
    }

    /// <inheritdoc />
    IEnumerable<(float, bool)> IAnimationSampler<bool>.GetLinearKeys()
    {
        Guard.IsTrue(InterpolationMode == AnimationInterpolationMode.STEP, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsIndexArray();
        var boolFrames = new BooleanArrayOverIntegerArray(frames);
        Debug.Assert(frames.Count == boolFrames.Count);
        Debug.Assert(frames.Count() == boolFrames.Count());

        return keys.Zip(boolFrames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, float)> IAnimationSampler<float>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsScalarArray();

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, Vector2)> IAnimationSampler<Vector2>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsVector2Array();

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, Vector3)> IAnimationSampler<Vector3>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsVector3Array();

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, Vector4)> IAnimationSampler<Vector4>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsVector4Array();

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, Quaternion)> IAnimationSampler<Quaternion>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = Output.AsQuaternionArray();

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, SPARSE8)> IAnimationSampler<SPARSE8>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / Input.Count;

        var keys = Input.AsScalarArray();
        var frames = Output.AsMultiArray(dimensions);

        return keys.Zip(frames, (key, val) => (key, SPARSE8.Create(val)));
    }

    /// <inheritdoc />
    IEnumerable<(float, SEGMENT)> IAnimationSampler<SEGMENT>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / Input.Count;

        var keys = Input.AsScalarArray();
        var frames = Output.AsMultiArray(dimensions);

        return keys.Zip(frames, (key, val) => (key, new ArraySegment<float>(val)));
    }

    /// <inheritdoc />
    IEnumerable<(float, float[])> IAnimationSampler<float[]>.GetLinearKeys()
    {
        Guard.IsFalse(InterpolationMode == AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / Input.Count;

        var keys = Input.AsScalarArray();
        var frames = Output.AsMultiArray(dimensions);

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (bool, bool, bool))> IAnimationSampler<bool>.GetCubicKeys()
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    IEnumerable<(float, (float, float, float))> IAnimationSampler<float>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsScalarArray());

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (Vector2, Vector2, Vector2))> IAnimationSampler<Vector2>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsVector2Array());

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (Vector3, Vector3, Vector3))> IAnimationSampler<Vector3>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsVector3Array());

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (Vector4, Vector4, Vector4))> IAnimationSampler<Vector4>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsVector4Array());

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (Quaternion, Quaternion, Quaternion))> IAnimationSampler<Quaternion>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsQuaternionArray());

        return keys.Zip(frames, (key, val) => (key, val));
    }

    /// <inheritdoc />
    IEnumerable<(float, (float[], float[], float[]))> IAnimationSampler<float[]>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / (Input.Count * 3);

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsMultiArray(dimensions));

        return keys.Zip(frames, (key, val) => (key, val));
    }

    IEnumerable<(float, (SEGMENT, SEGMENT, SEGMENT))> IAnimationSampler<SEGMENT>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / (Input.Count * 3);

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsMultiArray(dimensions));

        return keys.Zip(frames,
            (key, val) => (key, (new SEGMENT(val.TangentIn), new SEGMENT(val.Value), new SEGMENT(val.TangentOut))));
    }

    /// <inheritdoc />
    IEnumerable<(float, (SPARSE8, SPARSE8, SPARSE8))> IAnimationSampler<SPARSE8>.GetCubicKeys()
    {
        Guard.IsFalse(InterpolationMode != AnimationInterpolationMode.CUBICSPLINE, nameof(InterpolationMode));

        var dimensions = Output.Count / (Input.Count * 3);

        var keys = Input.AsScalarArray();
        var frames = _GroupByTangentValueTangent(Output.AsMultiArray(dimensions));

        return keys.Zip(frames, (key, val) => (key, SPARSE8.AsTuple(val.TangentIn, val.Value, val.TangentOut)));
    }

    /// <inheritdoc />
    ICurveSampler<bool> IAnimationSampler<bool>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<bool>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<float> IAnimationSampler<float>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<float>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<Vector2> IAnimationSampler<Vector2>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<Vector2>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<Vector3> IAnimationSampler<Vector3>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<Vector3>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<Vector4> IAnimationSampler<Vector4>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<Vector4>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<Quaternion> IAnimationSampler<Quaternion>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<Quaternion>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<SPARSE8> IAnimationSampler<SPARSE8>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<SPARSE8>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<float[]> IAnimationSampler<float[]>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<float[]>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    /// <inheritdoc />
    ICurveSampler<SEGMENT> IAnimationSampler<SEGMENT>.CreateCurveSampler(bool isolateMemory)
    {
        var xsampler = this as IAnimationSampler<SEGMENT>;

        switch (InterpolationMode)
        {
            case AnimationInterpolationMode.STEP: return xsampler.GetLinearKeys().CreateSampler(false, isolateMemory);
            case AnimationInterpolationMode.LINEAR: return xsampler.GetLinearKeys().CreateSampler(true, isolateMemory);
            case AnimationInterpolationMode.CUBICSPLINE: return xsampler.GetCubicKeys().CreateSampler(isolateMemory);
        }

        throw new NotImplementedException();
    }

    private static IEnumerable<(T TangentIn, T Value, T TangentOut)> _GroupByTangentValueTangent<T>(
        IEnumerable<T> collection)
    {
        using (var ptr = collection.GetEnumerator())
        {
            while (true)
            {
                if (!ptr.MoveNext()) break;
                var a = ptr.Current;
                if (!ptr.MoveNext()) break;
                var b = ptr.Current;
                if (!ptr.MoveNext()) break;
                var c = ptr.Current;

                yield return (a, b, c);
            }
        }
    }

    #endregion

    #region validation

    /// <inheritdoc />
    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .IsNullOrIndex("Input", _input, LogicalParent.LogicalParent.LogicalAccessors)
            .IsNullOrIndex("Output", _output, LogicalParent.LogicalParent.LogicalAccessors);
    }

    /// <inheritdoc />
    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (Output.Dimensions != DimensionType.SCALAR)
        {
            var outMult = InterpolationMode == AnimationInterpolationMode.CUBICSPLINE ? 3 : 1;

            validate.AreEqual("Output", Output.Count, Input.Count * outMult);
        }

        Input.ValidateAnimationInput(validate);
        Output.ValidateAnimationOutput(validate);
    }

    #endregion
}
