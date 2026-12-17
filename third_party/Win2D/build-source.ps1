# SPDX-License-Identifier: 0BSD
<#
.SYNOPSIS Builds the pinned Win2D production x64 DLL and AnyCPU projection.
.DESCRIPTION
Promoted from the successful 2026-10-24 r4 recipe. Run in a fresh PowerShell child
only after the integrator admits the SDK slot. No packaging or consumer adoption.
SourceRoot must be the single verified source tree at BuildOutputRoot/source.
Upstream-generated bin/obj/packages stay there; caches and logs stay beside it.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Restore','RestoreProjection','Build')][string]$Phase,
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$BuildOutputRoot
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$base = [IO.Path]::GetFullPath($BuildOutputRoot).TrimEnd('\','/')
$source = (Resolve-Path -LiteralPath $SourceRoot).Path.TrimEnd('\','/')
if ($source -ine (Join-Path $base 'source')) { throw 'SourceRoot must equal BuildOutputRoot/source; do not copy or relocate the acquired source.' }
$commit = '25680382dd2136779e10ea6084f0c5ba437ae288'
$acquisition = Get-Content -LiteralPath (Join-Path $base 'acquisition.json') -Raw | ConvertFrom-Json
if ($acquisition.commit -cne $commit -or $acquisition.officialTree -cne '1594242a34561b7d3c4a25b4914e52faa15c4d67' -or
    $acquisition.verifiedExtractedFileCount -ne 1174 -or $acquisition.allFilesMatchedOfficialGitBlobSha1 -ne $true -or
    $acquisition.sourceDirectory -ine $source) { throw 'The original complete source acquisition receipt does not match this tree.' }
if ((Get-Content -LiteralPath (Join-Path $source 'build\nuget\VERSION') -Raw).Trim() -cne '1.4.0') { throw 'Unexpected source version' }
if ((Get-FileHash -LiteralPath (Join-Path $source 'LICENSE.txt') -Algorithm SHA256).Hash -ine 'c3ba493105fa52657c4c60d9b1680da7c01b188a8665d7a823c2a187fd259808') { throw 'Source license drift' }
if ($env:NIGHTLY_WINAPPSDK_VERSION) { throw 'Clear NIGHTLY_WINAPPSDK_VERSION in the fresh child; this recipe requires the original dependencies.' }
$msbuild = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe'
if (!(Test-Path -LiteralPath $msbuild -PathType Leaf)) { throw 'The pinned Visual Studio MSBuild installation is unavailable.' }
$native = Join-Path $source 'winrt\dll\winrt.dll.uap.vcxproj'
$library = Join-Path $source 'winrt\lib\winrt.lib.uap.vcxproj'
$projection = Join-Path $source 'winrt\projection\winrt.projection.csproj'
# Process-local only. No machine config, feed, global package cache or SDK installation changes.
$env:DOTNET_MSBUILD_SDK_RESOLVER_SDKS_DIR = 'C:\Program Files\dotnet\sdk\10.0.401\Sdks'
$env:DOTNET_MSBUILD_SDK_RESOLVER_SDKS_VER = '10.0.401'
$env:DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR = 'C:\Program Files\dotnet'
$env:DOTNET_CLI_HOME = Join-Path $base 'dotnet-home'
$env:NUGET_PACKAGES = Join-Path $base 'packages-cache'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $base 'nuget-http'
$env:NUGET_SCRATCH = Join-Path $base 'nuget-scratch'
$env:NUGET_PLUGINS_CACHE_PATH = Join-Path $base 'nuget-plugins'
$env:CL = '/MP1'
$common = @('/nologo','/m:1','/nr:false','/v:minimal','/p:Configuration=Release','/p:ImportDirectoryPackagesProps=false','/p:ManagePackageVersionsCentrally=false','/p:BuildInParallel=false','/p:RestoreBuildInParallel=false','/p:UseSharedCompilation=false','/p:UseMultiToolTask=false','/p:CL_MPCount=1',"/p:RestoreConfigFile=$source\nuget.config","/p:RestorePackagesPath=$base\packages-cache","/p:RestoreRepositoryPath=$source\packages",'/p:NuGetInteractive=false','/p:EnableSourceControlManagerQueries=false',"/p:SourceRevisionId=$commit",'/p:RepositoryUrl=https://github.com/microsoft/Win2D','/p:RepositoryType=git')
$nativeProps = @('/p:Platform=x64','/p:PlatformToolset=v145','/p:VCToolsVersion=14.44.35207','/p:WindowsTargetPlatformVersion=10.0.26100.0','/p:WindowsTargetPlatformMinVersion=10.0.17763.0','/p:TargetPlatformMinVersion=10.0.17763.0','/p:ImportDirectoryBuildProps=false','/p:ImportDirectoryBuildTargets=false','/p:RestorePackagesConfig=true')
$managedProps = @('/p:Platform=AnyCPU',"/p:DirectoryBuildPropsPath=$source\winrt\projection\Directory.Build.props","/p:DirectoryBuildTargetsPath=$source\winrt\projection\Directory.Build.targets","/p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot\source-projection-input.targets","/p:Win2DVerifiedSourceRoot=$source",'/p:RestoreRecursive=false','/p:BuildProjectReferences=false','/p:ContinuousIntegrationBuild=true','/p:PublishRepositoryUrl=true')
$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ')
function Invoke-SourceMsBuild([string]$Project,[string[]]$Arguments) {
    & $msbuild $Project @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Source MSBuild phase failed with exit $LASTEXITCODE" }
}
Push-Location -LiteralPath $source
try {
    if ($Phase -ceq 'Restore' -or $Phase -ceq 'RestoreProjection') {
        if ($Phase -ceq 'Restore') {
            Invoke-SourceMsBuild $library ($common + $nativeProps + @('/t:Restore',"/bl:$base\restore-library-$runId.binlog"))
            Invoke-SourceMsBuild $native ($common + $nativeProps + @('/t:Restore',"/bl:$base\restore-dll-$runId.binlog"))
        }
        Invoke-SourceMsBuild $projection ($common + $managedProps + @('/t:Restore',"/bl:$base\restore-projection-$runId.binlog"))
    } else {
        # Stamp the acquired source commit, never the enclosing Shared Git HEAD.
        $obj = Join-Path $source 'obj'
        [IO.Directory]::CreateDirectory($obj) | Out-Null
        $versionHeader = "#define DLL_VERSION 1,4,0`n#define DLL_VERSION_STRING `"1.4.0`"`n#define DLL_VERSION_STRING_LONG `"1.4.0 ($commit)`"`n"
        [IO.File]::WriteAllText((Join-Path $obj 'Win2D.githash.txt'), "$commit`n", [Text.UTF8Encoding]::new($false))
        [IO.File]::WriteAllText((Join-Path $obj 'DllVersion.h'), $versionHeader, [Text.UTF8Encoding]::new($false))
        Invoke-SourceMsBuild $native ($common + $nativeProps + @('/t:Build','/p:IncludeVersionInfo=true',"/bl:$base\build-native-x64-$runId.binlog"))
        if (!(Test-Path -LiteralPath (Join-Path $source 'bin\uapx64\release\winrt.lib.uap\Microsoft.Graphics.Canvas.winmd') -PathType Leaf)) { throw 'Source native build did not produce its WinMD' }
        Invoke-SourceMsBuild $projection ($common + $managedProps + @('/t:Build',"/bl:$base\build-projection-$runId.binlog"))
        $artifacts = @('bin\uapx64\release\winrt.dll.uap\Microsoft.Graphics.Canvas.dll','bin\uapx64\release\winrt.dll.uap\Microsoft.Graphics.Canvas.winmd','bin\anycpu\release\winrt.projection\Microsoft.Graphics.Canvas.Interop.dll','obj\winrt.lib.uap\uapx64\release\Generated Files\Microsoft.Graphics.Canvas.h','obj\Win2D.githash.txt') | ForEach-Object {
            $path = Join-Path $source $_
            [ordered]@{ path = $_; bytes = (Get-Item -LiteralPath $path).Length; sha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() }
        }
        [ordered]@{ schema='win2d-source-build-v1'; sourceCommit=$commit; sourceRoot=$source; runId=$runId; artifacts=$artifacts } |
            ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $base "source-build-$runId.json") -Encoding utf8NoBOM
    }
} finally { Pop-Location }
