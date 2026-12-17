<#
.SYNOPSIS Exercises analyzer profiles using isolated SDK projects and an analyzer that really throws.
.DESCRIPTION
Requires an installed .NET 10 SDK, its cached ILLink package, cached Roslyn 5.0 assemblies,
and the existing Roslynator 5.0.0/4.12.10 packages for the owned consumer configurations.
All generated projects, outputs, logs and the JSON receipt stay under Shared/TestOutput.
No production project is built, packed or published. Run after reserving a build slot.
#>
[CmdletBinding()]
param(
    [string]$DotnetCommand = 'dotnet',
    [string]$NuGetPackages = $(if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }),
    [ValidateRange(10, 600)][int]$CommandTimeoutSeconds = 120
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$sharedRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$commonProps = Join-Path $sharedRoot 'build/Multitool.Analyzers.props'
if (-not (Test-Path -LiteralPath $commonProps -PathType Leaf)) { throw "Analyzer policy is missing: $commonProps" }
$runName = 'analyzer-policy-{0}-{1}' -f (Get-Date -Format 'yyyyMMdd-HHmmss'), [Guid]::NewGuid().ToString('N').Substring(0, 8)
$fixtureRoot = Join-Path $sharedRoot "TestOutput/$runName"
$fixtureDirectory = Join-Path $fixtureRoot 'Fixture'
$analyzerDirectory = Join-Path $fixtureRoot 'ThrowingAnalyzer'
$logDirectory = Join-Path $fixtureRoot 'logs'
foreach ($directory in $fixtureRoot, $fixtureDirectory, $analyzerDirectory, $logDirectory) {
    [IO.Directory]::CreateDirectory($directory) | Out-Null
}
$receipt = [ordered]@{
    StartedUtc = [DateTime]::UtcNow.ToString('O')
    FixtureRoot = $fixtureRoot
    CommonProps = $commonProps
    CommonPropsSha256 = (Get-FileHash -LiteralPath $commonProps -Algorithm SHA256).Hash
    SdkVersion = $null
    ProfileEvaluations = [ordered]@{}
    CacheReuse = $null
    LockedRestore = $null
    QualityCoverage = [Collections.Generic.List[object]]::new()
    Checks = [Collections.Generic.List[object]]::new()
    Commands = [Collections.Generic.List[object]]::new()
    Passed = $false
    Failure = $null
}

function Write-FixtureFile {
    param([string]$Path, [string]$Content)
    [IO.File]::WriteAllText($Path, $Content, [Text.UTF8Encoding]::new($false))
}

function Invoke-FixtureDotnet {
    param([string]$Name, [string[]]$Arguments)
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $DotnetCommand
    $start.WorkingDirectory = $fixtureRoot
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Environment['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
    $start.Environment['DOTNET_NOLOGO'] = '1'
    # Exercise local profiles even on a CI host; CI guard cases pass explicit properties.
    $null = $start.Environment.Remove('CI')
    $null = $start.Environment.Remove('ContinuousIntegrationBuild')
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    $timer = [Diagnostics.Stopwatch]::StartNew()
    try {
        if (-not $process.Start()) { throw "Could not start dotnet for $Name." }
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($CommandTimeoutSeconds * 1000)) {
            $process.Kill($true)
            $process.WaitForExit()
            throw "Fixture command timed out after ${CommandTimeoutSeconds}s: $Name"
        }
        $output = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        $logPath = Join-Path $logDirectory "$Name.log"
        Write-FixtureFile $logPath $output
        $result = [pscustomobject]@{
            Name = $Name
            Arguments = $Arguments
            ExitCode = $process.ExitCode
            ElapsedSeconds = [Math]::Round($timer.Elapsed.TotalSeconds, 3)
            LogPath = $logPath
            Output = $output
        }
        $receipt.Commands.Add(($result | Select-Object Name, Arguments, ExitCode, ElapsedSeconds, LogPath))
        return $result
    }
    finally { $process.Dispose() }
}

function Confirm-Check {
    param([string]$Name, [bool]$Passed, [string]$Evidence)
    $receipt.Checks.Add([pscustomobject]@{ Name = $Name; Passed = $Passed; Evidence = $Evidence })
    if (-not $Passed) { throw "${Name}: $Evidence" }
    Write-Host "PASS $Name"
}

