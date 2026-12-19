<#
.SYNOPSIS
    Installs the Unity Android build support module for Chaos Doom.

.DESCRIPTION
    The Android player module has to live inside the Unity editor install
    (C:\Program Files\...), so this script needs administrator rights and will
    re-launch itself with a UAC prompt.

    It does three things:
      1. Runs the Unity Android support installer silently (PlaybackEngines\AndroidPlayer).
      2. Unpacks the SDK / NDK / OpenJDK archives into the layout Unity expects.
      3. Writes the SDK license files and verifies the toolchain.

    After it finishes, Unity can build APKs without any extra setup and
    `ChaosDoom.Editor.BuildScript.BuildAndroid` will work in batchmode.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\android\Install-UnityAndroidModule.ps1

.NOTES
    Archive folder defaults to the download cache used while setting this up.
    Pass -ArchiveDir to point at a different folder with the same file names.
#>
[CmdletBinding()]
param(
    [string]$UnityVersion = '6000.6.12f1',
    [string]$ArchiveDir = "$env:LOCALAPPDATA\Temp\opencode\android_module\files",
    [string]$EditorRoot = '',
    [switch]$SkipModuleInstall,
    [switch]$Force,
    [switch]$NoPause,
    [switch]$Transcript
)

$ErrorActionPreference = 'Stop'

if (-not $EditorRoot) {
    $EditorRoot = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor"
}

# ---------------------------------------------------------------- elevation --
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host 'Administrator rights are required - asking Windows for elevation...' -ForegroundColor Yellow
    $arguments = @(
        '-NoProfile',
        '-ExecutionPolicy', 'Bypass',
        '-File', "`"$PSCommandPath`"",
        '-UnityVersion', "`"$UnityVersion`"",
        '-ArchiveDir', "`"$ArchiveDir`"",
        '-EditorRoot', "`"$EditorRoot`""
    )
    if ($SkipModuleInstall) { $arguments += '-SkipModuleInstall' }
    if ($Force) { $arguments += '-Force' }
    if ($NoPause) { $arguments += '-NoPause' }
    if ($Transcript) { $arguments += '-Transcript' }
    Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -Verb RunAs | Out-Null
    return
}

if ($Transcript) {
    $transcriptPath = Join-Path $env:TEMP 'chaosdoom-android-install.log'
    if (Test-Path $transcriptPath) { Remove-Item $transcriptPath -Force }
    Start-Transcript -Path $transcriptPath -Force | Out-Null
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

$player = Join-Path $EditorRoot 'Data\PlaybackEngines\AndroidPlayer'
$sdk = Join-Path $player 'SDK'
$ndk = Join-Path $player 'NDK'
$jdk = Join-Path $player 'OpenJDK'

Write-Host ''
Write-Host "Unity editor : $EditorRoot"
Write-Host "Archives     : $ArchiveDir"
Write-Host "Player module: $player"
Write-Host ''

if (-not (Test-Path (Join-Path $EditorRoot 'Unity.exe'))) {
    throw "Unity.exe not found under $EditorRoot - check -UnityVersion / -EditorRoot."
}

function Expand-Zip {
    param([string]$Zip, [string]$Destination)

    if (-not (Test-Path $Zip)) { throw "Missing archive: $Zip" }
    if (Test-Path $Destination) {
        if (-not $Force) { throw "$Destination already exists (pass -Force to replace it)." }
        Remove-Item $Destination -Recurse -Force
    }
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Write-Host ("  unpacking {0} ..." -f (Split-Path $Zip -Leaf))
    [System.IO.Compression.ZipFile]::ExtractToDirectory($Zip, $Destination)
}

function Move-Children {
    param([string]$From, [string]$To)

    New-Item -ItemType Directory -Path $To -Force | Out-Null
    Get-ChildItem -LiteralPath $From -Force | ForEach-Object {
        Move-Item -LiteralPath $_.FullName -Destination (Join-Path $To $_.Name) -Force
    }
}

# ------------------------------------------------------- 1. player module ----
$playerInstalled = Test-Path (Join-Path $player 'UnityEditor.Android.Extensions.dll')
if ($SkipModuleInstall) {
    Write-Host 'Skipping the player module installer (-SkipModuleInstall).'
}
elseif ($playerInstalled -and -not $Force) {
    Write-Host 'Android player module already installed.'
}
else {
    $installer = Get-ChildItem -LiteralPath $ArchiveDir -Filter 'UnitySetup-Android-Support-for-Editor-*.exe' |
        Sort-Object Name -Descending | Select-Object -First 1
    if (-not $installer) { throw "No UnitySetup-Android-Support-for-Editor-*.exe in $ArchiveDir." }

    Write-Host ("Installing player module: {0} ({1:N0} MB)" -f $installer.Name, ($installer.Length / 1MB))
    $log = Join-Path $env:TEMP 'unity-android-module-install.log'
    $process = Start-Process -FilePath $installer.FullName -ArgumentList '/S' -PassThru -Wait
    Write-Host "  installer exit code: $($process.ExitCode)"

    if (-not (Test-Path (Join-Path $player 'UnityEditor.Android.Extensions.dll'))) {
        # Some Unity installers only understand the legacy quiet flag.
        Write-Host '  retrying with -q ...' -ForegroundColor Yellow
        $process = Start-Process -FilePath $installer.FullName -ArgumentList '-q' -PassThru -Wait
        Write-Host "  installer exit code: $($process.ExitCode)"
    }

    if (-not (Test-Path (Join-Path $player 'UnityEditor.Android.Extensions.dll'))) {
        throw "The player module still is not in $player. Run $($installer.Name) by hand and re-run this script with -SkipModuleInstall."
    }
    Write-Host '  player module installed.'
}

# ---------------------------------------------------------------- 2. SDK -----
New-Item -ItemType Directory -Path $sdk -Force | Out-Null

# cmdline-tools (zip root is cmdline-tools/) -> SDK\cmdline-tools\latest
$cmdline = Join-Path $sdk 'cmdline-tools\latest'
if ((Test-Path (Join-Path $cmdline 'bin\sdkmanager.bat')) -and -not $Force) {
    Write-Host 'cmdline-tools already present.'
}
else {
    $staging = Join-Path $env:TEMP 'chaosdoom-cmdline-tools'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'commandlinetools-win-21.0.zip') -Destination $staging
    $inner = Join-Path $staging 'cmdline-tools'
    if (-not (Test-Path $inner)) { $inner = $staging }
    if (Test-Path $cmdline) { Remove-Item $cmdline -Recurse -Force }
    New-Item -ItemType Directory -Path $cmdline -Force | Out-Null
    Move-Children -From $inner -To $cmdline
    Remove-Item $staging -Recurse -Force
}

