// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>What a piece of code is, for its color.</summary>
public enum CodeTokenKind
{
    /// <summary>Spaces and anything without a color of its own.</summary>
    Text,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A quoted text.</summary>
    String,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A word of the language, such as <c>if</c>.</summary>
    Keyword,

    /// <summary>A type, or the name a script or block gets.</summary>
    Type,

    /// <summary>A command or function.</summary>
    Command,

    /// <summary>A variable.</summary>
    Variable,

    /// <summary>A name that stands for a record.</summary>
    Reference,

    /// <summary>Any other name.</summary>
    Argument,

    /// <summary>An operator or bracket.</summary>
    Operator
}