function Confirm-Command {
    param($Result, [bool]$ShouldSucceed, [string]$RequiredPattern)
    $matchesExit = if ($ShouldSucceed) { $Result.ExitCode -eq 0 } else { $Result.ExitCode -ne 0 }
    $matchesDiagnostic = -not $RequiredPattern -or $Result.Output -match $RequiredPattern
    Confirm-Check $Result.Name ($matchesExit -and $matchesDiagnostic) "Exit $($Result.ExitCode); log: $($Result.LogPath)"
}

function Get-FixtureArtifact {
    param([string]$Path)
    $file = Get-Item -LiteralPath $Path
    return [pscustomobject]@{
        Path = $file.FullName
        LastWriteUtcTicks = $file.LastWriteTimeUtc.Ticks
        Sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    }
}

try {
    $sdks = Invoke-FixtureDotnet 'installed-sdks' @('--list-sdks')
    Confirm-Command $sdks $true
    $sdkVersion = @($sdks.Output -split '\r?\n' | ForEach-Object {
        if ($_ -match '^(10\.\d+\.\d+)\s+\[') { [Version]$Matches[1] }
    } | Sort-Object -Descending | Select-Object -First 1)
    if ($sdkVersion.Count -ne 1) { throw 'This fixture requires an installed stable .NET 10 SDK.' }
    $receipt.SdkVersion = $sdkVersion[0].ToString()
    Write-FixtureFile (Join-Path $fixtureRoot 'global.json') (@{ sdk = @{ version = $receipt.SdkVersion; rollForward = 'disable' } } | ConvertTo-Json)

    $commonReference = Join-Path $NuGetPackages 'microsoft.codeanalysis.common/5.0.0/lib/net8.0/Microsoft.CodeAnalysis.dll'
    $csharpReference = Join-Path $NuGetPackages 'microsoft.codeanalysis.csharp/5.0.0/lib/net8.0/Microsoft.CodeAnalysis.CSharp.dll'
    foreach ($reference in $commonReference, $csharpReference) {
        if (-not (Test-Path -LiteralPath $reference -PathType Leaf)) { throw "Cached Roslyn 5.0 reference is missing: $reference" }
    }
    $escapedProps = [Security.SecurityElement]::Escape($commonProps)
    $escapedCommon = [Security.SecurityElement]::Escape($commonReference)
    $escapedCsharp = [Security.SecurityElement]::Escape($csharpReference)

    # Shadow repository discovery; only this explicit import supplies the policy under test.
    Write-FixtureFile (Join-Path $fixtureRoot 'Directory.Build.props') @"
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
    <NuGetAudit>false</NuGetAudit>
    <MultitoolEnableAnalyzerPackages Condition="'`$(FixtureQualityCoverage)' == 'true'">true</MultitoolEnableAnalyzerPackages>
  </PropertyGroup>
  <PropertyGroup Condition="'`$(FixtureRequestPackagingAnalysis)' == 'true'">
    <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
    <EnableSingleFileAnalyzer>true</EnableSingleFileAnalyzer>
    <EnableAotAnalyzer>true</EnableAotAnalyzer>
    <PublishTrimmed>true</PublishTrimmed>
    <PublishSingleFile>true</PublishSingleFile>
  </PropertyGroup>
  <Import Project="$escapedProps" />
</Project>
"@
    Write-FixtureFile (Join-Path $fixtureRoot 'Directory.Build.targets') '<Project />'
    Write-FixtureFile (Join-Path $fixtureRoot 'Directory.Packages.props') '<Project />'
    Write-FixtureFile (Join-Path $fixtureRoot '.editorconfig') "root = true`n"
    # All package inputs must already be cached. Keep restore local and deterministic.
    Write-FixtureFile (Join-Path $fixtureRoot 'NuGet.Config') '<configuration><packageSources><clear /></packageSources></configuration>'
    Write-FixtureFile (Join-Path $analyzerDirectory 'Directory.Build.props') @'
<Project>
  <PropertyGroup>
    <EnableNETAnalyzers>false</EnableNETAnalyzers>
    <RunAnalyzers>false</RunAnalyzers>
    <NuGetAudit>false</NuGetAudit>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
'@
    $analyzerProject = Join-Path $analyzerDirectory 'ThrowingAnalyzer.csproj'
    Write-FixtureFile $analyzerProject @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup>
    <Reference Include="Microsoft.CodeAnalysis"><HintPath>$escapedCommon</HintPath><Private>false</Private></Reference>
    <Reference Include="Microsoft.CodeAnalysis.CSharp"><HintPath>$escapedCsharp</HintPath><Private>false</Private></Reference>
  </ItemGroup>
</Project>
"@
    Write-FixtureFile (Join-Path $analyzerDirectory 'ThrowingAnalyzer.cs') @'
using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThrowingAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FIX0001", "Fixture analyzer", "Fixture analyzer", "Validation",
        DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(_ => throw new InvalidOperationException("ANALYZER_POLICY_EXPECTED_EXCEPTION"));
    }
}
'@
    $fixtureProject = Join-Path $fixtureDirectory 'AnalyzerPolicyFixture.csproj'
    Write-FixtureFile $fixtureProject @'
