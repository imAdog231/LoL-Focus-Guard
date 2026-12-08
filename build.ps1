param(
    [string]$DotnetPath = "dotnet",
    [string]$Configuration = "Release",
    [ValidateSet("stable", "beta", "dev")]
    [string]$Channel = "stable",
    [switch]$SelfContained = $true
)

$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectPath = Join-Path $RootDir "src\LoLFocusGuard\LoLFocusGuard.csproj"
$DistDir = Join-Path $RootDir "dist"

if (-not (Test-Path $ProjectPath)) {
    Write-Error "Project file not found: $ProjectPath"
    exit 1
}

if (Test-Path $DistDir) {
    Remove-Item -Path $DistDir -Recurse -Force
}
New-Item -ItemType Directory -Path $DistDir -Force | Out-Null

$scFlag = if ($SelfContained) { "true" } else { "false" }

function Build-PortableEdition {
    param(
        [string]$EditionName,
        [string]$OutputExeName
    )

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host " Building Portable $EditionName Edition ($OutputExeName)" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan

    $TempOut = Join-Path $RootDir "obj\publish-$EditionName"
    if (Test-Path $TempOut) {
        Remove-Item -Path $TempOut -Recurse -Force
    }

    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=$EditionName `
        -p:AppChannel=$Channel `
        -p:SelfContained=$scFlag `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $TempOut

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Portable build failed for $EditionName edition with exit code $LASTEXITCODE."
        exit $LASTEXITCODE
    }

    $BuiltExe = Join-Path $TempOut $OutputExeName
    if (-not (Test-Path $BuiltExe)) {
        Write-Error "Expected output executable not found: $BuiltExe"
        exit 1
    }

    $DestExe = Join-Path $DistDir $OutputExeName
    Copy-Item -Path $BuiltExe -Destination $DestExe -Force
    $SizeMB = [math]::Round((Get-Item $DestExe).Length / 1MB, 2)
    Write-Host " -> Portable Output: $DestExe ($SizeMB MB)" -ForegroundColor Green
}

function Build-InstallerPayload {
    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host " Building Shared Installer Payload (Non-Single-File)" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan

    $PayloadRoot = Join-Path $DistDir "installer-payload"
    $SharedDir = Join-Path $PayloadRoot "shared"
    $AdminHostDir = Join-Path $PayloadRoot "admin"
    $StandardHostDir = Join-Path $PayloadRoot "standard"
    $TempStandardDir = Join-Path $RootDir "obj\publish-Installer-Standard"

    New-Item -ItemType Directory -Path $SharedDir -Force | Out-Null
    New-Item -ItemType Directory -Path $AdminHostDir -Force | Out-Null
    New-Item -ItemType Directory -Path $StandardHostDir -Force | Out-Null

    if (Test-Path $TempStandardDir) {
        Remove-Item -Path $TempStandardDir -Recurse -Force
    }

    # 1. Publish shared runtime + Admin apphost
    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=Admin `
        -p:AppChannel=$Channel `
        -p:InstallerMode=true `
        -p:SelfContained=$scFlag `
        -p:PublishSingleFile=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $SharedDir

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Installer shared/Admin payload build failed with exit code $LASTEXITCODE."
        exit $LASTEXITCODE
    }

    $AdminExe = Join-Path $SharedDir "LoL-Focus-Guard.exe"
    if (-not (Test-Path $AdminExe)) {
        Write-Error "Expected Admin installer launcher not found: $AdminExe"
        exit 1
    }
    Move-Item -Path $AdminExe -Destination (Join-Path $AdminHostDir "LoL-Focus-Guard.exe") -Force

    # 2. Publish Standard apphost (shares the exact same LoL-Focus-Guard.dll & .NET 8 runtime)
    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=Standard `
        -p:AppChannel=$Channel `
        -p:InstallerMode=true `
        -p:SelfContained=$scFlag `
        -p:PublishSingleFile=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $TempStandardDir

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Installer Standard launcher build failed with exit code $LASTEXITCODE."
        exit $LASTEXITCODE
    }

    $StandardExe = Join-Path $TempStandardDir "LoL-Focus-Guard.exe"
    if (-not (Test-Path $StandardExe)) {
        Write-Error "Expected Standard installer launcher not found: $StandardExe"
        exit 1
    }
    Copy-Item -Path $StandardExe -Destination (Join-Path $StandardHostDir "LoL-Focus-Guard.exe") -Force

    $SharedSizeMB = [math]::Round(((Get-ChildItem $SharedDir -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1MB, 2)
    Write-Host " -> Shared Runtime Payload: $SharedDir ($SharedSizeMB MB uncompressed)" -ForegroundColor Green
}

Build-PortableEdition -EditionName "Standard" -OutputExeName "LoL-Focus-Guard-Standard.exe"
Build-PortableEdition -EditionName "Admin" -OutputExeName "LoL-Focus-Guard-Admin.exe"
Build-InstallerPayload

Write-Host ""
Write-Host "All portable editions & shared installer payload built successfully with 0 errors!" -ForegroundColor Green
Get-ChildItem $DistDir -File | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length / 1MB, 2)}} | Format-Table -AutoSize
