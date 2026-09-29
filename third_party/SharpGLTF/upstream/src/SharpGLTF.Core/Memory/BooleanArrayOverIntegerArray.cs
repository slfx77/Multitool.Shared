using System;
using System.Collections;
using System.Collections.Generic;

namespace SharpGLTF.Memory;

internal readonly struct BooleanArrayOverIntegerArray : IAccessorArray<bool>
{
    public BooleanArrayOverIntegerArray(IAccessorArray<uint> source) : this()
    {
        _Source = source;
    }

    private readonly IAccessorArray<uint> _Source;

    public bool this[int index]
    {
        get => _Source[index] != 0;
        set => _Source[index] = value ? (uint)1 : 0;
    }

    public bool IsReadOnly => true;

    public int Count => _Source.Count;

    public bool Contains(bool item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(bool item)
    {
        var value = item ? (uint)1 : 0;
        return _Source.IndexOf(value);
    }

    public void CopyTo(bool[] array, int arrayIndex)
    {
        for (var i = 0; i < Count; ++i)
        {
            array[i + arrayIndex] = this[i];
        }
    }

    public IEnumerator<bool> GetEnumerator()
    {
        var c = _Source.Count;
        for (var i = 0; i < c; ++i) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        var c = _Source.Count;
        for (var i = 0; i < c; ++i) yield return this[i];
    }

    void IList<bool>.Insert(int index, bool item)
    {
        throw new NotSupportedException();
    }

    void IList<bool>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<bool>.Add(bool item)
    {
        throw new NotSupportedException();
    }

    void ICollection<bool>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<bool>.Remove(bool item)
    {
        throw new NotSupportedException();
    }
}
