using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SharpGLTF.Diagnostics;

internal sealed class _CollectionDebugProxy<T>
{
    private readonly ICollection<T> _Collection;
    // https://referencesource.microsoft.com/#mscorlib/system/collections/generic/debugview.cs,29

    public _CollectionDebugProxy(ICollection<T> collection)
    {
        _Collection = collection ?? throw new ArgumentNullException(nameof(collection));
    }

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    public T[] Items
    {
        get
        {
            var items = new T[_Collection.Count];
            _Collection.CopyTo(items, 0);
            return items;
        }
    }
}
