using System;
using System.Collections.Generic;

namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>Gets or sets an optional factory for already populated standard animation input storage.</summary>
    /// <remarks>
    ///     Null preserves independent upstream allocation. A factory must return a view owned by this model,
    ///     with exactly four bytes per input, zero byte stride and no target. Its bytes must preserve the supplied
    ///     Float32 values exactly. The factory owns copying and cancellation; it must not retain caller-owned input
    ///     storage or mutate a view after returning it. Each sampler still receives a distinct accessor.
    ///     Scope this callback to exclusive graph construction and clear it afterwards. It is not serialized or cloned.
    /// </remarks>
    public Func<IReadOnlyList<float>, BufferView> AnimationInputBufferFactory { get; set; }

    /// <summary>
    ///     Creates a new <see cref="Accessor" /> instance
    ///     and adds it to <see cref="ModelRoot.LogicalAccessors" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Accessor" /> instance.</returns>
    public Accessor CreateAccessor(string name = null)
    {
        var accessor = new Accessor
        {
            Name = name
        };

        _accessors.Add(accessor);

        return accessor;
    }
}
