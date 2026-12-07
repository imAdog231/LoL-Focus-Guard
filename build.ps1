param(
    [string]$DotnetPath = "dotnet",
    [string]$Configuration = "Release",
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

function Build-Edition {
    param(
        [string]$EditionName,
        [string]$OutputExeName
    )

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host " Building $EditionName Edition ($OutputExeName)" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan

    $TempOut = Join-Path $RootDir "obj\publish-$EditionName"
    if (Test-Path $TempOut) {
        Remove-Item -Path $TempOut -Recurse -Force
    }

    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=$EditionName `
        -p:SelfContained=$scFlag `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -o $TempOut

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Build failed for $EditionName edition with exit code $LASTEXITCODE."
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
    Write-Host " -> Output: $DestExe ($SizeMB MB)" -ForegroundColor Green
}

Build-Edition -EditionName "Standard" -OutputExeName "LoL-Focus-Guard-Standard.exe"
Build-Edition -EditionName "Admin" -OutputExeName "LoL-Focus-Guard-Admin.exe"

Write-Host ""
Write-Host "All editions built successfully with 0 errors!" -ForegroundColor Green
Get-ChildItem $DistDir | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length / 1MB, 2)}} | Format-Table -AutoSize
