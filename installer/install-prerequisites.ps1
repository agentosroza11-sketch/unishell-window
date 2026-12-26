# UniShell Setup Prerequisite & Font Installer
# Copyright © by agentech — Developed by agentos
param(
    [switch]$InstallFonts,
    [switch]$InstallPwsh,
    [switch]$InstallOhMyPosh
)

$ErrorActionPreference = "Continue"

function Test-CommandExists([string]$cmd) {
    return $null -ne (Get-Command $cmd -ErrorAction SilentlyContinue)
}

if ($InstallFonts) {
    $srcFontsDir = Join-Path $PSScriptRoot "Assets\Fonts"
    $userFontsDir = Join-Path $env:LOCALAPPDATA "Microsoft\Windows\Fonts"
    $regPath = "HKCU:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"

    if (Test-Path $srcFontsDir) {
        New-Item -ItemType Directory -Force -Path $userFontsDir | Out-Null
        if (-not (Test-Path $regPath)) {
            New-Item -Path $regPath -Force | Out-Null
        }

        $fonts = Get-ChildItem $srcFontsDir -Filter "*.ttf" -File
        Write-Host "Installing $($fonts.Count) bundled fonts (UniShell Mono Khmer + JetBrainsMono Nerd Font)..."
        foreach ($font in $fonts) {
            $dest = Join-Path $userFontsDir $font.Name
            try {
                if (-not (Test-Path $dest)) {
                    Copy-Item $font.FullName $dest -Force
                }
                $displayName = [System.IO.Path]::GetFileNameWithoutExtension($font.Name) + " (TrueType)"
                Set-ItemProperty -Path $regPath -Name $displayName -Value $dest -ErrorAction SilentlyContinue
            } catch {
                # Skip locked font file if already installed and in use
            }
        }
        Write-Host "[OK] Bundled fonts installed."
    }
}

$hasWinget = Test-CommandExists "winget.exe"

if ($InstallPwsh) {
    if (Test-CommandExists "pwsh.exe") {
        Write-Host "[OK] PowerShell 7 (pwsh) is already installed."
    } elseif ($hasWinget) {
        Write-Host "Installing PowerShell 7 (Microsoft.PowerShell) via winget..."
        & winget.exe install --id Microsoft.PowerShell --source winget --accept-package-agreements --accept-source-agreements --silent
    } else {
        Write-Warning "winget not found. Please install PowerShell 7 from https://aka.ms/powershell"
    }
}

if ($InstallOhMyPosh) {
    if (Test-CommandExists "oh-my-posh.exe") {
        Write-Host "[OK] Oh My Posh is already installed."
    } elseif ($hasWinget) {
        Write-Host "Installing Oh My Posh (JanDeDobbeleer.OhMyPosh) via winget..."
        & winget.exe install --id JanDeDobbeleer.OhMyPosh --source winget --accept-package-agreements --accept-source-agreements --silent
    } else {
        Write-Warning "winget not found. Please install Oh My Posh from https://ohmyposh.dev"
    }
}
