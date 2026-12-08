# SPDX-License-Identifier: Apache-2.0
# Build LEGPortViewer from source on this machine and install it (Windows).
# Requires: .NET 10 SDK (see global.json) and the Visual Studio
# "Desktop development with C++" workload (Native AOT linker).
#
#   irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1 | iex
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1))) -Ref v1.0.0
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1))) -Uninstall
[CmdletBinding()]
param(
    [string]$Ref = 'main',
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repo       = if ($env:LEGPORTVIEWER_REPO) { $env:LEGPORTVIEWER_REPO } else { 'legarza/legportviewer' }
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\LEGPortViewer'
$shortcut   = Join-Path ([Environment]::GetFolderPath('Programs')) 'LEGPortViewer.lnk'

if ($Uninstall) {
    Get-Process -Name LEGPortViewer -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $shortcut -Force -ErrorAction SilentlyContinue
    Write-Host 'LEGPortViewer removed.'
    return
}

if (-not [Environment]::Is64BitOperatingSystem) { throw 'Only 64-bit Windows is supported.' }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 10 SDK not found: https://dotnet.microsoft.com/download'
}

$tmp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    Write-Host "Downloading source ($repo @ $Ref)..."
    $zip = Join-Path $tmp 'src.zip'
    Invoke-WebRequest "https://github.com/$repo/archive/$Ref.zip" -OutFile $zip
    Expand-Archive $zip -DestinationPath $tmp -Force
    $src = (Get-ChildItem $tmp -Directory | Select-Object -First 1).FullName

    Write-Host 'Building (win-x64, Native AOT)...'
    $out = Join-Path $tmp 'out'
    dotnet publish (Join-Path $src 'src\LEGPortViewer.UI') -c Release -r win-x64 -o $out --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

    Get-Process -Name LEGPortViewer -ErrorAction SilentlyContinue | Stop-Process -Force
    if (Test-Path $installDir) { Remove-Item $installDir -Recurse -Force }
    New-Item -ItemType Directory -Path $installDir | Out-Null
    Copy-Item (Join-Path $out '*') $installDir -Recurse -Force

    $lnk = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    $lnk.TargetPath = Join-Path $installDir 'LEGPortViewer.exe'
    $lnk.Arguments = '--show'
    $lnk.WorkingDirectory = $installDir
    $lnk.Save()

    Write-Host "Installed to $installDir (Start menu shortcut created)."
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
