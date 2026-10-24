# SPDX-License-Identifier: 0BSD
#requires -Version 7.2
<#
.SYNOPSIS Acquires and verifies the pinned Win2D source into a new workspace.
.DESCRIPTION
Source acquisition only. Downloads one pinned official archive, extracts once,
and reconstructs its complete Git tree before issuing acquisition.json. Does not
invoke Git, restore, build, packaging, SDK installation or consumer changes.
Use a new BuildOutputRoot. Failures leave their workspace for inspection and do
not issue an acquisition receipt; do not reuse or merge a failed workspace.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$BuildOutputRoot)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$commit = '25680382dd2136779e10ea6084f0c5ba437ae288'
$expectedTree = '1594242a34561b7d3c4a25b4914e52faa15c4d67'
$expectedArchiveSha256 = '38818c99e2655737be1d45aa06803f43fd57ce195ff189b9231f41a65233a945'
$expectedLicenseSha256 = 'c3ba493105fa52657c4c60d9b1680da7c01b188a8665d7a823c2a187fd259808'
$url = "https://codeload.github.com/microsoft/Win2D/zip/$commit"
$maxArchiveBytes = 67108864L
$maxExpandedBytes = 268435456L
$maxEntries = 10000
$downloadSeconds = 120
$base = [IO.Path]::GetFullPath($BuildOutputRoot).TrimEnd('\','/')
if (Test-Path -LiteralPath $base) { throw 'BuildOutputRoot already exists. Choose a new workspace; existing source and receipts are never replaced.' }
$parent = [IO.Path]::GetDirectoryName($base)
if (!$parent -or !(Test-Path -LiteralPath $parent -PathType Container)) { throw 'The parent of BuildOutputRoot must already exist.' }
$source = Join-Path $base 'source'
$archivePath = Join-Path $base 'source.zip'
[IO.Directory]::CreateDirectory($base) | Out-Null

function Get-GitObjectHash([string]$Kind, [IO.Stream]$InputStream, [long]$Length) {
    $hash = [Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA1)
    try {
        $hash.AppendData([Text.Encoding]::UTF8.GetBytes("$Kind $Length`0"))
        $buffer = [byte[]]::new(65536)
        while (($read = $InputStream.Read($buffer, 0, $buffer.Length)) -gt 0) { $hash.AppendData($buffer, 0, $read) }
        return ,($hash.GetHashAndReset())
    } finally { $hash.Dispose() }
}

function Get-GitTreeHash([string]$Directory) {
    $items = [Collections.Generic.List[object]]::new()
    foreach ($entry in [IO.DirectoryInfo]::new($Directory).EnumerateFileSystemInfos()) {
        if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Unexpected reparse point: $($entry.FullName)" }
        $isDirectory = ($entry.Attributes -band [IO.FileAttributes]::Directory) -ne 0
        $key = $entry.Name
        if ($isDirectory) { $key += '/' }
        $items.Add([pscustomobject]@{ Entry = $entry; IsDirectory = $isDirectory; SortKey = [Text.Encoding]::UTF8.GetBytes($key) })
    }
    # Git compares unsigned UTF-8 name bytes, with a trailing slash for a tree.
    $items.Sort([Comparison[object]]{
        param($left, $right)
        $length = [Math]::Min($left.SortKey.Length, $right.SortKey.Length)
        for ($i = 0; $i -lt $length; $i++) {
            $difference = [int]$left.SortKey[$i] - [int]$right.SortKey[$i]
            if ($difference -ne 0) { return $difference }
        }
        return $left.SortKey.Length - $right.SortKey.Length
    })
    $payload = [IO.MemoryStream]::new()
    try {
        foreach ($item in $items) {
            if ($item.IsDirectory) {
                $mode = '40000'
                $objectHash = Get-GitTreeHash $item.Entry.FullName
            } else {
                $mode = '100644'
                $file = [IO.File]::OpenRead($item.Entry.FullName)
                try { $objectHash = Get-GitObjectHash 'blob' $file $file.Length } finally { $file.Dispose() }
            }
            $header = [Text.Encoding]::UTF8.GetBytes("$mode $($item.Entry.Name)`0")
            $payload.Write($header, 0, $header.Length)
            $payload.Write($objectHash, 0, $objectHash.Length)
        }
        $payload.Position = 0
        return ,(Get-GitObjectHash 'tree' $payload $payload.Length)
    } finally { $payload.Dispose() }
}

# Do not follow redirects: this entrypoint contacts only the pinned codeload URL.
$handler = [Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$client = [Net.Http.HttpClient]::new($handler)
$cancellation = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds($downloadSeconds))
$response = $null
try {
    $client.Timeout = [Threading.Timeout]::InfiniteTimeSpan
    $response = $client.GetAsync($url, [Net.Http.HttpCompletionOption]::ResponseHeadersRead, $cancellation.Token).GetAwaiter().GetResult()
    if ([int]$response.StatusCode -ne 200) { throw "Pinned archive request returned HTTP $([int]$response.StatusCode); redirects are not accepted." }
    if ($response.Content.Headers.ContentLength -gt $maxArchiveBytes) { throw 'Archive exceeds the download bound.' }
    $inputStream = $response.Content.ReadAsStreamAsync($cancellation.Token).GetAwaiter().GetResult()
    try {
        $outputStream = [IO.File]::Open($archivePath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try {
            $buffer = [byte[]]::new(65536)
            $archiveBytes = 0L
            while (($read = $inputStream.ReadAsync($buffer, 0, $buffer.Length, $cancellation.Token).GetAwaiter().GetResult()) -gt 0) {
                $archiveBytes += $read
                if ($archiveBytes -gt $maxArchiveBytes) { throw 'Archive exceeds the download bound.' }
                $outputStream.Write($buffer, 0, $read)
            }
        } finally { $outputStream.Dispose() }
    } finally { $inputStream.Dispose() }
} finally {
    if ($null -ne $response) { $response.Dispose() }
    $client.Dispose()
    $cancellation.Dispose()
}
if ($archiveBytes -ne 3137808 -or (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ine $expectedArchiveSha256) {
    throw 'Archive size or SHA-256 differs from the verified pinned acquisition.'
}

[IO.Directory]::CreateDirectory($source) | Out-Null
$sourcePrefix = $source + [IO.Path]::DirectorySeparatorChar
$zipPrefix = "Win2D-$commit/"
$destinations = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$zip = [IO.Compression.ZipFile]::OpenRead($archivePath)
$fileCount = 0
$expandedBytes = 0L
try {
    if ($zip.Entries.Count -gt $maxEntries) { throw 'Archive exceeds the entry-count bound.' }
    foreach ($entry in $zip.Entries) {
        if (!$entry.FullName.StartsWith($zipPrefix, [StringComparison]::Ordinal)) { throw 'Archive entry is outside the pinned root.' }
        $relative = $entry.FullName.Substring($zipPrefix.Length)
        if ($relative.Length -eq 0) { continue }
        $isDirectory = $relative.EndsWith('/', [StringComparison]::Ordinal)
        $relative = $relative.TrimEnd('/')
        $parts = $relative.Split('/')
        foreach ($part in $parts) {
            if ($part.Length -eq 0 -or $part -eq '.' -or $part -eq '..' -or
                $part.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0 -or $part.Contains('\') -or
                $part.EndsWith('.') -or $part.EndsWith(' ') -or
                $part -match '^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)') { throw "Unsafe archive name: $($entry.FullName)" }
        }
        $destination = [IO.Path]::GetFullPath((Join-Path $source ($parts -join [IO.Path]::DirectorySeparatorChar)))
        if (!$destination.StartsWith($sourcePrefix, [StringComparison]::OrdinalIgnoreCase) -or !$destinations.Add($destination)) { throw 'Archive destination escapes the source or collides with another entry.' }
        $unixMode = ($entry.ExternalAttributes -shr 16) -band 0xF000
        if ($isDirectory) {
            if ($unixMode -ne 0 -and $unixMode -ne 0x4000) { throw 'Archive directory has an unsupported file type.' }
            [IO.Directory]::CreateDirectory($destination) | Out-Null
            continue
        }
        if ($unixMode -ne 0 -and $unixMode -ne 0x8000) { throw 'Archive contains an unsupported file type.' }
        if ($entry.Length -gt $maxExpandedBytes - $expandedBytes) { throw 'Archive exceeds the expanded-size bound.' }
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
        $inputStream = $entry.Open()
        try {
            $outputStream = [IO.File]::Open($destination, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try {
                $fileBytes = 0L
                $buffer = [byte[]]::new(65536)
                while (($read = $inputStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
                    $fileBytes += $read
                    $expandedBytes += $read
                    if ($expandedBytes -gt $maxExpandedBytes -or $fileBytes -gt $entry.Length) { throw 'Expanded archive data exceeds its bound or declared length.' }
                    $outputStream.Write($buffer, 0, $read)
                }
                if ($fileBytes -ne $entry.Length) { throw 'Archive file is truncated.' }
            } finally { $outputStream.Dispose() }
        } finally { $inputStream.Dispose() }
        $fileCount++
    }
} finally { $zip.Dispose() }
if ($fileCount -ne 1174 -or $expandedBytes -ne 9732992) { throw 'Extracted file count or size differs from the verified pinned source.' }
$tree = [Convert]::ToHexString((Get-GitTreeHash $source)).ToLowerInvariant()
if ($tree -cne $expectedTree) { throw "Complete source Git tree mismatch: $tree" }
if ((Get-Content -LiteralPath (Join-Path $source 'build/nuget/VERSION') -Raw).Trim() -cne '1.4.0') { throw 'Unexpected source version.' }
$licensePath = Join-Path $source 'LICENSE.txt'
if ((Get-FileHash -LiteralPath $licensePath -Algorithm SHA256).Hash -ine $expectedLicenseSha256) { throw 'Source license differs from the verified original.' }
# The archive is the only removed file, and is owned by this new workspace.
Remove-Item -LiteralPath $archivePath
$receipt = [ordered]@{
    schema = 'win2d-official-source-acquisition-v1'
    commit = $commit
    officialTree = $expectedTree
    sourceUrl = $url
    sourceDirectory = $source
    archiveSha256 = $expectedArchiveSha256
    archiveBytes = $archiveBytes
    verifiedExtractedFileCount = $fileCount
    verifiedExpandedBytes = $expandedBytes
    allFilesMatchedOfficialGitBlobSha1 = $true
    archiveRemovedAfterVerification = $true
    version = '1.4.0'
    rootLicense = [ordered]@{ path = $licensePath; sha256 = $expectedLicenseSha256 }
    sourceIntegrity = [ordered]@{
        method = 'Reconstruct complete Git tree from extracted file bytes, names, 100644 blob modes and 40000 directory modes; compare with pinned official tree.'
        reconstructedTree = $tree
    }
    noBuildRestoreCompilerInstallOrConsumerMutation = $true
    bounds = [ordered]@{ archiveBytes = $maxArchiveBytes; expandedBytes = $maxExpandedBytes; archiveEntries = $maxEntries; downloadOverallSeconds = $downloadSeconds }
}
$receiptPath = Join-Path $base 'acquisition.json'
$receiptStream = [IO.File]::Open($receiptPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
try {
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($receipt | ConvertTo-Json -Depth 5) + [Environment]::NewLine)
    $receiptStream.Write($bytes, 0, $bytes.Length)
} finally { $receiptStream.Dispose() }
Write-Output "Verified Win2D source: $source"
Write-Output "Acquisition receipt: $receiptPath"
