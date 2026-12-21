[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Prepare-NavigationCore.ps1')

$expectedVersion = '0.8.0.1'
$expectedUiHash = '98a9f6f8b871a7c4821a344f2893cb5b3f5c68bf4a7ddd276460971d623a9804'
$expectedCoreHash = 'bd9381718cfb9922ca1b4dc3236230e815b0c3fced46198b37392af4edb30a0b'
$packageRoot = '.packages/SentinelCore/v0.8.0.1'
$uiPackage = Join-Path $packageRoot 'MarshalTitan.SentinelCore.UI.0.8.0.1.nupkg'
$corePackage = Join-Path $packageRoot 'MarshalTitan.SentinelCore.0.8.0.1.nupkg'

foreach ($package in @($uiPackage, $corePackage)) {
    if (-not (Test-Path -LiteralPath $package -PathType Leaf)) {
        throw "Required vendored Sentinel Core package is missing: $package"
    }
}

$uiHash = (Get-FileHash -LiteralPath $uiPackage -Algorithm SHA256).Hash.ToLowerInvariant()
$coreHash = (Get-FileHash -LiteralPath $corePackage -Algorithm SHA256).Hash.ToLowerInvariant()
if ($uiHash -ne $expectedUiHash) {
    throw "SentinelCore.UI package hash mismatch: $uiHash"
}
if ($coreHash -ne $expectedCoreHash) {
    throw "SentinelCore package hash mismatch: $coreHash"
}

[xml]$project = Get-Content -LiteralPath 'SentinelRelay.csproj' -Raw
$reference = @($project.Project.ItemGroup.PackageReference) |
    Where-Object { $_.Include -eq 'MarshalTitan.SentinelCore.UI' } |
    Select-Object -First 1
if ($null -eq $reference -or [string]$reference.Version -ne "[$expectedVersion]") {
    throw "SentinelRelay.csproj must pin MarshalTitan.SentinelCore.UI exactly to [$expectedVersion]."
}

$lock = Get-Content -LiteralPath 'packages.lock.json' -Raw | ConvertFrom-Json
$framework = $lock.dependencies.'net10.0-windows7.0'
$lockedUi = $framework.'MarshalTitan.SentinelCore.UI'
$lockedCore = $framework.'MarshalTitan.SentinelCore'
if ($lockedUi.requested -ne "[$expectedVersion, $expectedVersion]" `
    -or $lockedUi.resolved -ne $expectedVersion `
    -or $lockedCore.resolved -ne $expectedVersion) {
    throw 'packages.lock.json does not pin SentinelCore.UI and SentinelCore to 0.8.0.1.'
}

Write-Host "Validated SentinelCore.UI $expectedVersion and vendored package SHA-256 $uiHash."
