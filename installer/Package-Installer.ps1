# PICXY PAD — Full offline installer packager (spec §30).
# Produces: dist/PICXY-PAD-Setup-x64.exe (+ SHA-256 line in SHA256SUMS.txt)
# Toolchain: WiX v5 via `dotnet tool install --global wix` (MIT, offline once
# restored). The payload is the same self-contained publish as the Portable
# edition — no runtime downloads at install time (spec §23).
param(
    [string]$Configuration = "Release",
    [string]$Runtime       = "win-x64",
    [string]$OutDir        = ""
)
$ErrorActionPreference = "Stop"

$root = Resolve-Path (Join-Path $PSScriptRoot "..")
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $root "dist" }
$publish = Join-Path $OutDir "publish-installer"
$wixSrc  = Join-Path $PSScriptRoot "wix"
$work    = Join-Path $OutDir "wix-work"
$msi     = Join-Path $OutDir "PICXY-PAD-Setup-x64.msi"
$exe     = Join-Path $OutDir "PICXY-PAD-Setup-x64.exe"

Write-Host "[1/6] dotnet publish (self-contained payload)"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
dotnet publish (Join-Path $root "src/PICXY.Pad.App/PICXY.Pad.App.csproj") `
    -c $Configuration -r $Runtime --self-contained true `
    -p:WindowsAppSDKSelfContained=true `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

Write-Host "[2/6] WiX toolchain"
# Pinned to WiX v5: v7 introduced the Open Source Maintenance Fee EULA
# (WIX7015) which we do not accept on the user's behalf. v5 is the current
# supported pre-OSMF line and matches the syntax used in installer/wix/*.wxs.
$wixVersion = "5.0.2"
if (-not (Get-Command wix -ErrorAction SilentlyContinue)) {
    dotnet tool install --global wix --version $wixVersion
    if ($LASTEXITCODE -ne 0) { throw "wix tool install failed" }
    $env:PATH = "$env:USERPROFILE\.dotnet\tools;$env:PATH"
}
if (-not (Get-Command wix -ErrorAction SilentlyContinue)) { throw "wix not on PATH" }
# Strip build metadata (e.g. "5.0.2+aa65968c" -> "5.0.2"): extension folders
# are stored under the plain version while -ext lookups otherwise keep the
# "+metadata" suffix and fail with WIX0144.
$wixVer = ((wix --version).Trim() -split '\+')[0]
Write-Host "wix $wixVer"

# Pin extensions to the exact tool version (version-skew causes WIX0144).
$uiExt  = "WixToolset.UI.wixext/$wixVer"
$balExt = "WixToolset.BootstrapperApplications.wixext/$wixVer"

Write-Host "[3/6] WiX extensions ($uiExt, $balExt)"
wix extension add -g $uiExt
if ($LASTEXITCODE -ne 0) { throw "extension add failed: $uiExt" }
wix extension add -g $balExt
if ($LASTEXITCODE -ne 0) { throw "extension add failed: $balExt" }
wix extension list

Write-Host "[4/6] generate files.wxs from publish output"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path $work | Out-Null

function New-FilesWxs {
    param([string]$SourceRoot, [string]$OutFile)

    $files = Get-ChildItem -Path $SourceRoot -Recurse -File | Sort-Object FullName
    $dirs  = Get-ChildItem -Path $SourceRoot -Recurse -Directory | Sort-Object FullName

    # Directory ids keyed by relative path ("" = INSTALLFOLDER).
    $dirIds = @{ "" = "INSTALLFOLDER" }
    $n = 0
    foreach ($d in $dirs) {
        $rel = $d.FullName.Substring($SourceRoot.Length).TrimStart('\')
        $dirIds[$rel] = "dir_$n"
        $n++
    }

    # Nested <Directory> XML for children of $rel (recursion builds the tree).
    function New-DirXml([string]$rel) {
        $children = @($dirIds.Keys |
            Where-Object { $_ -ne "" -and (Split-Path $_ -Parent) -eq $rel } |
            Sort-Object)
        $parts = @()
        foreach ($c in $children) {
            $name = Split-Path $c -Leaf
            $id = $dirIds[$c]
            $inner = New-DirXml $c
            if ([string]::IsNullOrWhiteSpace($inner)) {
                $parts += "      <Directory Id=`"$id`" Name=`"$name`" />"
            } else {
                $parts += "      <Directory Id=`"$id`" Name=`"$name`">`n$inner`n      </Directory>"
            }
        }
        return ($parts -join "`n")
    }

    $nested = New-DirXml ""

    $sb = [System.Text.StringBuilder]::new()
    [void]$sb.AppendLine('<?xml version="1.0" encoding="utf-8"?>')
    [void]$sb.AppendLine('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')

    # Directory tree hangs under INSTALLFOLDER (defined in package.wxs).
    [void]$sb.AppendLine('  <Fragment>')
    [void]$sb.AppendLine('    <DirectoryRef Id="INSTALLFOLDER">')
    if (-not [string]::IsNullOrWhiteSpace($nested)) { [void]$sb.AppendLine($nested) }
    [void]$sb.AppendLine('    </DirectoryRef>')
    [void]$sb.AppendLine('  </Fragment>')

    # One component per file (deterministic ids; PICXY.Pad.exe gets MainExe so
    # package.wxs can attach shortcuts to it).
    [void]$sb.AppendLine('  <Fragment>')
    [void]$sb.AppendLine('    <ComponentGroup Id="AppFiles">')
    $n = 0
    foreach ($f in $files) {
        $relDir = ""
        if ($f.DirectoryName.Length -gt $SourceRoot.Length) {
            $relDir = $f.DirectoryName.Substring($SourceRoot.Length).TrimStart('\')
        }
        $dirId = $dirIds[$relDir]
        $fileId = if ($f.Name -eq "PICXY.Pad.exe") { "MainExe" } else { "file_$n" }
        $n++
        [void]$sb.AppendLine("      <Component Id=`"cmp_$n`" Directory=`"$dirId`" Bitness=`"always64`">")
        [void]$sb.AppendLine("        <File Id=`"$fileId`" Source=`"$($f.FullName)`" KeyPath=`"yes`" />")
        [void]$sb.AppendLine('      </Component>')
    }
    [void]$sb.AppendLine('    </ComponentGroup>')
    [void]$sb.AppendLine('  </Fragment>')
    [void]$sb.AppendLine('</Wix>')

    Set-Content -Path $OutFile -Value $sb.ToString() -Encoding utf8
}

