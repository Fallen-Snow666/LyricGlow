[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$OutputDirectory = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $root "release"
}
elseif (-not [IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory = Join-Path $root $OutputDirectory
}

$bundled = Join-Path $root ".dotnet\dotnet.exe"
$command = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
$candidates = @()
if ($command) { $candidates += $command.Source }
$candidates += $bundled
$dotnet = $null
foreach ($candidate in ($candidates | Select-Object -Unique)) {
    if (-not (Test-Path $candidate -PathType Leaf)) { continue }
    $sdks = @(& $candidate --list-sdks 2>$null)
    if ($LASTEXITCODE -eq 0 -and $sdks.Count -gt 0) {
        $dotnet = $candidate
        break
    }
}
if (-not $dotnet) {
    throw "No .NET SDK found. Install the .NET 8 SDK or place a local SDK at .dotnet/dotnet.exe."
}

$project = Join-Path $root "src\LyricGlow\LyricGlow.csproj"
$targetExe = Join-Path $OutputDirectory "QQMusicLyricGlow.exe"
if (Test-Path $targetExe -PathType Leaf) {
    try {
        $probe = [IO.File]::Open($targetExe, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        $probe.Dispose()
    }
    catch {
        throw "The output executable is in use. Close the running LyricGlow instance or pass a different -OutputDirectory. Target: $targetExe"
    }
}

Write-Host "Publishing LyricGlow ($Configuration, win-x64) -> $OutputDirectory"
& $dotnet publish $project -c $Configuration -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=None -p:ContinuousIntegrationBuild=true `
    -o $OutputDirectory --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$expected = @("QQMusicLyricGlow.exe", "ThirdPartyNotices.txt")
foreach ($name in $expected) {
    $path = Join-Path $OutputDirectory $name
    if (-not (Test-Path $path -PathType Leaf)) {
        throw "Published output is missing $name."
    }
}

Get-ChildItem $OutputDirectory -File | Select-Object Name, Length, LastWriteTime
