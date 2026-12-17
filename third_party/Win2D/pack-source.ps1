# SPDX-License-Identifier: 0BSD
<#
.SYNOPSIS Prepares or packs an immutable, local, x64-only source Win2D package.
.DESCRIPTION
Prepare emits only a derived nuspec and input hash manifest; no payload staging.
Pack requires explicit existing NuGet or .NET SDK tools and a successful source build
receipt. SDK admission, package execution, consumer restore/adoption and publication
are separate integrator decisions. This script changes no feeds, pins or locks.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Prepare','Pack')][string]$Phase,
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$BuildOutputRoot,
    [Parameter(Mandatory)][ValidatePattern('^1\.4\.0-multitool\.source\.x64\.[0-9]{8}\.[1-9][0-9]*$')][string]$Version,
    [Parameter(Mandatory)][string]$BuildReceipt,
    [string]$NuGetExe,
    [string]$DotNetExe,
    [string]$SdkMSBuild
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($Phase -ceq 'Pack') {
    if ($NuGetExe) {
        if ($DotNetExe -or $SdkMSBuild) { throw 'Select NuGetExe or DotNetExe/SdkMSBuild, not both.' }
        if (!(Test-Path -LiteralPath $NuGetExe -PathType Leaf)) { throw 'NuGetExe does not exist.' }
    } else {
        if (!$DotNetExe -or !$SdkMSBuild -or
            !(Test-Path -LiteralPath $DotNetExe -PathType Leaf) -or
            !(Test-Path -LiteralPath $SdkMSBuild -PathType Leaf) -or
            !(Test-Path -LiteralPath (Join-Path (Split-Path -Parent $SdkMSBuild) 'NuGet.Build.Tasks.Pack.dll') -PathType Leaf)) {
            throw 'Pack requires existing NuGetExe or explicit DotNetExe and SDK MSBuild.dll with its pack task; no tools are downloaded.'
        }
    }
}
$base = [IO.Path]::GetFullPath($BuildOutputRoot).TrimEnd('\','/')
$source = (Resolve-Path -LiteralPath $SourceRoot).Path.TrimEnd('\','/')
if ($source -ine (Join-Path $base 'source')) { throw 'SourceRoot must equal BuildOutputRoot/source.' }
$commit = '25680382dd2136779e10ea6084f0c5ba437ae288'
$receipt = Get-Content -LiteralPath $BuildReceipt -Raw | ConvertFrom-Json
if ($receipt.schema -cne 'win2d-source-build-v1' -or $receipt.sourceCommit -cne $commit -or $receipt.sourceRoot -ine $source) { throw 'A successful source build receipt for this exact source root is required.' }
foreach ($artifact in $receipt.artifacts) {
    $path = [IO.Path]::GetFullPath((Join-Path $source $artifact.path))
    if (!$path.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Build receipt artifact escapes SourceRoot.' }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $artifact.sha256) { throw "Build artifact drift: $path" }
}
$originalNuspec = Join-Path $source 'build\nuget\Microsoft.Graphics.Win2D.nuspec'
if ((Get-FileHash -LiteralPath $originalNuspec -Algorithm SHA256).Hash -ine 'bc20418dcf9f4301f31474628afd5197174da4d43653484f52ebee47dea719f4') { throw 'Upstream nuspec drift' }
if ((Get-FileHash -LiteralPath (Join-Path $source 'LICENSE.txt') -Algorithm SHA256).Hash -ine 'c3ba493105fa52657c4c60d9b1680da7c01b188a8665d7a823c2a187fd259808') { throw 'Source license drift' }
[xml]$spec = Get-Content -LiteralPath $originalNuspec -Raw
$ns = $spec.DocumentElement.NamespaceURI
$metadata = $spec.package.metadata
$metadata.version = $Version
$metadata.title = 'Win2D source build for Multitool (local x64 candidate)'
$metadata.description = "Local x64-only build from Microsoft Win2D source commit $commit. Independently built; not an official Microsoft binary release."
$metadata.RemoveChild($metadata.SelectSingleNode("*[local-name()='licenseUrl']")) | Out-Null
$metadata.RemoveChild($metadata.SelectSingleNode("*[local-name()='owners']")) | Out-Null
$metadata.requireLicenseAcceptance = 'false'
$license = $spec.CreateElement('license', $ns)
$license.SetAttribute('type', 'file')
$license.InnerText = 'LICENSE.txt'
$metadata.AppendChild($license) | Out-Null
$repository = $spec.CreateElement('repository', $ns)
$repository.SetAttribute('type','git')
$repository.SetAttribute('url','https://github.com/microsoft/Win2D')
$repository.SetAttribute('commit',$commit)
$metadata.AppendChild($repository) | Out-Null
foreach ($file in @($spec.package.files.file)) {
    if ($file.target -match '(^|\\)(x86|arm64)(\\|$)|(^|\\)win-(x86|arm64)(\\|$)') {
        $spec.package.files.RemoveChild($file) | Out-Null
        continue
    }
    # The original all-architecture nuspec obtains shared metadata from x86.
    $file.src = Join-Path $source ($file.src -replace 'UAPx86','uapx64')
}
foreach ($entry in @(@{src=(Join-Path $source 'LICENSE.txt'); target='LICENSE.txt'},@{src=(Join-Path $PSScriptRoot 'NOTICE.md'); target='NOTICE.md'},@{src=(Join-Path $PSScriptRoot 'UPSTREAM.json'); target='UPSTREAM.json'})) {
    $node = $spec.CreateElement('file', $ns)
    $node.SetAttribute('src',$entry.src)
    $node.SetAttribute('target',$entry.target)
    $spec.package.files.AppendChild($node) | Out-Null
}
$inputs = @($spec.package.files.file | ForEach-Object {
    if (!(Test-Path -LiteralPath $_.src -PathType Leaf)) { throw "Missing package input: $($_.src)" }
    if ($_.src.StartsWith((Join-Path $source 'bin') + '\',[StringComparison]::OrdinalIgnoreCase) -or $_.src.StartsWith((Join-Path $source 'obj') + '\',[StringComparison]::OrdinalIgnoreCase)) {
        $relative = [IO.Path]::GetRelativePath($source, $_.src)
        if (!@($receipt.artifacts | Where-Object path -IEQ $relative).Count) { throw "Generated package input absent from source build receipt: $relative" }
    }
    [ordered]@{ target=$_.target; source=$_.src; bytes=(Get-Item -LiteralPath $_.src).Length; sha256=(Get-FileHash -LiteralPath $_.src -Algorithm SHA256).Hash.ToLowerInvariant() }
})
$outputKind = if ($Phase -ceq 'Prepare') { 'package-preparation' } else { 'packages-local' }
$packageRoot = Join-Path $base "$outputKind\$Version"
if (Test-Path -LiteralPath $packageRoot) { throw 'This version already has a preparation/output directory. Choose a new immutable version.' }
[IO.Directory]::CreateDirectory($packageRoot) | Out-Null
$nuspecPath = Join-Path $packageRoot 'Microsoft.Graphics.Win2D.nuspec'
$spec.Save($nuspecPath)
[ordered]@{ schema='win2d-source-package-inputs-v1'; packageId='Microsoft.Graphics.Win2D'; version=$Version; architecture='x64'; sourceCommit=$commit; buildReceipt=[IO.Path]::GetFullPath($BuildReceipt); files=$inputs; requestedPhase=$Phase } |
    ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $packageRoot 'inputs.json') -Encoding utf8NoBOM
if ($Phase -ceq 'Pack') {
    if ($NuGetExe) {
        & $NuGetExe pack $nuspecPath -OutputDirectory $packageRoot -NonInteractive
    } else {
        $projectionAssets = Join-Path $source 'obj\winrt.projection\anycpu\release'
        & $DotNetExe $SdkMSBuild (Join-Path $PSScriptRoot 'pack-nuspec.proj') -t:PackNuspec -nologo -v:minimal -m:1 -nr:false `
            "-p:NuspecFile=$nuspecPath" "-p:NuspecBasePath=$packageRoot" "-p:PackageOutputPath=$packageRoot" "-p:RestoreOutputPath=$projectionAssets"
    }
    if ($LASTEXITCODE -ne 0) { throw "NuGet pack failed with exit $LASTEXITCODE" }
    $package = Join-Path $packageRoot "Microsoft.Graphics.Win2D.$Version.nupkg"
    [ordered]@{ schema='win2d-source-package-result-v1'; path=$package; bytes=(Get-Item -LiteralPath $package).Length; sha256=(Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant() } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $packageRoot 'package.json') -Encoding utf8NoBOM
    Write-Host "Created local candidate: $package"
} else { Write-Host "Prepared only: $nuspecPath" }