# platforms
$platforms = Join-Path $sdk 'platforms'
New-Item -ItemType Directory -Path $platforms -Force | Out-Null
foreach ($zipName in @('platform-36_r02.zip', 'platform-34-ext7_r02.zip')) {
    $zip = Join-Path $ArchiveDir $zipName
    if (-not (Test-Path $zip)) { continue }
    $staging = Join-Path $env:TEMP ('chaosdoom-' + [IO.Path]::GetFileNameWithoutExtension($zipName))
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip $zip -Destination $staging
    foreach ($folder in Get-ChildItem $staging -Directory) {
        $target = Join-Path $platforms $folder.Name
        if (Test-Path $target) { if (-not $Force) { continue } Remove-Item $target -Recurse -Force }
        Move-Item $folder.FullName $target
    }
    Remove-Item $staging -Recurse -Force
}

# build-tools (the r36 zip unpacks as android-16/ but reports 36.0.0)
$buildTools = Join-Path $sdk 'build-tools'
New-Item -ItemType Directory -Path $buildTools -Force | Out-Null
if (-not (Test-Path (Join-Path $buildTools '36.0.0\aapt2.exe')) -or $Force) {
    $staging = Join-Path $env:TEMP 'chaosdoom-build-tools'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'build-tools_r36_windows.zip') -Destination $staging
    $root = Get-ChildItem $staging -Directory | Select-Object -First 1
    $target = Join-Path $buildTools '36.0.0'
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Move-Item $root.FullName $target
    Remove-Item $staging -Recurse -Force
}

# platform-tools (adb)
if (-not (Test-Path (Join-Path $sdk 'platform-tools\adb.exe')) -or $Force) {
    $staging = Join-Path $env:TEMP 'chaosdoom-platform-tools'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'platform-tools_r37.0.1-win.zip') -Destination $staging
    $root = Join-Path $staging 'platform-tools'
    if (-not (Test-Path $root)) { $root = (Get-ChildItem $staging -Directory | Select-Object -First 1).FullName }
    $target = Join-Path $sdk 'platform-tools'
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Move-Item -LiteralPath $root -Destination $target
    Remove-Item $staging -Recurse -Force
}