<Project Sdk="Microsoft.NET.Sdk" InitialTargets="FixtureConsumerInitial">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <IsPackable>true</IsPackable>
    <PackageId>Multitool.AnalyzerPolicyFixture</PackageId>
    <Version>1.0.0</Version>
    <UseAppHost>false</UseAppHost>
  </PropertyGroup>
  <ItemGroup Condition="'$(InjectThrowingAnalyzer)' == 'true'">
    <Analyzer Include="../ThrowingAnalyzer/bin/Release/net10.0/ThrowingAnalyzer.dll" />
  </ItemGroup>
  <Target Name="FixtureConsumerInitial">
    <Message Importance="high" Text="FIXTURE_CONSUMER_INITIAL_TARGET" />
  </Target>
  <!-- Windows App SDK gathers this same SDK output group during ordinary builds. -->
  <Target Name="FixtureCollectPublishInputs" AfterTargets="Build"
          Condition="'$(FixtureCollectPublishInputs)' == 'true'" DependsOnTargets="ComputeFilesToPublish">
    <Message Importance="high" Text="FIXTURE_PUBLISH_INPUTS_COLLECTED" />
  </Target>
  <Target Name="FixtureRejectCompilation" BeforeTargets="CoreCompile"
          Condition="'$(FixtureRejectCompilation)' == 'true'">
    <Error Text="FIXTURE_UNEXPECTED_DISTRIBUTION_COMPILATION" />
  </Target>
