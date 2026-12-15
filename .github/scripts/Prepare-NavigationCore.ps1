$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$pin = Get-Content -LiteralPath (Join-Path $root 'sentinelcore-packages.json') -Raw | ConvertFrom-Json
if ($pin.version -ne '0.4.1.8' -or $pin.commit -ne '46e2ec37d790e8c3ccb180b23e44464214fdbec2') { throw 'Unexpected navigation UI dependency pin' }
$destination = Join-Path $root '.packages/SentinelCore/v0.4.1.8'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
foreach ($package in $pin.packages) {
    $file = Join-Path $destination $package.file
    if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $package.sha256) {
        $candidate = $file + '.download'
        Invoke-WebRequest -Uri $package.url -OutFile $candidate
        if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash.ToLowerInvariant() -ne $package.sha256) { throw "Published Core package hash mismatch: $($package.file)" }
        Move-Item -LiteralPath $candidate -Destination $file -Force
    }
}
Write-Host 'Prepared immutable, hash-verified Sentinel Core navigation packages.'
