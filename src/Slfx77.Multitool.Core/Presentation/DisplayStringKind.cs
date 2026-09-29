namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Defines ascending string-domain order independently of either comparison partner.</summary>
internal enum DisplayStringKind
{
    /// <summary>Ordinary text, including empty and unrecognized timing/size captions.</summary>
    Text,

    /// <summary>A quantity recognized by the existing byte-size display parser.</summary>
    ByteSize,

    /// <summary>A quantity recognized by the existing minute-second or hour-minute-second parser.</summary>
    Duration
}