New-FilesWxs -SourceRoot $publish -OutFile (Join-Path $work "files.wxs")

Write-Host "[5/6] license RTF + build MSI"
$licenseText = Get-Content (Join-Path $root "LICENSE") -Raw
$rtfBody = $licenseText `
    -replace '\\', '\\' `
    -replace '\{', '\{' `
    -replace '\}', '\}' `
    -replace "`r?`n", '\par '
$rtf = "{\rtf1\ansi\deff0{\fonttbl{\f0 Consolas;}}\f0\fs16 " + $rtfBody + "}"
Set-Content -Path (Join-Path $work "license.rtf") -Value $rtf -Encoding ascii
Copy-Item (Join-Path $work "license.rtf") (Join-Path $wixSrc "license.rtf") -Force
Copy-Item (Join-Path $root "src/PICXY.Pad.App/Assets/picxy.ico") (Join-Path $wixSrc "picxy.ico") -Force

if (Test-Path $msi) { Remove-Item $msi -Force }
wix build -arch x64 `
    -ext $uiExt `
    -b $publish `
    (Join-Path $wixSrc "package.wxs") `
    (Join-Path $work "files.wxs") `
    -o $msi
if ($LASTEXITCODE -ne 0) { throw "wix build (msi) failed ($LASTEXITCODE)" }

Write-Host "[6/6] build Burn bundle (Setup exe)"
if (Test-Path $exe) { Remove-Item $exe -Force }
wix build -arch x64 `
    -ext $balExt `
    -b $work `
    -b $wixSrc `
    -b $OutDir `
    (Join-Path $wixSrc "bundle.wxs") `
    -o $exe
if ($LASTEXITCODE -ne 0) { throw "wix build (bundle) failed ($LASTEXITCODE)" }

Write-Host "Installer ready:"
Write-Host "  $exe"
$hash = (Get-FileHash -Path $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$sumsPath = Join-Path $OutDir "SHA256SUMS.txt"
# Force array — single-line Get-Content returns a string and "+" would
# concatenate the two hash lines into one (bug seen in run 50487140166).
$existing = @()
if (Test-Path $sumsPath) {
    $existing = @(Get-Content $sumsPath | Where-Object { $_ -notmatch "PICXY-PAD-Setup-x64\.exe$" })
}
(@($existing) + "$hash  PICXY-PAD-Setup-x64.exe") | Set-Content -Path $sumsPath -Encoding ascii
Write-Host "  SHA-256: $hash"
