# Registers or unregisters the UniShell Windows 11 File Explorer App Extension (Sparse Package)
# Copyright © by agentech — Developed by agentos
param(
    [switch]$Unregister,
    [switch]$TrustCertOnly,
    [switch]$RegisterOnly
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Security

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

function Notify-ExplorerShellChange {
    try {
        if (-not ([System.Management.Automation.PSTypeName]'UniShellNativeShellNotify').Type) {
            Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class UniShellNativeShellNotify {
    [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
"@
        }
        # SHCNE_ASSOCCHANGED = 0x08000000, SHCNF_IDLIST = 0x0000
        [UniShellNativeShellNotify]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero)
    } catch {
    }
}

function Get-MsixSignerCertificate([string]$Path) {
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $entry = $zip.GetEntry("AppxSignature.p7x")
        if (-not $entry) {
            return $null
        }
        $ms = New-Object System.IO.MemoryStream
        $stream = $entry.Open()
        try { $stream.CopyTo($ms) } finally { $stream.Dispose() }
        $bytes = $ms.ToArray()
        if ($bytes.Length -le 4) {
            return $null
        }
        $pkcs7 = New-Object byte[] ($bytes.Length - 4)
        [Array]::Copy($bytes, 4, $pkcs7, 0, $pkcs7.Length)
        $cms = New-Object System.Security.Cryptography.Pkcs.SignedCms
        $cms.Decode($pkcs7)
        if ($cms.SignerInfos.Count -gt 0 -and $cms.SignerInfos[0].Certificate) {
            return $cms.SignerInfos[0].Certificate
        }
        if ($cms.Certificates.Count -gt 0) {
            return $cms.Certificates[0]
        }
        return $null
    } finally {
        $zip.Dispose()
    }
}

function Test-CertTrustedInStore(
    [System.Security.Cryptography.X509Certificates.StoreName]$StoreName,
    [System.Security.Cryptography.X509Certificates.StoreLocation]$StoreLocation,
    [string]$Thumbprint) {
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store($StoreName, $StoreLocation)
    $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
    try {
        $found = $store.Certificates.Find(
            [System.Security.Cryptography.X509Certificates.X509FindType]::FindByThumbprint,
            $Thumbprint,
            $false)
        return $found.Count -gt 0
    } finally {
        $store.Close()
    }
}

function Add-CertToMachineStore(
    [System.Security.Cryptography.X509Certificates.StoreName]$StoreName,
    [System.Security.Cryptography.X509Certificates.X509Certificate2]$Cert) {
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store($StoreName, [System.Security.Cryptography.X509Certificates.StoreLocation]::LocalMachine)
    $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
    try {
        $store.Add($Cert)
    } finally {
        $store.Close()
    }
}

if ($Unregister) {
    $pkgs = @(Get-AppxPackage -Name "agentech.UniShell" -ErrorAction SilentlyContinue)
    foreach ($pkg in $pkgs) {
        Remove-AppxPackage -Package $pkg.PackageFullName -ErrorAction SilentlyContinue
        Write-Log "[OK] Unregistered UniShell Windows 11 App Extension ($($pkg.PackageFullName))."
    }
    Notify-ExplorerShellChange
    exit 0
}

if (-not (Test-Path $msixPath)) {
    Write-Log "[ERROR] UniShell.SparsePackage.msix not found at $msixPath"
    exit 1
}

try {
    # Extract the exact signing certificate embedded in the MSIX (always matches the package signature)
    $signerCert = Get-MsixSignerCertificate $msixPath
    if (-not $signerCert) {
        throw "UniShell.SparsePackage.msix is not digitally signed (missing AppxSignature.p7x). Rebuild using build.ps1."
    }

    $certObj = $signerCert
    if (Test-Path $certPath) {
        try {
            $fileCert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($certPath)
            if ($fileCert.Thumbprint -ne $signerCert.Thumbprint) {
                Write-Log "[WARN] UniShell-DevCert.cer ($($fileCert.Thumbprint)) differs from MSIX signer ($($signerCert.Thumbprint)); using MSIX signer certificate."
            }
        } catch {
        }
    }

    $thumb = $certObj.Thumbprint

    # 1. Ensure the UniShell signing certificate is trusted in LocalMachine\Root & TrustedPeople
    if (-not $RegisterOnly) {
        $trustedInRoot = Test-CertTrustedInStore Root LocalMachine $thumb
        $trustedInPeople = Test-CertTrustedInStore TrustedPeople LocalMachine $thumb

        if (-not ($trustedInRoot -and $trustedInPeople)) {
            Write-Log "Trusting UniShell signing certificate ($thumb) in LocalMachine\Root and TrustedPeople..."
            if (Test-IsAdmin) {
                if (-not $trustedInRoot) {
                    Add-CertToMachineStore Root $certObj
                }
                if (-not $trustedInPeople) {
                    Add-CertToMachineStore TrustedPeople $certObj
                }
            } else {
                $scriptPath = $PSCommandPath
                $proc = Start-Process powershell.exe `
                    -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$scriptPath`" -TrustCertOnly" `
                    -Verb RunAs -Wait -PassThru
                if ($proc.ExitCode -ne 0) {
                    throw "Certificate import was cancelled or failed (exit code $($proc.ExitCode))."
                }
            }
            Write-Log "[OK] Certificate trusted ($thumb)."
        } else {
            Write-Log "[OK] Certificate already trusted ($thumb)."
        }
    }

    if ($TrustCertOnly) {
        exit 0
    }

    # 2. Remove any previous registration before registering the new install location
    $existing = @(Get-AppxPackage -Name "agentech.UniShell" -ErrorAction SilentlyContinue)
    foreach ($pkg in $existing) {
        Remove-AppxPackage -Package $pkg.PackageFullName -ErrorAction SilentlyContinue
    }

    # 3. Register Sparse Package with ExternalLocation pointing to the UniShell install folder
    Add-AppxPackage -Path $msixPath -ExternalLocation $appDir

    $registered = Get-AppxPackage -Name "agentech.UniShell" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $registered) {
        throw "Add-AppxPackage completed but agentech.UniShell was not found in Get-AppxPackage."
    }

    Notify-ExplorerShellChange
    Write-Log "[OK] Registered UniShell in Windows 11 Settings -> App extensions & File Explorer context menu ($($registered.PackageFullName) -> $appDir)"
} catch {
    Write-Log "[ERROR] Failed to register Windows 11 App Extension: $($_.Exception.Message)"
    exit 1
}
