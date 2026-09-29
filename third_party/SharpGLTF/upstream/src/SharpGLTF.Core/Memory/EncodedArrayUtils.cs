using System.Collections.Generic;

namespace SharpGLTF.Memory;

internal static class EncodedArrayUtils
{
    public static void _CopyTo(this IEnumerable<int> src, IList<uint> dst, int dstOffset = 0)
    {
        using (var ptr = src.GetEnumerator())
        {
            while (dstOffset < dst.Count && ptr.MoveNext())
            {
                dst[dstOffset++] = (uint)ptr.Current;
            }
        }
    }

    public static void _CopyTo(this IEnumerable<bool> src, IList<uint> dst, int dstOffset = 0)
    {
        using (var ptr = src.GetEnumerator())
        {
            while (dstOffset < dst.Count && ptr.MoveNext())
            {
                dst[dstOffset++] = (byte)(ptr.Current ? 1 : 0);
            }
        }
    }

    public static void _CopyTo<T>(this IEnumerable<T> src, IList<T> dst, int dstOffset = 0)
    {
        using (var ptr = src.GetEnumerator())
        {
            while (dstOffset < dst.Count && ptr.MoveNext())
            {
                dst[dstOffset++] = ptr.Current;
            }
        }
    }

    public static int _FirstIndexOf<T>(this IReadOnlyList<T> src, T value)
    {
        var comparer = EqualityComparer<T>.Default;

        var c = src.Count;

        for (var i = 0; i < c; ++i)
        {
            if (comparer.Equals(src[i], value)) return i;
        }

        return -1;
    }
}
