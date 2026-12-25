[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [switch]$IncludeUi,
    [switch]$Online
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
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
& $dotnet build $project -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE."
}

$exe = Join-Path $root "src\LyricGlow\bin\$Configuration\net8.0-windows10.0.19041.0\QQMusicLyricGlow.exe"
if (-not (Test-Path $exe -PathType Leaf)) {
    throw "Build output not found: $exe"
}

$modes = @("offline-check")
if ($Online) { $modes += "source-check" }
if ($IncludeUi) { $modes += "ui-check" }

foreach ($mode in $modes) {
    $temporary = Join-Path ([IO.Path]::GetTempPath()) ("lyricglow-verify-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $temporary | Out-Null
    $code = 1
    try {
        Write-Host "== --$mode =="
        $process = Start-Process -FilePath $exe -ArgumentList "--$mode" -WorkingDirectory $temporary -PassThru -Wait
        $code = $process.ExitCode
        $report = switch ($mode) {
            "offline-check" { "check.txt" }
            "source-check" { "source-check.txt" }
            "ui-check" { "ui-check.txt" }
        }
        foreach ($name in @($report, "error.txt")) {
            $path = Join-Path $temporary $name
            if (Test-Path $path -PathType Leaf) {
                Write-Host ([IO.File]::ReadAllText($path, [Text.Encoding]::UTF8))
            }
        }
    }
    finally {
        Remove-Item -LiteralPath $temporary -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($code -ne 0) {
        throw "--$mode check failed with exit code $code."
    }
}

Write-Host ("Verification passed: " + ($modes -join ", "))
