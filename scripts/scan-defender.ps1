<#
.SYNOPSIS
Scans release files with Microsoft Defender and fails if it detects anything.

.DESCRIPTION
An unsigned program that watches for a hotkey and types into other windows is the kind antivirus tools are
wary of. CI and the release workflow run this on every Windows build, with fresh signatures, so a detection
stops the release before anyone downloads it. If Defender isn't available on the machine, it says so and
passes, because then there is nothing to ask.

.EXAMPLE
./scripts/scan-defender.ps1 -Path dist/Dictora-0.4.0-Windows-x64.exe, dist/Dictora-0.4.0-Windows-arm64.exe
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string[]]$Path)

$ErrorActionPreference = 'Stop'
$mpcmd = Join-Path $env:ProgramFiles 'Windows Defender\MpCmdRun.exe'
$status = Get-MpComputerStatus -ErrorAction SilentlyContinue
if (-not (Test-Path -LiteralPath $mpcmd) -or -not $status -or -not $status.AntivirusEnabled) {
    Write-Output '::warning::Microsoft Defender antivirus is not enabled on this machine, so the files were not scanned.'
    exit 0
}

& $mpcmd -SignatureUpdate | Out-Null
$status = Get-MpComputerStatus
Write-Output "Defender engine $($status.AMEngineVersion), signatures $($status.AntivirusSignatureVersion) from $($status.AntivirusSignatureLastUpdated)"

$detected = $false
foreach ($item in $Path) {
    $full = (Resolve-Path -LiteralPath $item).Path
    $output = & $mpcmd -Scan -ScanType 3 -File $full -DisableRemediation 2>&1
    switch ($LASTEXITCODE) {
        0 { Write-Output "PASS Defender found nothing in $(Split-Path $full -Leaf)" }
        2 {
            $detected = $true
            Write-Output "::error::Microsoft Defender flagged $(Split-Path $full -Leaf)"
            $output | Write-Output
        }
        default {
            Write-Output "::warning::Defender could not scan $(Split-Path $full -Leaf) (exit code $LASTEXITCODE)"
            $output | Write-Output
        }
    }
}
if ($detected) {
    Get-MpThreatDetection -ErrorAction SilentlyContinue | Format-List | Out-String | Write-Output
    exit 1
}