# cmake (zip root is bin/, share/, source.properties)
if (-not (Test-Path (Join-Path $sdk 'cmake\3.22.1\bin\cmake.exe')) -or $Force) {
    $staging = Join-Path $env:TEMP 'chaosdoom-cmake'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'cmake-3.22.1-windows.zip') -Destination $staging
    $target = Join-Path $sdk 'cmake\3.22.1'
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Move-Children -From $staging -To $target
    Remove-Item $staging -Recurse -Force
}

# Licenses so Gradle does not stop for unaccepted SDK packages.
$licenses = Join-Path $sdk 'licenses'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
@(
    '24333f8a63b6825ea9c5514f83c2829b004d1fee',
    'd56f5187479451eabf01fb78af6dfcb131a6481e'
) | Set-Content -Path (Join-Path $licenses 'android-sdk-license') -Encoding ASCII
@('84831b9409646a918e30573bab4c9c91346d8abd') |
    Set-Content -Path (Join-Path $licenses 'android-sdk-preview-license') -Encoding ASCII

# ---------------------------------------------------------------- 3. NDK -----
if (-not (Test-Path (Join-Path $ndk 'source.properties')) -or $Force) {
    $staging = Join-Path $env:TEMP 'chaosdoom-ndk'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'android-ndk-r27c-windows.zip') -Destination $staging
    $root = Get-ChildItem $staging -Directory | Select-Object -First 1
    if (Test-Path $ndk) { Remove-Item $ndk -Recurse -Force }
    Move-Item $root.FullName $ndk
    Remove-Item $staging -Recurse -Force
}

# ---------------------------------------------------------------- 4. JDK -----
if (-not (Test-Path (Join-Path $jdk 'bin\java.exe')) -or $Force) {
    $staging = Join-Path $env:TEMP 'chaosdoom-openjdk'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    Expand-Zip -Zip (Join-Path $ArchiveDir 'openjdk-17.0.21.1-2.zip') -Destination $staging
    if (Test-Path $jdk) { Remove-Item $jdk -Recurse -Force }
    Move-Item $staging $jdk
}

# ------------------------------------------------------------- 5. verify -----
Write-Host ''
Write-Host 'Verifying toolchain...' -ForegroundColor Cyan
$checks = @(
    @{ Name = 'player module'; Path = Join-Path $player 'UnityEditor.Android.Extensions.dll' },
    @{ Name = 'sdkmanager';    Path = Join-Path $sdk 'cmdline-tools\latest\bin\sdkmanager.bat' },
    @{ Name = 'android-36 jar';Path = Join-Path $sdk 'platforms\android-36\android.jar' },
    @{ Name = 'build-tools 36';Path = Join-Path $sdk 'build-tools\36.0.0\aapt2.exe' },
    @{ Name = 'adb';           Path = Join-Path $sdk 'platform-tools\adb.exe' },
    @{ Name = 'cmake 3.22.1';  Path = Join-Path $sdk 'cmake\3.22.1\bin\cmake.exe' },
    @{ Name = 'NDK r27c';      Path = Join-Path $ndk 'source.properties' },
    @{ Name = 'OpenJDK 17';    Path = Join-Path $jdk 'bin\java.exe' }
)
$missing = 0
foreach ($check in $checks) {
    $ok = Test-Path $check.Path
    if (-not $ok) { $missing++ }
    $status = if ($ok) { 'OK  ' } else { 'MISS' }
    $colour = if ($ok) { 'Green' } else { 'Red' }
    Write-Host ("  [{0}] {1}" -f $status, $check.Name) -ForegroundColor $colour
}

if (Test-Path (Join-Path $jdk 'bin\java.exe')) {
    # java writes its version banner to stderr; keep that from aborting the script.
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $javaVersion = & (Join-Path $jdk 'bin\java.exe') -version 2>&1 | Select-Object -First 1
    $ErrorActionPreference = $previousPreference
    Write-Host "  java: $javaVersion"
}
if (Test-Path (Join-Path $ndk 'source.properties')) {
    $ndkRevision = Select-String -Path (Join-Path $ndk 'source.properties') -Pattern 'Pkg.Revision' |
        Select-Object -First 1
    Write-Host "  ndk : $($ndkRevision.Line.Trim())"
}

Write-Host ''
if ($Transcript) { Stop-Transcript | Out-Null }
if ($missing -gt 0) {
    Write-Host "$missing component(s) missing - see the list above." -ForegroundColor Red
    if (-not $NoPause) { Read-Host 'Press Enter to close' }
    exit 1
}

Write-Host 'Android build support is ready.' -ForegroundColor Green
Write-Host 'Next: Unity -batchmode -quit -buildTarget Android -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroid'
Write-Host ''
if (-not $NoPause) { Read-Host 'Press Enter to close' }
