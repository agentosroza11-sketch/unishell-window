# Registers or unregisters the UniShell Windows 11 File Explorer App Extension (Sparse Package)
# Copyright © by agentech — Developed by agentos
param(
    [switch]$Unregister
)

$ErrorActionPreference = "Stop"
$appDir = $PSScriptRoot
$msixPath = Join-Path $appDir "UniShell.SparsePackage.msix"
$certPath = Join-Path $appDir "UniShell-DevCert.cer"
$logPath = Join-Path $env:TEMP "unishell-shellext.log"

function Write-Log([string]$msg) {
    $line = "[$(Get-Date -Format o)] $msg"
    Add-Content -Path $logPath -Value $line -ErrorAction SilentlyContinue
    Write-Host $msg
}

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($id)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

if ($Unregister) {
    $pkg = Get-AppxPackage -Name "agentech.UniShell" -ErrorAction SilentlyContinue
    if ($pkg) {
        Remove-AppxPackage -Package $pkg.PackageFullName -ErrorAction SilentlyContinue
        Write-Log "[OK] Unregistered UniShell Windows 11 App Extension."
    }
    exit 0
}

if (-not (Test-Path $msixPath)) {
    Write-Log "[ERROR] UniShell.SparsePackage.msix not found at $msixPath"
    exit 1
}

try {
    # 1. Ensure the UniShell signing certificate is trusted in LocalMachine\Root & TrustedPeople
    if (Test-Path $certPath) {
        $certObj = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($certPath)
        $thumb = $certObj.Thumbprint
        $trustedInRoot = $null -ne (Get-ChildItem Cert:\LocalMachine\Root -ErrorAction SilentlyContinue | Where-Object { $_.Thumbprint -eq $thumb })
        $trustedInPeople = $null -ne (Get-ChildItem Cert:\LocalMachine\TrustedPeople -ErrorAction SilentlyContinue | Where-Object { $_.Thumbprint -eq $thumb })

        if (-not ($trustedInRoot -and $trustedInPeople)) {
            Write-Log "Trusting UniShell certificate ($thumb) in LocalMachine\Root and TrustedPeople..."
            if (Test-IsAdmin) {
                Import-Certificate -FilePath $certPath -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null
                Import-Certificate -FilePath $certPath -CertStoreLocation "Cert:\LocalMachine\TrustedPeople" | Out-Null
            } else {
                $importCmd = "Import-Certificate -FilePath '$certPath' -CertStoreLocation 'Cert:\LocalMachine\Root' | Out-Null; Import-Certificate -FilePath '$certPath' -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null"
                $proc = Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -Command `"$importCmd`"" -Verb RunAs -Wait -PassThru
                if ($proc.ExitCode -ne 0) {
                    throw "Certificate import was cancelled or failed (exit code $($proc.ExitCode))."
                }
            }
            Write-Log "[OK] Certificate trusted."
        }
    }

    # 2. Remove any previous registration before registering the new install location
    $existing = Get-AppxPackage -Name "agentech.UniShell" -ErrorAction SilentlyContinue
    if ($existing) {
        Remove-AppxPackage -Package $existing.PackageFullName -ErrorAction SilentlyContinue
    }

    # 3. Register Sparse Package with ExternalLocation pointing to the UniShell install folder
    Add-AppxPackage -Path $msixPath -ExternalLocation $appDir
    Write-Log "[OK] Registered UniShell in Windows 11 Settings -> App extensions & File Explorer context menu!"
} catch {
    Write-Log "[ERROR] Failed to register Windows 11 App Extension: $($_.Exception.Message)"
    exit 1
}
