param(
    [Parameter(Mandatory)][string]$AssemblyPath,
    [Parameter(Mandatory)][string]$SourceRoot,
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$assembly = (Resolve-Path -LiteralPath $AssemblyPath).Path
$sourceDirectory = [IO.Path]::GetFullPath($SourceRoot).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
$pdb = [IO.Path]::ChangeExtension($assembly, '.pdb')
$documents = @()
$verified = 0
$virtualGenerated = 0
$pdbStream = [IO.File]::OpenRead($pdb)
try {
    $provider = [System.Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream($pdbStream)
    try {
        $reader = $provider.GetMetadataReader()
        $id = [byte[]]@($reader.DebugMetadataHeader.Id)
        $pdbGuid = [Guid]::new([byte[]]$id[0..15])
        foreach ($handle in $reader.Documents) {
            $document = $reader.GetDocument($handle)
            $path = $reader.GetString($document.Name)
            $algorithm = switch ($reader.GetGuid($document.HashAlgorithm).ToString()) {
                '8829d00f-11b8-4213-878b-770e8597ac16' { 'SHA256' }
                'ff1816ec-aa5e-4d10-87f7-6f4963833460' { 'SHA1' }
                default { throw "Unsupported source hash algorithm for $path" }
            }
            $compiledHash = [Convert]::ToHexString($reader.GetBlobBytes($document.Hash))
            $kind = 'VerifiedFile'
            if ([IO.File]::Exists($path)) {
                $actualHash = (Get-FileHash -LiteralPath $path -Algorithm $algorithm).Hash
                if ($compiledHash -ne $actualHash) { throw "Compiled source differs from current file: $path" }
                $verified++
            } else {
                $normalized = $path.Replace('\', '/')
                # Roslyn generators normally keep generated source in memory. The PDB
                # records a virtual obj path and checksum without writing that file.
                # Record that limit explicitly; missing authored source is never accepted.
                $isGenerated = $path.StartsWith($sourceDirectory, [StringComparison]::OrdinalIgnoreCase) -and
                    $normalized.Contains('/obj/') -and $normalized.EndsWith('.g.cs', [StringComparison]::OrdinalIgnoreCase)
                if (-not $isGenerated) { throw "Compiled source document is unavailable: $path" }
                $kind = 'VirtualGeneratedDocument'
                $virtualGenerated++
            }
            $documents += @{ Path = $path; Algorithm = $algorithm; CompiledHash = $compiledHash; Kind = $kind }
        }
    } finally { $provider.Dispose() }
} finally { $pdbStream.Dispose() }
$peStream = [IO.File]::OpenRead($assembly)
try {
    $peReader = [System.Reflection.PortableExecutable.PEReader]::new($peStream)
    try {
        $matchedPdb = $false
        foreach ($entry in $peReader.ReadDebugDirectory()) {
            if ($entry.Type -eq [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::CodeView) {
                $matchedPdb = $matchedPdb -or ($peReader.ReadCodeViewDebugDirectoryData($entry).Guid -eq $pdbGuid)
            }
        }
        if (-not $matchedPdb) { throw "PDB does not belong to assembly: $assembly" }
    } finally { $peReader.Dispose() }
} finally { $peStream.Dispose() }
$result = [PSCustomObject]@{
    AssemblyPath = $assembly
    AssemblySha256 = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
    PdbSha256 = (Get-FileHash -LiteralPath $pdb -Algorithm SHA256).Hash
    PdbGuid = $pdbGuid.ToString()
    VerifiedSourceFiles = $verified
    VirtualGeneratedDocuments = $virtualGenerated
    SourceDocuments = $documents
}
if ($OutputPath) { $result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath -Encoding utf8 }
$result
