<#
.SYNOPSIS
    Builds UniShell self-contained Release packages, Windows 11 App Extension
    (COM DLL + signed Sparse MSIX), Setup installers (.exe), and Portable ZIPs.

.DESCRIPTION
    Supports building for x64, arm64, or both architectures.

.EXAMPLE
    .\build.ps1
    Builds both x64 and arm64 installers + portable archives.

.EXAMPLE
    .\build.ps1 -Arch x64
    Builds only the win-x64 installer + portable archive.

.EXAMPLE
    .\build.ps1 -Arch arm64
    Builds only the win-arm64 installer + portable archive.

.EXAMPLE
    .\build.ps1 -Arch both -Version 1.4.0
    Builds both x64 and arm64 installers with an explicit version string.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet("x64", "arm64", "both")]
    [string]$Arch = "both",

    [string]$Version = "",

    [switch]$SkipPortable,

    [switch]$RunTests
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Core
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Security

function Get-NormalizedMsixVersion([string]$Ver) {
    $clean = ($Ver -split '-')[0].Trim()
    $parts = @($clean -split '\.' | Where-Object { $_ -match '^\d+$' })
    while ($parts.Count -lt 4) { $parts += '0' }
    return ($parts[0..3] -join '.')
}

function Test-CodeSigningCert([System.Security.Cryptography.X509Certificates.X509Certificate2]$Cert) {
    if (-not $Cert -or -not $Cert.HasPrivateKey) { return $false }
    if ($Cert.NotAfter -le (Get-Date).AddDays(7)) { return $false }
    foreach ($ext in $Cert.Extensions) {
        if ($ext -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]) {
            foreach ($oid in $ext.EnhancedKeyUsages) {
                if ($oid.Value -eq "1.3.6.1.5.5.7.3.3") {
                    return $true
                }
            }
        }
    }
    return $false
}

