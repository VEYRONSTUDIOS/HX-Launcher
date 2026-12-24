$ErrorActionPreference = "Stop"

$ProjectRoot = $PSScriptRoot
$LauncherProject = Join-Path $ProjectRoot "HXLauncher\HXLauncher.csproj"
$UpdaterProject = Join-Path $ProjectRoot "HXUpdater\HXUpdater.csproj"
$InstallerProject = Join-Path $ProjectRoot "HXInstaller\HXInstaller.csproj"

$Artifacts = Join-Path $ProjectRoot "artifacts"
$Dist = Join-Path $ProjectRoot "dist"
$Payload = Join-Path $Dist "LauncherPayload"

foreach ($Project in @($LauncherProject, $UpdaterProject, $InstallerProject)) {
    if (-not (Test-Path $Project)) {
        throw "Project not found: $Project"
    }
}

Write-Host "Cleaning previous build..." -ForegroundColor Cyan

if (Test-Path $Artifacts) { Remove-Item $Artifacts -Recurse -Force }
if (Test-Path $Dist) { Remove-Item $Dist -Recurse -Force }

New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path $Payload -Force | Out-Null

$PublishArgs = @(
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true"
)

Write-Host "Publishing HX Launcher..." -ForegroundColor Cyan

dotnet publish $LauncherProject @PublishArgs -o $Payload
if ($LASTEXITCODE -ne 0) { throw "Launcher publish failed." }

Write-Host "Publishing HX Updater..." -ForegroundColor Cyan

$UpdaterOut = Join-Path $Artifacts "Updater"
dotnet publish $UpdaterProject @PublishArgs -o $UpdaterOut
if ($LASTEXITCODE -ne 0) { throw "Updater publish failed." }

Write-Host "Adding updater to launcher payload..." -ForegroundColor Cyan

Copy-Item "$UpdaterOut\*" $Payload -Recurse -Force

if (-not (Test-Path "$Payload\HXLauncher.exe")) {
    throw "HXLauncher.exe missing."
}

if (-not (Test-Path "$Payload\HXUpdater.exe")) {
    throw "HXUpdater.exe missing."
}

Write-Host "Publishing HX Installer..." -ForegroundColor Cyan

$InstallerOut = Join-Path $Artifacts "Installer"
dotnet publish $InstallerProject @PublishArgs -o $InstallerOut
if ($LASTEXITCODE -ne 0) { throw "Installer publish failed." }

$InstallerExe = Join-Path $InstallerOut "HXInstaller.exe"
if (-not (Test-Path $InstallerExe)) {
    throw "HXInstaller.exe missing."
}

Copy-Item $InstallerExe (Join-Path $Dist "HXInstaller.exe") -Force

Write-Host "`nFINAL PACKAGE VERIFICATION" -ForegroundColor Cyan

foreach ($File in @(
    "$Dist\HXInstaller.exe",
    "$Payload\HXLauncher.exe",
    "$Payload\HXUpdater.exe"
)) {
    if (-not (Test-Path $File)) {
        throw "Missing package file: $File"
    }
    Write-Host "FOUND: $File" -ForegroundColor Green
}

Write-Host "`nBUILD COMPLETE!" -ForegroundColor Green
Write-Host "Installer: $Dist\HXInstaller.exe"
Write-Host "Launcher: $Payload\HXLauncher.exe"
Write-Host "Updater: $Payload\HXUpdater.exe"
Write-Host "Distribute the complete dist folder." -ForegroundColor Yellow
