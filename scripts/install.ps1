# SPDX-License-Identifier: Apache-2.0
# Install / uninstall LEGPortViewer from GitHub Releases (Windows).
#
#   irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1 | iex
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1))) -Version v1.0.0
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1))) -Uninstall
[CmdletBinding()]
param(
    [string]$Version = 'latest',
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repo       = if ($env:LEGPORTVIEWER_REPO) { $env:LEGPORTVIEWER_REPO } else { 'legarza/legportviewer' }
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\LEGPortViewer'
$shortcut   = Join-Path ([Environment]::GetFolderPath('Programs')) 'LEGPortViewer.lnk'

Get-Process -Name LEGPortViewer -ErrorAction SilentlyContinue | Stop-Process -Force

if ($Uninstall) {
    Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $shortcut -Force -ErrorAction SilentlyContinue
    Write-Host 'LEGPortViewer removed.'
    return
}

if (-not [Environment]::Is64BitOperatingSystem) { throw 'Only 64-bit Windows is supported.' }

$asset = 'LEGPortViewer-win-x64.zip'
$base  = if ($Version -eq 'latest') { "https://github.com/$repo/releases/latest/download" }
         else { "https://github.com/$repo/releases/download/$Version" }

$tmp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    Write-Host "Downloading $asset ($Version)..."
    Invoke-WebRequest "$base/$asset" -OutFile (Join-Path $tmp $asset)
    Invoke-WebRequest "$base/$asset.sha256" -OutFile (Join-Path $tmp "$asset.sha256")

    Write-Host 'Verifying checksum...'
    $expected = ((Get-Content (Join-Path $tmp "$asset.sha256") -Raw).Trim() -split '\s+')[0]
    $actual   = (Get-FileHash (Join-Path $tmp $asset) -Algorithm SHA256).Hash
    if ($expected -ne $actual) { throw 'Checksum mismatch.' }

    if (Test-Path $installDir) { Remove-Item $installDir -Recurse -Force }
    New-Item -ItemType Directory -Path $installDir | Out-Null
    Expand-Archive (Join-Path $tmp $asset) -DestinationPath $installDir -Force

    $exe = Join-Path $installDir 'LEGPortViewer.exe'
    $lnk = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    $lnk.TargetPath = $exe
    $lnk.Arguments = '--show'
    $lnk.WorkingDirectory = $installDir
    $lnk.Save()

    Write-Host "Installed to $installDir (Start menu shortcut created)."
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
