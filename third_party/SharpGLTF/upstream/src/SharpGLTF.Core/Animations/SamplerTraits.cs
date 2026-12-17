using System.Numerics;
using SEGMENT = System.ArraySegment<float>;
using SPARSE = SharpGLTF.Transforms.SparseWeight8;

namespace SharpGLTF.Animations;

internal static class SamplerTraits
{
    public static readonly ISamplerTraits<bool> Boolean = new _Boolean();
    public static readonly ISamplerTraits<float> Scalar = new _Scalar();
    public static readonly ISamplerTraits<Vector2> Vector2 = new _Vector2();
    public static readonly ISamplerTraits<Vector3> Vector3 = new _Vector3();
    public static readonly ISamplerTraits<Vector4> Vector4 = new _Vector4();
    public static readonly ISamplerTraits<Quaternion> Quaternion = new _Quaternion();
    public static readonly ISamplerTraits<float[]> Array = new _Array();
    public static readonly ISamplerTraits<SPARSE> Sparse = new _Sparse();
    public static readonly ISamplerTraits<SEGMENT> Segment = new _Segment();

    private sealed class _Boolean : ISamplerTraits<bool>
    {
        public bool Clone(bool value)
        {
            return value;
        }

        public bool InterpolateLinear(bool left, bool right, float amount)
        {
            return amount < 0.5f ? left : right;
        }

        public bool InterpolateCubic(bool start, bool outgoingTangent, bool end, bool incomingTangent, float amount)
        {
            return amount < 0.5f ? start : end;
        }
    }

    private sealed class _Scalar : ISamplerTraits<float>
    {
        public float Clone(float value)
        {
            return value;
        }

        public float InterpolateLinear(float left, float right, float amount)
        {
            return left * (1f - amount) + right * amount;
        }

        public float InterpolateCubic(float start, float outgoingTangent, float end, float incomingTangent,
            float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Vector2 : ISamplerTraits<Vector2>
    {
        public Vector2 Clone(Vector2 value)
        {
            return value;
        }

        public Vector2 InterpolateLinear(Vector2 left, Vector2 right, float amount)
        {
            return System.Numerics.Vector2.Lerp(left, right, amount);
        }

        public Vector2 InterpolateCubic(Vector2 start, Vector2 outgoingTangent, Vector2 end, Vector2 incomingTangent,
            float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Vector3 : ISamplerTraits<Vector3>
    {
        public Vector3 Clone(Vector3 value)
        {
            return value;
        }

        public Vector3 InterpolateLinear(Vector3 left, Vector3 right, float amount)
        {
            return System.Numerics.Vector3.Lerp(left, right, amount);
        }

        public Vector3 InterpolateCubic(Vector3 start, Vector3 outgoingTangent, Vector3 end, Vector3 incomingTangent,
            float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Vector4 : ISamplerTraits<Vector4>
    {
        public Vector4 Clone(Vector4 value)
        {
            return value;
        }

        public Vector4 InterpolateLinear(Vector4 left, Vector4 right, float amount)
        {
            return System.Numerics.Vector4.Lerp(left, right, amount);
        }

        public Vector4 InterpolateCubic(Vector4 start, Vector4 outgoingTangent, Vector4 end, Vector4 incomingTangent,
            float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Quaternion : ISamplerTraits<Quaternion>
    {
        public Quaternion Clone(Quaternion value)
        {
            return value;
        }

        public Quaternion InterpolateLinear(Quaternion left, Quaternion right, float amount)
        {
            return System.Numerics.Quaternion.Slerp(left, right, amount);
        }

        public Quaternion InterpolateCubic(Quaternion start, Quaternion outgoingTangent, Quaternion end,
            Quaternion incomingTangent, float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Array : ISamplerTraits<float[]>
    {
        public float[] Clone(float[] value)
        {
            return (float[])value.Clone();
        }

        public float[] InterpolateLinear(float[] left, float[] right, float amount)
        {
            return CurveSampler.InterpolateLinear(left, right, amount);
        }

        public float[] InterpolateCubic(float[] start, float[] outgoingTangent, float[] end, float[] incomingTangent,
            float amount)
        {
            return CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }

    private sealed class _Segment : ISamplerTraits<SEGMENT>
    {
        public SEGMENT Clone(SEGMENT value)
        {
            return new SEGMENT(value.ToArray());
        }

        public SEGMENT InterpolateLinear(SEGMENT left, SEGMENT right, float amount)
        {
            return new SEGMENT(CurveSampler.InterpolateLinear(left, right, amount));
        }

        public SEGMENT InterpolateCubic(SEGMENT start, SEGMENT outgoingTangent, SEGMENT end, SEGMENT incomingTangent,
            float amount)
        {
            return new SEGMENT(CurveSampler.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount));
        }
    }

    private sealed class _Sparse : ISamplerTraits<SPARSE>
    {
        public SPARSE Clone(SPARSE value)
        {
            return value;
        }

        public SPARSE InterpolateLinear(SPARSE left, SPARSE right, float amount)
        {
            return SPARSE.InterpolateLinear(left, right, amount);
        }

        public SPARSE InterpolateCubic(SPARSE start, SPARSE outgoingTangent, SPARSE end, SPARSE incomingTangent,
            float amount)
        {
            return SPARSE.InterpolateCubic(start, outgoingTangent, end, incomingTangent, amount);
        }
    }
}
