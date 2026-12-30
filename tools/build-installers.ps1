# Builds self-contained Release packages, Windows 11 App Extension (COM DLL + Sparse MSIX),
# and Windows Setup installers for win-x64 and win-arm64.
param(
    [string]$Version = "1.2.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$targets = @(
    @{ Rid = "win-x64";   Platform = "x64";   Arch = "x64";   ClangTarget = "x86_64-w64-mingw32" },
    @{ Rid = "win-arm64"; Platform = "ARM64"; Arch = "arm64"; ClangTarget = "aarch64-w64-mingw32" }
)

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

$clang = Get-Command clang++.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
$makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName
$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName

# Ensure a self-signed dev code-signing cert (CN=agentech) exists in CurrentUser\My for signing the Sparse MSIX
$devCert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=agentech" } | Select-Object -First 1
if (-not $devCert) {
    $devCert = New-SelfSignedCertificate `
        -Type Custom `
        -Subject "CN=agentech" `
        -KeyUsage DigitalSignature `
        -FriendlyName "UniShell Local Dev Signing Certificate" `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}
$certCerPath = Join-Path $distDir "UniShell-DevCert.cer"
Export-Certificate -Cert $devCert -FilePath $certCerPath -Force | Out-Null

foreach ($t in $targets) {
    $pubDir = Join-Path $distDir "publish\$($t.Rid)"
    if (Test-Path $pubDir) {
        Remove-Item -Recurse -Force $pubDir
    }

    Write-Host "`n=== Publishing UniShell ($($t.Rid)) ===" -ForegroundColor Cyan
    dotnet publish (Join-Path $root "src\UniShell.App\UniShell.App.csproj") `
        -c Release `
        -r $t.Rid `
        -p:Platform=$($t.Platform) `
        --self-contained true `
        -o $pubDir

    Write-Host "=== Publishing unino.exe ($($t.Rid)) ===" -ForegroundColor Cyan
    dotnet publish (Join-Path $root "src\UniShell.Unino\UniShell.Unino.csproj") `
        -c Release `
        -r $t.Rid `
        -p:Platform=$($t.Platform) `
        --self-contained true `
        -o $pubDir

    # Compile native COM IExplorerCommand Shell Extension DLL for Windows 11 App extensions
    $shellExtOut = Join-Path $pubDir "UniShell.ShellExtension.dll"
    $cppSrc = Join-Path $root "src\UniShell.ShellExtension\UniShellExplorerCommand.cpp"
    $defSrc = Join-Path $root "src\UniShell.ShellExtension\UniShell.ShellExtension.def"
    $compiledShellExt = $false

    if ($clang) {
        Write-Host "=== Compiling UniShell.ShellExtension.dll ($($t.Arch)) with clang++ ===" -ForegroundColor Cyan
        & $clang -target $t.ClangTarget -std=c++20 -O2 -shared $cppSrc $defSrc -o $shellExtOut -static-libgcc -static-libstdc++ -lole32 -lshell32 -luuid -lshlwapi
        if ($LASTEXITCODE -eq 0 -and (Test-Path $shellExtOut)) { $compiledShellExt = $true }
    }

    if (-not $compiledShellExt) {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (Test-Path $vswhere) {
            $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            $vcvars = if ($t.Arch -eq "arm64") { Join-Path $vsPath "VC\Auxiliary\Build\vcvarsamd64_arm64.bat" } else { Join-Path $vsPath "VC\Auxiliary\Build\vcvars64.bat" }
            if ($vsPath -and (Test-Path $vcvars)) {
                Write-Host "=== Compiling UniShell.ShellExtension.dll ($($t.Arch)) with MSVC cl.exe ===" -ForegroundColor Cyan
                $cmd = "`"$vcvars`" && cl /nologo /O2 /std:c++20 /EHsc /MT /LD `"$cppSrc`" /Fe:`"$shellExtOut`" /link /DEF:`"$defSrc`" ole32.lib shell32.lib uuid.lib shlwapi.lib"
                cmd /c $cmd
                if ($LASTEXITCODE -eq 0 -and (Test-Path $shellExtOut)) { $compiledShellExt = $true }
            }
        }
    }

    # Pack Windows 11 Sparse Package (.msix) for Settings -> App extensions
    if ($makeappx -and $compiledShellExt) {
        Write-Host "=== Packing UniShell.SparsePackage.msix ($($t.Arch)) ===" -ForegroundColor Cyan
        $stageDir = Join-Path $distDir "msix-stage\$($t.Arch)"
        if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
        New-Item -ItemType Directory -Force -Path (Join-Path $stageDir "Assets") | Out-Null

        $manifestRaw = Get-Content (Join-Path $root "src\UniShell.ShellExtension\AppxManifest.xml") -Raw
        $manifestRaw.Replace("__ARCH__", $t.Arch) | Set-Content (Join-Path $stageDir "AppxManifest.xml") -Encoding UTF8
        Copy-Item (Join-Path $root "src\UniShell.App\Assets\UniShell.png") (Join-Path $stageDir "Assets\UniShell.png") -Force

        $msixOut = Join-Path $pubDir "UniShell.SparsePackage.msix"
        & $makeappx pack /d $stageDir /p $msixOut /o /nv | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "makeappx failed for $($t.Arch)" }

        if ($signtool -and $devCert) {
            & $signtool sign /fd SHA256 /sha1 $devCert.Thumbprint $msixOut | Out-Null
        }
    }

    Copy-Item (Join-Path $root "installer\register-shell-extension.ps1") (Join-Path $pubDir "register-shell-extension.ps1") -Force
    Copy-Item $certCerPath (Join-Path $pubDir "UniShell-DevCert.cer") -Force

    # Verify key files exist
    foreach ($req in @("UniShell.App.exe", "unino.exe", "Assets\Fonts\UniShellMono-Khmer.ttf")) {
        $full = Join-Path $pubDir $req
        if (-not (Test-Path $full)) {
            throw "Missing required file in $($t.Rid) publish: $full"
        }
    }

    if ($iscc) {
        Write-Host "=== Building Installer UniShell-Setup-$Version-$($t.Rid).exe ===" -ForegroundColor Green
        & $iscc "/DMyAppVersion=$Version" "/DMyAppArch=$($t.Arch)" "/DPublishDir=$pubDir" (Join-Path $root "installer\UniShell.iss")
    }

    $zipPath = Join-Path $distDir "UniShell-Portable-$Version-$($t.Rid).zip"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Write-Host "=== Creating Portable Archive $zipPath ===" -ForegroundColor Green
    if (Get-Command 7z.exe -ErrorAction SilentlyContinue) {
        & 7z.exe a -tzip -mx=5 $zipPath "$pubDir\*" | Out-Null
    } else {
        Compress-Archive -Path "$pubDir\*" -DestinationPath $zipPath -Force
    }
}

Write-Host "`n=== Build Artifacts in $distDir ===" -ForegroundColor Yellow
Get-ChildItem $distDir -File | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length / 1MB, 2)}} | Format-Table -AutoSize
