using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SharpGLTF.Memory;

public readonly struct ZeroAccessorArray<T> : IAccessorArray<T>
{
    static ZeroAccessorArray()
    {
        _Default = default;
        if (typeof(T) == typeof(float[])) _Default = (T)(object)Array.Empty<T>();
    }

    public ZeroAccessorArray(int count)
    {
        Count = count;
    }

    private static readonly T _Default;

    public bool IsReadOnly => true;

    public T this[int index]
    {
        get => _Default;
        set => throw new NotSupportedException();
    }

    public int Count { get; }

    public int IndexOf(T item)
    {
        return Count > 0 && item.Equals(_Default) ? 0 : -1;
    }

    public bool Contains(T item)
    {
        return Count > 0 && item.Equals(_Default);
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        for (var i = 0; i < Count; ++i)
        {
            array[i + arrayIndex] = default;
        }
    }

    public IEnumerator<T> GetEnumerator()
    {
        return Enumerable.Repeat(_Default, Count).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return Enumerable.Repeat(_Default, Count).GetEnumerator();
    }

    void IList<T>.Insert(int index, T item)
    {
        throw new NotSupportedException();
    }

    void IList<T>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<T>.Add(T item)
    {
        throw new NotSupportedException();
    }

    void ICollection<T>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<T>.Remove(T item)
    {
        throw new NotSupportedException();
    }
}
