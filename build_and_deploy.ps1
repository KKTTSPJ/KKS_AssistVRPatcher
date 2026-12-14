# Build KKS_AssistVRPatcher (Koikatsu Sunshine only) and copy the DLL to ..\Deploy\KKS_AssistVRPatcher.
# Place this folder directly under the game folder (the project references ..\..\BepInEx and ..\..\KoikatsuSunshine_Data).
# Requires the .NET SDK.

$ErrorActionPreference = "Stop"

$Project = "$PSScriptRoot\KKS_AssistVRPatcher\KKS_AssistVRPatcher.csproj"
$DeployDir = "$PSScriptRoot\..\Deploy\KKS_AssistVRPatcher"
$Dll = "$PSScriptRoot\KKS_AssistVRPatcher\bin\Release_KKS\net46\KKS_AssistVRPatcher.dll"

if (-not (Test-Path $DeployDir)) {
    New-Item -ItemType Directory -Force -Path $DeployDir | Out-Null
}

Write-Host "Building Release_KKS..." -ForegroundColor Cyan
dotnet build $Project --configuration Release_KKS
if ($LASTEXITCODE -ne 0) {
    Write-Error "Release_KKS Build failed!"
    exit 1
}

if (-not (Test-Path $Dll)) {
    Write-Error "KKS_AssistVRPatcher.dll not found at $Dll!"
    exit 1
}
Copy-Item $Dll -Destination $DeployDir -Force
Write-Host "Deployed: KKS_AssistVRPatcher.dll -> $DeployDir" -ForegroundColor Green
