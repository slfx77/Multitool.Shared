using System.Collections;
using System.Collections.Generic;

namespace SharpGLTF.Memory;

internal struct EncodedArrayEnumerator<T> : IEnumerator<T>
{
    #region lifecycle

    public EncodedArrayEnumerator(IReadOnlyList<T> accessor)
    {
        _Accessor = accessor;
        _Count = accessor.Count;
        _Index = -1;
    }

    public void Dispose()
    {
    }

    #endregion

    #region data

    private readonly IReadOnlyList<T> _Accessor;
    private readonly int _Count;
    private int _Index;

    #endregion

    #region API

    public T Current => _Accessor[_Index];

    object IEnumerator.Current => _Accessor[_Index];

    public bool MoveNext()
    {
        ++_Index;
        return _Index < _Count;
    }

    public void Reset()
    {
        _Index = -1;
    }

    #endregion
}