</Project>
'@
    $fixtureSource = Join-Path $fixtureDirectory 'Program.cs'
    $validSource = 'internal static class Program { private static void Main() { } }'
    Write-FixtureFile $fixtureSource $validSource

    $propertyNames = 'AnalyzerProfile,BaseIntermediateOutputPath,BaseOutputPath,IntermediateOutputPath,OutputPath,RunAnalyzersDuringBuild,EnableNETAnalyzers,EnforceCodeStyleInBuild,WarningsAsErrors,EnableTrimAnalyzer,EnableSingleFileAnalyzer,EnableAotAnalyzer,PublishTrimmed,PublishSingleFile'
    foreach ($profile in 'Development', 'Full', 'Fast') {
        $evaluation = Invoke-FixtureDotnet "evaluate-$profile" @('msbuild', $fixtureProject, '-nologo', "-getProperty:$propertyNames", "-p:AnalyzerProfile=$profile", '-p:Configuration=Release', '-p:FixtureRequestPackagingAnalysis=true')
        Confirm-Command $evaluation $true
        $values = ($evaluation.Output | ConvertFrom-Json).Properties
        $receipt.ProfileEvaluations[$profile] = $values
        $enabled = if ($profile -eq 'Fast') { 'false' } else { 'true' }
        Confirm-Check "$profile code analysis flags" ($values.RunAnalyzersDuringBuild -eq $enabled -and $values.EnforceCodeStyleInBuild -eq $enabled -and $values.EnableNETAnalyzers -eq 'true') ($values | ConvertTo-Json -Compress)
        Confirm-Check "$profile analyzer exceptions fail" (($values.WarningsAsErrors -split ';') -contains 'AD0001' -and ($values.WarningsAsErrors -split ';') -contains 'AD0002') $values.WarningsAsErrors
        $packagingEnabled = if ($profile -eq 'Full') { 'true' } else { 'false' }
        Confirm-Check "$profile packaging analysis schedule" ($values.EnableTrimAnalyzer -eq $packagingEnabled -and $values.EnableSingleFileAnalyzer -eq $packagingEnabled -and $values.EnableAotAnalyzer -eq $packagingEnabled) ($values | ConvertTo-Json -Compress)
        Confirm-Check "$profile runtime publishing settings retained" ($values.PublishTrimmed -eq 'true' -and $values.PublishSingleFile -eq 'true') ($values | ConvertTo-Json -Compress)
    }
    foreach ($property in 'BaseIntermediateOutputPath', 'BaseOutputPath', 'IntermediateOutputPath', 'OutputPath') {
        $paths = @('Development', 'Full', 'Fast' | ForEach-Object {
            [IO.Path]::GetFullPath((Join-Path $fixtureDirectory $receipt.ProfileEvaluations[$_].$property)).TrimEnd('/', '\')
        })
        Confirm-Check "$property differs across profiles" (@($paths | Select-Object -Unique).Count -eq 3) ($paths -join '; ')
    }
    $fullPaths = $receipt.ProfileEvaluations.Full
    Confirm-Check 'Full retains established base paths' ($fullPaths.BaseIntermediateOutputPath.Replace('\', '/') -eq 'obj/' -and $fullPaths.BaseOutputPath.Replace('\', '/') -eq 'bin/') ($fullPaths | ConvertTo-Json -Compress)

    $buildOptions = @('-c', 'Release', '--nologo', '-v:minimal', '-m:1', '-p:UseSharedCompilation=false', '-p:BuildInParallel=false')
    Confirm-Command (Invoke-FixtureDotnet 'build-throwing-analyzer' (@('build', $analyzerProject) + $buildOptions)) $true
    Confirm-Command (Invoke-FixtureDotnet 'build-Full-cache-baseline' (@('build', $fixtureProject, '-p:AnalyzerProfile=Full') + $buildOptions)) $true
    $fullBefore = @('IntermediateOutputPath', 'OutputPath' | ForEach-Object {
        Get-FixtureArtifact (Join-Path $fixtureDirectory "$($fullPaths.$_)/AnalyzerPolicyFixture.dll")
    })
    $developmentSuccess = Invoke-FixtureDotnet 'build-Development' (@('build', $fixtureProject, '-p:AnalyzerProfile=Development', '-p:FixtureCollectPublishInputs=true') + $buildOptions)
    Confirm-Command $developmentSuccess $true
    Confirm-Check 'Development ordinary build collects publish inputs' ($developmentSuccess.Output.Contains('FIXTURE_PUBLISH_INPUTS_COLLECTED')) $developmentSuccess.LogPath
    $fastSuccess = Invoke-FixtureDotnet 'Fast-skips-throwing-analyzer' (@('build', $fixtureProject, '-p:AnalyzerProfile=Fast', '-p:InjectThrowingAnalyzer=true', '-p:FixtureCollectPublishInputs=true') + $buildOptions)
    Confirm-Command $fastSuccess $true
    Confirm-Check 'Fast emits no analyzer failure' ($fastSuccess.Output -notmatch '\bAD0001\b') $fastSuccess.LogPath
    Confirm-Check 'Fast ordinary build collects publish inputs' ($fastSuccess.Output.Contains('FIXTURE_PUBLISH_INPUTS_COLLECTED')) $fastSuccess.LogPath
    Confirm-Check 'Imported policy preserves consumer initial targets' ($developmentSuccess.Output.Contains('FIXTURE_CONSUMER_INITIAL_TARGET') -and $fastSuccess.Output.Contains('FIXTURE_CONSUMER_INITIAL_TARGET')) "$($developmentSuccess.LogPath); $($fastSuccess.LogPath)"

    foreach ($profile in 'Development', 'Fast') {
        $outputAssembly = Join-Path $fixtureDirectory "$($receipt.ProfileEvaluations[$profile].OutputPath)/AnalyzerPolicyFixture.dll"
        Confirm-Check "$profile emits its separate assembly" (Test-Path -LiteralPath $outputAssembly -PathType Leaf) $outputAssembly
    }
    # No source/project/analyzer inputs change between these four builds. Check the
    # compiler's intermediate DLL as well as its output copy: identical deterministic
    # bytes alone would not prove that the Full compilation was reused.
    Confirm-Command (Invoke-FixtureDotnet 'Full-reuses-cache-after-Development-and-Fast' (@('build', $fixtureProject, '-p:AnalyzerProfile=Full') + $buildOptions)) $true
    $fullAfter = @($fullBefore | ForEach-Object { Get-FixtureArtifact $_.Path })
    $receipt.CacheReuse = [ordered]@{ Before = $fullBefore; After = $fullAfter }
    for ($index = 0; $index -lt $fullBefore.Count; $index++) {
        $before = $fullBefore[$index]
        $after = $fullAfter[$index]
        Confirm-Check "Full preserves original assembly $index" ($before.LastWriteUtcTicks -eq $after.LastWriteUtcTicks -and $before.Sha256 -eq $after.Sha256) $before.Path
    }

    # The cache probe deliberately leaves Full up to date. Force a compilation
    # here so adding the synthetic analyzer cannot be hidden by incremental reuse.
    $fullFailure = Invoke-FixtureDotnet 'Full-rejects-throwing-analyzer' (@('build', $fixtureProject, '-t:Rebuild', '-p:AnalyzerProfile=Full', '-p:InjectThrowingAnalyzer=true') + $buildOptions)
    Confirm-Command $fullFailure $false '\berror AD0001\b'
    Confirm-Check 'Full executed the injected analyzer' ($fullFailure.Output.Contains('ThrowingAnalyzer') -and $fullFailure.Output.Contains('ANALYZER_POLICY_EXPECTED_EXCEPTION')) $fullFailure.LogPath

    Write-FixtureFile $fixtureSource 'internal static class Program { private static void Main() { MissingFixtureType value = null; } }'
    $compilerFailure = Invoke-FixtureDotnet 'Fast-still-rejects-compiler-errors' (@('build', $fixtureProject, '-p:AnalyzerProfile=Fast', '-p:InjectThrowingAnalyzer=true') + $buildOptions)
    Confirm-Command $compilerFailure $false '\berror CS0246\b'
    Write-FixtureFile $fixtureSource $validSource
    Confirm-Command (Invoke-FixtureDotnet 'build-Full-valid-source' (@('build', $fixtureProject, '-p:AnalyzerProfile=Full') + $buildOptions)) $true

    $bypass = Invoke-FixtureDotnet 'Full-rejects-analysis-disable-override' @('msbuild', $fixtureProject, '-nologo', '-t:ValidateMultitoolAnalyzerProfile', '-p:AnalyzerProfile=Full', '-p:RunAnalyzers=false')
    Confirm-Command $bypass $false 'Development and Full require code analysis'
    foreach ($property in 'RunAnalyzers', 'RunAnalyzersDuringBuild') {
        $fastOverride = Invoke-FixtureDotnet "Fast-rejects-$property-override" @('msbuild', $fixtureProject, '-nologo', '-t:ValidateMultitoolAnalyzerProfile', '-p:AnalyzerProfile=Fast', "-p:${property}=true")
        Confirm-Command $fastOverride $false 'Fast skips build analysis'
    }
    foreach ($ciProperty in 'CI', 'ContinuousIntegrationBuild') {
        $ciDefaults = Invoke-FixtureDotnet "$ciProperty-defaults-to-Full" @('msbuild', $fixtureProject, '-nologo', '-t:ValidateMultitoolAnalyzerProfile', "-p:${ciProperty}=true")
        Confirm-Command $ciDefaults $true
        foreach ($override in 'SkipAnalyzers=true', 'AnalyzerProfile=Development') {
            $ciBypass = Invoke-FixtureDotnet "$ciProperty-rejects-$override" @('msbuild', $fixtureProject, '-nologo', '-t:ValidateMultitoolAnalyzerProfile', "-p:${ciProperty}=true", "-p:$override")
            Confirm-Command $ciBypass $false 'CI builds require AnalyzerProfile=Full'
        }
    }
    $packagingGuards = @(
        @{ Feature = 'PublishTrimmed'; Analyzer = 'EnableTrimAnalyzer'; Message = 'Full requires trimming analysis' }
        @{ Feature = 'IsTrimmable'; Analyzer = 'EnableTrimAnalyzer'; Message = 'Full requires trimming analysis' }
        @{ Feature = 'PublishSingleFile'; Analyzer = 'EnableSingleFileAnalyzer'; Message = 'Full requires single-file analysis' }
        @{ Feature = 'PublishAot'; Analyzer = 'EnableAotAnalyzer'; Message = 'Full requires AOT analysis' }
        @{ Feature = 'IsAotCompatible'; Analyzer = 'EnableAotAnalyzer'; Message = 'Full requires AOT analysis' }
    )
    foreach ($guard in $packagingGuards) {
        $packagingBypass = Invoke-FixtureDotnet "Full-requires-$($guard.Analyzer)-for-$($guard.Feature)" @('msbuild', $fixtureProject, '-nologo', '-t:ValidateMultitoolAnalyzerProfile', '-p:AnalyzerProfile=Full', "-p:$($guard.Feature)=true", "-p:$($guard.Analyzer)=false")
        Confirm-Command $packagingBypass $false $guard.Message
    }

    # Single-file publishing alone must retain the SDK's implicit ILLink package
    # when its analyzer is deferred. Trimming/AOT would independently retain it
    # and conceal this lock-graph regression, so leave both explicitly disabled.
    $singleFileDirectory = Join-Path $fixtureRoot 'SingleFile'
    [IO.Directory]::CreateDirectory($singleFileDirectory) | Out-Null
    $singleFileProject = Join-Path $singleFileDirectory 'SingleFile.csproj'
    Write-FixtureFile $singleFileProject @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <PublishSingleFile>true</PublishSingleFile>
    <PublishTrimmed>false</PublishTrimmed>
    <PublishAot>false</PublishAot>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
</Project>
'@
    $restoreOptions = @('--nologo', '-v:minimal', '--packages', $NuGetPackages)
    Confirm-Command (Invoke-FixtureDotnet 'single-file-initial-Full-restore' (@('restore', $singleFileProject, '-p:AnalyzerProfile=Full') + $restoreOptions)) $true
    $lockPath = Join-Path $singleFileDirectory 'packages.lock.json'
    $lockHash = (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash
    $fullAssets = Get-Content -LiteralPath (Join-Path $singleFileDirectory 'obj/project.assets.json') -Raw | ConvertFrom-Json
    $ilLinkPackage = @($fullAssets.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'Microsoft.NET.ILLink.Tasks/*' })
    Confirm-Check 'Single-file fixture includes the implicit ILLink package' ($ilLinkPackage.Count -eq 1) ($ilLinkPackage -join '; ')
    $receipt.LockedRestore = [ordered]@{ LockPath = $lockPath; Sha256 = $lockHash; ILLinkPackage = $ilLinkPackage; Profiles = @('Full', 'Development', 'Fast', 'Full') }
    foreach ($profile in 'Development', 'Fast', 'Full') {
        $locked = Invoke-FixtureDotnet "single-file-locked-$profile-restore" (@('restore', $singleFileProject, '--locked-mode', '--force-evaluate', "-p:AnalyzerProfile=$profile") + $restoreOptions)
        Confirm-Command $locked $true
        $assetsPath = Join-Path $singleFileDirectory "$($receipt.ProfileEvaluations[$profile].BaseIntermediateOutputPath)/project.assets.json"
        $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
        $retainsPackage = $assets.libraries.PSObject.Properties.Name -contains $ilLinkPackage[0]
        $retainsLock = (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash -eq $lockHash
        Confirm-Check "$profile preserves the single-file package lock graph" ($retainsPackage -and $retainsLock) $assetsPath
    }
    foreach ($action in 'publish', 'pack') {
        foreach ($profile in 'Development', 'Fast') {
            foreach ($noBuild in $true, $false) {
                $name = if ($noBuild) { "$profile-blocks-$action" } else { "$profile-blocks-$action-before-build" }
                $refusedDirectory = Join-Path $fixtureRoot "distribution/refused/$name"
                $arguments = @($action, $fixtureProject, '--no-restore', '-c', 'Release', '--nologo', '-v:minimal',
                    "-p:AnalyzerProfile=$profile", '-p:FixtureRejectCompilation=true', '-o', $refusedDirectory,
                    "-p:NuspecOutputPath=$refusedDirectory")
                if ($noBuild) { $arguments += '--no-build' }
                $blocked = Invoke-FixtureDotnet $name $arguments
                Confirm-Command $blocked $false 'Publishing and packing require AnalyzerProfile=Full'
                $artifacts = @(Get-ChildItem -LiteralPath $refusedDirectory -Recurse -File -ErrorAction SilentlyContinue)
                Confirm-Check "$name leaves no distribution artifacts" ($artifacts.Count -eq 0) $refusedDirectory
            }
        }
        $distributionDirectory = Join-Path $fixtureRoot "distribution/$action"
        $allowed = Invoke-FixtureDotnet "Full-allows-$action" @($action, $fixtureProject, '--no-build', '--no-restore', '-c', 'Release', '--nologo', '-v:minimal', '-p:AnalyzerProfile=Full', '-o', $distributionDirectory)
        Confirm-Command $allowed $true
        $expectedFile = if ($action -eq 'pack') { 'Multitool.AnalyzerPolicyFixture.1.0.0.nupkg' } else { 'AnalyzerPolicyFixture.dll' }
        Confirm-Check "Full $action produces fixture artifact" (Test-Path -LiteralPath (Join-Path $distributionDirectory $expectedFile) -PathType Leaf) $distributionDirectory
    }
    # Direct target invocation does not supply the CLI intent flags. Its actual
    # dependency graph must still refuse before writing publish or package output.
    foreach ($target in 'Publish', 'Pack', 'GenerateNuspec') {
        foreach ($profile in 'Development', 'Fast') {
            $name = "$profile-blocks-direct-$target-no-build"
            $refusedDirectory = Join-Path $fixtureRoot "distribution/refused/$name"
            $blocked = Invoke-FixtureDotnet $name @('msbuild', $fixtureProject, '-nologo', '-v:minimal',
                "-t:$target", '-p:NoBuild=true', '-p:Configuration=Release', "-p:AnalyzerProfile=$profile",
                '-p:_IsPublishing=false', '-p:_IsPacking=false', "-p:PublishDir=$refusedDirectory/",
                "-p:PackageOutputPath=$refusedDirectory", "-p:NuspecOutputPath=$refusedDirectory")
            Confirm-Command $blocked $false 'Publishing and packing require AnalyzerProfile=Full'
            $artifacts = @(Get-ChildItem -LiteralPath $refusedDirectory -Recurse -File -ErrorAction SilentlyContinue)
            Confirm-Check "$name leaves no distribution artifacts" ($artifacts.Count -eq 0) $refusedDirectory
        }
    }

    # One positive/negative compilation per existing Roslynator version proves actual
    # diagnostics, rather than just the spelling of configuration keys. No Sonar
    # analyzer is loaded or used as an oracle. Manual review obligations remain open.
    $coverageRules = @('CA1849', 'CA1062', 'CA2000', 'CA2213', 'CA1508', 'CA2016', 'IDE0011', 'IDE0055', 'IDE1006', 'RCS1238')
    foreach ($roslynatorVersion in '5.0.0', '4.12.10') {
        $packagePath = Join-Path $NuGetPackages "roslynator.analyzers/$roslynatorVersion/roslynator.analyzers.nuspec"
        Confirm-Check "Roslynator $roslynatorVersion is cached" (Test-Path -LiteralPath $packagePath -PathType Leaf) $packagePath
        $coverageDirectory = Join-Path $fixtureRoot "QualityCoverage-$roslynatorVersion"
        [IO.Directory]::CreateDirectory($coverageDirectory) | Out-Null
        $coverageProject = Join-Path $coverageDirectory 'QualityCoverage.csproj'
        Write-FixtureFile $coverageProject @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Update="Roslynator.Analyzers" Version="$roslynatorVersion" /></ItemGroup>
</Project>
"@
        Write-FixtureFile (Join-Path $coverageDirectory 'Positive.cs') @'
using System;
using System.Threading;
using System.Threading.Tasks;

namespace QualityCoverage.Positive;

public sealed class bad_type
{
    public static string Dereference(object value) => value.ToString();

    public static async Task BlockAsync(Task pending)
    {
        pending.Wait();
        await Task.Yield();
    }

    public static void Leak()
    {
        var owned = new DisposableResource();
        owned.Touch();
    }

    public static bool DeadCondition(int value)
    {
        if (value != 0)
        {
            return true;
        }
        return value != 0;
    }

    public static Task IgnoreCancellationAsync(CancellationToken cancellationToken) => Task.Delay(1);

    public static int AmbiguousScope(bool value)
    {
        if (value)
            return 1;
            return 2;
    }

    public static int NestedConditional(bool first, bool second)
    {
        return first?1:second?2:3;
    }
}

public sealed class LeakingOwner : IDisposable
{
    private readonly DisposableResource _owned = new DisposableResource();

    public void Dispose()
    {
    }

    public void Touch() => _owned.Touch();
}

internal sealed class DisposableResource : IDisposable
{
    public void Touch()
    {
    }

    public void Dispose()
    {
    }
}
'@
        Write-FixtureFile (Join-Path $coverageDirectory 'Negative.cs') @'
using System;
using System.Threading;
using System.Threading.Tasks;

namespace QualityCoverage.Negative;

public sealed class ValidType
{
    public static string Dereference(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.ToString();
    }

    public static async Task AwaitAsync(Task pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        await pending.ConfigureAwait(false);
    }

    public static void DisposeLocal()
    {
        using var owned = new DisposableResource();
        owned.Touch();
    }

    public static bool LiveCondition(int value) => value != 0;

    public static Task ForwardCancellationAsync(CancellationToken cancellationToken) => Task.Delay(1, cancellationToken);

    public static int ExplicitScope(bool value)
    {
        if (value)
        {
            return 1;
        }

        return 2;
    }

    public static int SimpleConditional(bool first) => first ? 1 : 2;
}

public sealed class DisposingOwner : IDisposable
{
    private readonly DisposableResource _owned = new DisposableResource();

    public void Dispose() => _owned.Dispose();

    public void Touch() => _owned.Touch();
}

internal sealed class DisposableResource : IDisposable
{
    public void Touch()
    {
    }

    public void Dispose()
    {
    }
}
'@
        $coverageProperties = @('-p:AnalyzerProfile=Full', '-p:FixtureQualityCoverage=true')
        $coverageEvaluation = Invoke-FixtureDotnet "quality-$roslynatorVersion-inputs" (@('msbuild', $coverageProject, '-nologo', '-getItem:PackageReference,GlobalAnalyzerConfigFiles') + $coverageProperties)
        Confirm-Command $coverageEvaluation $true
        $coverageItems = ($coverageEvaluation.Output | ConvertFrom-Json).Items
        $packageIds = @($coverageItems.PackageReference | ForEach-Object { $_.Identity })
        Confirm-Check "quality-$roslynatorVersion excludes Sonar" ($packageIds -notcontains 'SonarAnalyzer.CSharp' -and $packageIds -contains 'Roslynator.Analyzers') ($packageIds -join '; ')
        $roslynatorItems = @($coverageItems.PackageReference | Where-Object { $_.Identity -eq 'Roslynator.Analyzers' })
        Confirm-Check "quality-$roslynatorVersion selects the exact package version" ($roslynatorItems.Count -eq 1 -and $roslynatorItems[0].Version -eq $roslynatorVersion) $coverageEvaluation.LogPath
        $configPath = Join-Path $sharedRoot 'build/Multitool.Quality.globalconfig'
        $configPaths = @($coverageItems.GlobalAnalyzerConfigFiles | ForEach-Object { [IO.Path]::GetFullPath($_.Identity) })
        Confirm-Check "quality-$roslynatorVersion imports canonical baseline" ($configPaths -contains [IO.Path]::GetFullPath($configPath)) ($configPaths -join '; ')
        $coverageResult = Invoke-FixtureDotnet "quality-$roslynatorVersion-positive-and-negative" (@('build', $coverageProject, '--packages', $NuGetPackages) + $coverageProperties + $buildOptions)
        Confirm-Command $coverageResult $true
        foreach ($rule in $coverageRules) {
            $positivePattern = 'Positive\.cs\(\d+,\d+\): warning ' + $rule + '\b'
            $negativePattern = 'Negative\.cs\(\d+,\d+\): warning ' + $rule + '\b'
            Confirm-Check "quality-$roslynatorVersion detects $rule" ($coverageResult.Output -match $positivePattern) $coverageResult.LogPath
            Confirm-Check "quality-$roslynatorVersion accepts corrected $rule" ($coverageResult.Output -notmatch $negativePattern) $coverageResult.LogPath
        }
        $receipt.QualityCoverage.Add([pscustomobject]@{ RoslynatorVersion = $roslynatorVersion; Rules = $coverageRules; LogPath = $coverageResult.LogPath; ConfigSha256 = (Get-FileHash -LiteralPath $configPath -Algorithm SHA256).Hash })
    }
    $receipt.Passed = $true
}
catch {
    $receipt.Failure = $_.Exception.Message
    throw
}
finally {
    $receipt['FinishedUtc'] = [DateTime]::UtcNow.ToString('O')
    $receiptPath = Join-Path $fixtureRoot 'receipt.json'
    Write-FixtureFile $receiptPath ($receipt | ConvertTo-Json -Depth 12)
    Write-Host "Analyzer policy receipt: $receiptPath"
}
