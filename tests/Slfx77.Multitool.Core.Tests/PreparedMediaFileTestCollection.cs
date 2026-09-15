using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Serializes preparation tests whose cleanup assertions observe the shared temporary-media parent directory.</summary>
[CollectionDefinition("Prepared media files", DisableParallelization = true)]
public sealed class PreparedMediaFileTestCollection { }