function New-UniShellCodeSigningCert {
    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    $dn = New-Object System.Security.Cryptography.X509Certificates.X500DistinguishedName("CN=agentech")
    $req = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest(
        $dn,
        $rsa,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)

    $req.CertificateExtensions.Add(
        (New-Object System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($false, $false, 0, $true)))
    $req.CertificateExtensions.Add(
        (New-Object System.Security.Cryptography.X509Certificates.X509KeyUsageExtension(
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true)))
    $oids = New-Object System.Security.Cryptography.OidCollection
    $oids.Add((New-Object System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.3"))) | Out-Null
    $req.CertificateExtensions.Add(
        (New-Object System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension($oids, $false)))
    $req.CertificateExtensions.Add(
        (New-Object System.Security.Cryptography.X509Certificates.X509SubjectKeyIdentifierExtension($req.PublicKey, $false)))

    $now = [DateTimeOffset]::UtcNow
    return $req.CreateSelfSigned($now.AddMinutes(-5), $now.AddYears(5))
}

function Get-MsixSignerThumbprint([string]$MsixPath) {
    if (-not (Test-Path $MsixPath)) { return $null }
    $zip = [System.IO.Compression.ZipFile]::OpenRead($MsixPath)
    try {
        $entry = $zip.GetEntry("AppxSignature.p7x")
        if (-not $entry) { return $null }
        $ms = New-Object System.IO.MemoryStream
        $stream = $entry.Open()
        try { $stream.CopyTo($ms) } finally { $stream.Dispose() }
        $bytes = $ms.ToArray()
        if ($bytes.Length -le 4) { return $null }
        $pkcs7 = New-Object byte[] ($bytes.Length - 4)
        [Array]::Copy($bytes, 4, $pkcs7, 0, $pkcs7.Length)
        $cms = New-Object System.Security.Cryptography.Pkcs.SignedCms
        $cms.Decode($pkcs7)
        if ($cms.SignerInfos.Count -gt 0 -and $cms.SignerInfos[0].Certificate) {
            return $cms.SignerInfos[0].Certificate.Thumbprint
        }
        if ($cms.Certificates.Count -gt 0) {
            return $cms.Certificates[0].Thumbprint
        }
        return $null
    } finally {
        $zip.Dispose()
    }
}

$root = $PSScriptRoot
$appProj = Join-Path $root "src\UniShell.App\UniShell.App.csproj"
$uninoProj = Join-Path $root "src\UniShell.Unino\UniShell.Unino.csproj"
$testsProj = Join-Path $root "tests\UniShell.Tests\UniShell.Tests.csproj"
$issScript = Join-Path $root "installer\UniShell.iss"
$distDir = Join-Path $root "dist"

# Auto-detect version from UniShell.App.csproj if not explicitly specified
if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$projXml = Get-Content $appProj
    $Version = ($projXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = "1.4.0"
    } else {
        $Version = $Version.Trim()
    }
}
$msixVersion = Get-NormalizedMsixVersion $Version

$allTargets = @{
    "x64"   = @{ Rid = "win-x64";   Platform = "x64";   Arch = "x64";   ClangTarget = "x86_64-w64-mingw32" }
    "arm64" = @{ Rid = "win-arm64"; Platform = "ARM64"; Arch = "arm64"; ClangTarget = "aarch64-w64-mingw32" }
}

$selectedTargets = switch ($Arch.ToLowerInvariant()) {
    "x64"   { @($allTargets["x64"]) }
    "arm64" { @($allTargets["arm64"]) }
    "both"  { @($allTargets["x64"], $allTargets["arm64"]) }
}

Write-Host "=== UniShell Installer Build ===" -ForegroundColor Cyan
Write-Host "Version : $Version (MSIX $msixVersion)"
Write-Host "Targets : $($selectedTargets.Arch -join ', ')"
Write-Host "Output  : $distDir"

if ($RunTests) {
    Write-Host "`n=== Running UniShell Unit Tests ===" -ForegroundColor Cyan
    dotnet test $testsProj -p:Platform=x64 --filter "FullyQualifiedName!~ConPtyIntegrationTests&FullyQualifiedName!~UninoExe_InConPty"
    if ($LASTEXITCODE -ne 0) {
        throw "Unit tests failed with exit code $LASTEXITCODE."
    }
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# Locate Inno Setup Compiler (ISCC.exe)
$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
if (-not $iscc) {
    $candidates = @(
        "$env:USERPROFILE\scoop\shims\ISCC.exe",
        "$env:USERPROFILE\scoop\apps\inno-setup\current\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found. Setup .exe installers will be skipped unless Inno Setup 6 is installed."
}

$clang = Get-Command clang++.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
$makeappxCandidates = @(Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending)
$makeappx = ($makeappxCandidates | Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName)
if (-not $makeappx) { $makeappx = ($makeappxCandidates | Select-Object -First 1 -ExpandProperty FullName) }

$signtoolCandidates = @(Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending)
$signtool = ($signtoolCandidates | Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName)
if (-not $signtool) { $signtool = ($signtoolCandidates | Select-Object -First 1 -ExpandProperty FullName) }

if (-not $makeappx) {
    throw "Windows SDK makeappx.exe not found. Install Windows 10/11 SDK to build the Windows 11 App Extension."
}
if (-not $signtool) {
    throw "Windows SDK signtool.exe not found. Install Windows 10/11 SDK to sign the Windows 11 Sparse MSIX package."
}

# Resolve or generate a valid CN=agentech Code Signing certificate (pure .NET — no Cert:\ drive dependency)
$devCert = $null
$signMode = "None"
$signThumbprint = $null
$tempPfxPath = $null
$tempPfxPass = [Guid]::NewGuid().ToString("N")
$certCerPath = Join-Path $distDir "UniShell-DevCert.cer"

try {
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store("My", "CurrentUser")
    $store.Open("ReadOnly")
    try {
        $devCert = $store.Certificates |
            Where-Object { $_.Subject -eq "CN=agentech" -and (Test-CodeSigningCert $_) } |
            Sort-Object NotAfter -Descending |
            Select-Object -First 1
    } finally {
        $store.Close()
    }
} catch {
}

if ($devCert) {
    $signMode = "Store"
    $signThumbprint = $devCert.Thumbprint
    [System.IO.File]::WriteAllBytes(
        $certCerPath,
        $devCert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
    Write-Host "Signing : CurrentUser\My CN=agentech ($signThumbprint)" -ForegroundColor Green
} else {
    Write-Host "Signing : Generating pure-.NET CN=agentech Code Signing certificate..." -ForegroundColor Yellow
    $devCert = New-UniShellCodeSigningCert
    $signMode = "Pfx"
    $signThumbprint = $devCert.Thumbprint
    $tempPfxPath = Join-Path ([System.IO.Path]::GetTempPath()) "UniShell-DevSign-$signThumbprint.pfx"
    [System.IO.File]::WriteAllBytes(
        $tempPfxPath,
        $devCert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $tempPfxPass))
    [System.IO.File]::WriteAllBytes(
        $certCerPath,
        $devCert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))

    # Best-effort persist into CurrentUser\My so future local builds reuse the same cert
    try {
        $persistFlags = [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::PersistKeySet -bor
                        [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::UserKeySet
        $importCert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($tempPfxPath, $tempPfxPass, $persistFlags)
        $store = New-Object System.Security.Cryptography.X509Certificates.X509Store("My", "CurrentUser")
        $store.Open("ReadWrite")
        try { $store.Add($importCert) } finally { $store.Close() }
    } catch {
        # Restricted/sandboxed environment: PFX signing still works without store access
    }
    Write-Host "Signing : Generated CN=agentech ($signThumbprint)" -ForegroundColor Green
}

$builtArtifacts = New-Object System.Collections.Generic.List[string]

try {
    foreach ($t in $selectedTargets) {
        $pubDir = Join-Path $distDir "publish\$($t.Rid)"
        if (Test-Path $pubDir) {
            Remove-Item -Recurse -Force $pubDir
        }

        Write-Host "`n=== Publishing UniShell ($($t.Rid)) ===" -ForegroundColor Cyan
        dotnet publish $appProj `
            -c Release `
            -r $t.Rid `
            -p:Platform=$($t.Platform) `
            -p:Version=$Version `
            --self-contained true `
            -o $pubDir
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed for UniShell.App ($($t.Rid)) with exit code $LASTEXITCODE."
        }

        Write-Host "=== Publishing unino.exe ($($t.Rid)) ===" -ForegroundColor Cyan
        dotnet publish $uninoProj `
            -c Release `
            -r $t.Rid `
            -p:Platform=$($t.Platform) `
            --self-contained true `
            -o $pubDir
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed for UniShell.Unino ($($t.Rid)) with exit code $LASTEXITCODE."
        }

        # Compile native COM IExplorerCommand Shell Extension DLL for Windows 11 App extensions
        $shellExtOut = Join-Path $pubDir "UniShell.ShellExtension.dll"
        $cppSrc = Join-Path $root "src\UniShell.ShellExtension\UniShellExplorerCommand.cpp"
        $defSrc = Join-Path $root "src\UniShell.ShellExtension\UniShell.ShellExtension.def"
        $compiledShellExt = $false

        if ($clang) {
            Write-Host "=== Compiling UniShell.ShellExtension.dll ($($t.Arch)) with clang++ ===" -ForegroundColor Cyan
            & $clang -target $t.ClangTarget -std=c++20 -O2 -shared $cppSrc $defSrc -o $shellExtOut -static-libgcc -static-libstdc++ -lole32 -lshell32 -luuid -lshlwapi
            if ($LASTEXITCODE -eq 0 -and (Test-Path $shellExtOut)) {
                $compiledShellExt = $true
            }
        }

        if (-not $compiledShellExt) {
            $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
            if (Test-Path $vswhere) {
                $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
                $vcvars = if ($t.Arch -eq "arm64") {
                    Join-Path $vsPath "VC\Auxiliary\Build\vcvarsamd64_arm64.bat"
                } else {
                    Join-Path $vsPath "VC\Auxiliary\Build\vcvars64.bat"
                }
                if ($vsPath -and (Test-Path $vcvars)) {
                    Write-Host "=== Compiling UniShell.ShellExtension.dll ($($t.Arch)) with MSVC cl.exe ===" -ForegroundColor Cyan
                    $cmd = "`"$vcvars`" && cl /nologo /O2 /std:c++20 /EHsc /MT /LD `"$cppSrc`" /Fe:`"$shellExtOut`" /link /DEF:`"$defSrc`" ole32.lib shell32.lib uuid.lib shlwapi.lib"
                    cmd /c $cmd
                    if ($LASTEXITCODE -eq 0 -and (Test-Path $shellExtOut)) {
                        $compiledShellExt = $true
                    }
                }
            }
        }

        if (-not $compiledShellExt) {
            throw "Failed to compile UniShell.ShellExtension.dll ($($t.Arch)). Install llvm-mingw (clang++) or MSVC C++ Build Tools."
        }

        # Pack & sign Windows 11 Sparse Package (.msix) for Settings -> App extensions & Context Menu
        Write-Host "=== Packing & Signing UniShell.SparsePackage.msix ($($t.Arch)) ===" -ForegroundColor Cyan
        $stageDir = Join-Path $distDir "msix-stage\$($t.Arch)"
        if (Test-Path $stageDir) {
            Remove-Item -Recurse -Force $stageDir
        }
        New-Item -ItemType Directory -Force -Path (Join-Path $stageDir "Assets") | Out-Null

        $manifestRaw = [System.IO.File]::ReadAllText((Join-Path $root "src\UniShell.ShellExtension\AppxManifest.xml"), [System.Text.UTF8Encoding]::new($false))
        $manifestFinal = $manifestRaw.Replace("__ARCH__", $t.Arch).Replace("__VERSION__", $msixVersion)
        [System.IO.File]::WriteAllText((Join-Path $stageDir "AppxManifest.xml"), $manifestFinal, [System.Text.UTF8Encoding]::new($false))
        Copy-Item (Join-Path $root "src\UniShell.App\Assets\UniShell.png") (Join-Path $stageDir "Assets\UniShell.png") -Force

        $msixOut = Join-Path $pubDir "UniShell.SparsePackage.msix"
        $makeappxOutput = & $makeappx pack /d $stageDir /p $msixOut /o /nv 2>&1
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $msixOut)) {
            throw "makeappx failed for $($t.Arch) with exit code $LASTEXITCODE`:`n$($makeappxOutput -join "`n")"
        }

        $signedOk = $false
        if ($signMode -eq "Store") {
            $signOutput = & $signtool sign /fd SHA256 /s My /sha1 $signThumbprint $msixOut 2>&1
            if ($LASTEXITCODE -eq 0) {
                $signedOk = $true
            } else {
                Write-Warning "Store signing with thumbprint $signThumbprint failed ($signOutput). Falling back to generated PFX signing..."
                $devCert = New-UniShellCodeSigningCert
                $signMode = "Pfx"
                $signThumbprint = $devCert.Thumbprint
                $tempPfxPath = Join-Path ([System.IO.Path]::GetTempPath()) "UniShell-DevSign-$signThumbprint.pfx"
                [System.IO.File]::WriteAllBytes(
                    $tempPfxPath,
                    $devCert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $tempPfxPass))
                [System.IO.File]::WriteAllBytes(
                    $certCerPath,
                    $devCert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
            }
        }

        if (-not $signedOk -and $signMode -eq "Pfx") {
            $signOutput = & $signtool sign /fd SHA256 /f $tempPfxPath /p $tempPfxPass $msixOut 2>&1
            if ($LASTEXITCODE -ne 0) {
                throw "signtool failed for $($t.Arch) (exit $LASTEXITCODE): $signOutput"
            }
            $signedOk = $true
        }

        $verifiedThumb = Get-MsixSignerThumbprint $msixOut
        if (-not $signedOk -or -not $verifiedThumb -or $verifiedThumb -ne $signThumbprint) {
            throw "MSIX signature verification failed for $msixOut (expected $signThumbprint, got '$verifiedThumb')."
        }
        Write-Host "[OK] Signed $msixOut (Thumbprint: $verifiedThumb)" -ForegroundColor Green

        Copy-Item (Join-Path $root "installer\register-shell-extension.ps1") (Join-Path $pubDir "register-shell-extension.ps1") -Force
        Copy-Item $certCerPath (Join-Path $pubDir "UniShell-DevCert.cer") -Force

        # Verify all required files exist in publish output
        foreach ($req in @(
            "UniShell.App.exe",
            "unino.exe",
            "Assets\Fonts\UniShellMono-Khmer.ttf",
            "UniShell.ShellExtension.dll",
            "UniShell.SparsePackage.msix",
            "UniShell-DevCert.cer",
            "register-shell-extension.ps1"
        )) {
            $full = Join-Path $pubDir $req
            if (-not (Test-Path $full)) {
                throw "Missing required file in $($t.Rid) publish: $full"
            }
        }

        if ($iscc) {
            $setupOut = Join-Path $distDir "UniShell-Setup-$Version-$($t.Rid).exe"
            Write-Host "=== Building Installer $setupOut ===" -ForegroundColor Green
            & $iscc "/DMyAppVersion=$Version" "/DMyAppArch=$($t.Arch)" "/DPublishDir=$pubDir" $issScript
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $setupOut)) {
                throw "Inno Setup failed for $($t.Rid) with exit code $LASTEXITCODE."
            }
            $builtArtifacts.Add($setupOut)
        }

        if (-not $SkipPortable) {
            $zipPath = Join-Path $distDir "UniShell-Portable-$Version-$($t.Rid).zip"
            if (Test-Path $zipPath) {
                Remove-Item -Force $zipPath
            }
            Write-Host "=== Creating Portable Archive $zipPath ===" -ForegroundColor Green
            if (Get-Command 7z.exe -ErrorAction SilentlyContinue) {
                & 7z.exe a -tzip -mx=5 $zipPath "$pubDir\*" | Out-Null
                if ($LASTEXITCODE -ne 0) {
                    throw "7z failed creating $zipPath."
                }
            } else {
                Compress-Archive -Path "$pubDir\*" -DestinationPath $zipPath -Force
            }
            $builtArtifacts.Add($zipPath)
        }
    }
} finally {
    if ($tempPfxPath -and (Test-Path $tempPfxPath)) {
        Remove-Item -Force $tempPfxPath -ErrorAction SilentlyContinue
    }
}

Write-Host "`n=== Build Artifacts in $distDir ===" -ForegroundColor Yellow
if ($builtArtifacts.Count -gt 0) {
    $builtArtifacts |
        Where-Object { Test-Path $_ } |
        ForEach-Object { Get-Item $_ } |
        Select-Object Name, @{Name = "SizeMB"; Expression = { [math]::Round($_.Length / 1MB, 2) } }, LastWriteTime |
        Format-Table -AutoSize
} else {
    Get-ChildItem $distDir -File |
        Select-Object Name, @{Name = "SizeMB"; Expression = { [math]::Round($_.Length / 1MB, 2) } }, LastWriteTime |
        Format-Table -AutoSize
}
