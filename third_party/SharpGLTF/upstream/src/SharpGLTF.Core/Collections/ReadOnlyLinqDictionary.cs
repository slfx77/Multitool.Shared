using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SharpGLTF.Collections;

/// <summary>
///     Wraps a standard dictionary, but performs a transform in the value
/// </summary>
/// <typeparam name="TKey">The dictionary key type.</typeparam>
/// <typeparam name="TValueIn">The internal value type.</typeparam>
/// <typeparam name="TValueOut">The exposed value type.</typeparam>
public readonly struct ReadOnlyLinqDictionary<TKey, TValueIn, TValueOut> : IReadOnlyDictionary<TKey, TValueOut>
{
    #region lifecycle

    public ReadOnlyLinqDictionary(IReadOnlyDictionary<TKey, TValueIn> dict, Converter<TValueIn, TValueOut> valConverter)
    {
        _Source = dict;
        _ValueConverter = valConverter;
    }

    #endregion

    #region data

    private readonly IReadOnlyDictionary<TKey, TValueIn> _Source;
    private readonly Converter<TValueIn, TValueOut> _ValueConverter;

    #endregion

    #region API

    public TValueOut this[TKey key] => _ValueConverter(_Source[key]);

    public IEnumerable<TKey> Keys => _Source.Keys;

    public IEnumerable<TValueOut> Values
    {
        get
        {
            var cvt = _ValueConverter;
            return _Source.Values.Select(item => cvt(item));
        }
    }

    public int Count => _Source.Count;

    public bool ContainsKey(TKey key)
    {
        return _Source.ContainsKey(key);
    }

    public bool TryGetValue(TKey key, out TValueOut value)
    {
        if (!_Source.TryGetValue(key, out var val))
        {
            value = default;
            return false;
        }

        value = _ValueConverter(val);
        return true;
    }

    public IEnumerator<KeyValuePair<TKey, TValueOut>> GetEnumerator()
    {
        var cvt = _ValueConverter;
        return _Source
            .Select(item => new KeyValuePair<TKey, TValueOut>(item.Key, cvt(item.Value)))
            .GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        var cvt = _ValueConverter;
        return _Source
            .Select(item => new KeyValuePair<TKey, TValueOut>(item.Key, cvt(item.Value)))
            .GetEnumerator();
    }

    #endregion
}
