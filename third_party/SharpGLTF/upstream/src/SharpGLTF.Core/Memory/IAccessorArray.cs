using System.Collections.Generic;

namespace SharpGLTF.Memory;

/// <summary>
///     Represents a readable and sometimes writeable(*) array of elements
/// </summary>
/// <typeparam name="T">
///     For Index Buffers: <see cref="uint" /><br />
///     For Vertex Buffers: <see cref="System.Numerics.Vector2" />, <see cref="System.Numerics.Vector3" />,
///     <see cref="System.Numerics.Vector4" /> and so on.<br />
///     For animations and other plain data: <see cref="float" />, <see cref="System.Numerics.Quaternion" />,
///     <see cref="System.Numerics.Quaternion" /> and so on.<br />
/// </typeparam>
/// <remarks>
///     <para>
///         This interface is exposed by <see cref="Schema2.Accessor" /> to easily encode/decode packed and strided
///         elements
///     </para>
///     <para>
///         Implemented by:<br />
///         <see cref="SparseArray{T}" /> (Read Only)<br />
///         <see cref="IntegerArray" /><br />
///         <see cref="ScalarArray" /><br />
///         <see cref="Vector2Array" /><br />
///         <see cref="Vector3Array" /><br />
///         <see cref="Vector4Array" /><br />
///         <see cref="QuaternionArray" /><br />
///         <see cref="Matrix2x2Array" /><br />
///         <see cref="Matrix3x2Array" /><br />
///         <see cref="Matrix3x3Array" /><br />
///         <see cref="Matrix4x3Array" /><br />
///         <see cref="Matrix4x3Array" /><br />
///     </para>
/// </remarks>
public interface IAccessorArray<T> : IReadOnlyList<T>, IList<T>
{
    // Because this.Count and this[index] exist at both at IList<T> and IReadOnlyList<T>,
    // attempting to use them may cause an ambiguity error. This will be fixed in Net10.        
    // see:
    // https://github.com/dotnet/runtime/issues/31001#issuecomment-2942678308
    // https://github.com/dotnet/runtime/pull/115802

    new T this[int index] { get; set; }
    new int Count { get; }
}
