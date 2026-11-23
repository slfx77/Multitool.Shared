

// Preserves references compiled against Media before process ownership moved to Processing.
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Media.Processes;

[assembly: TypeForwardedTo(typeof(MediaProcessInputFile))]
[assembly: TypeForwardedTo(typeof(MediaProcessOptions))]
[assembly: TypeForwardedTo(typeof(MediaProcessResult))]
[assembly: TypeForwardedTo(typeof(MediaProcessRunner))]
[assembly: TypeForwardedTo(typeof(StreamingMediaProcess))]
[assembly: TypeForwardedTo(typeof(StreamingMediaProcessOptions))]
