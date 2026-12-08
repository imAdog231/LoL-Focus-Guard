param(
    [string]$TargetDir = "",
    [ValidateSet("Admin", "Standard")]
    [string]$Edition = "Admin",
    [string]$Configuration = "Release",
    [string]$DotnetPath = "",
    [switch]$Portable,
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($TargetDir)) {
    if ($Edition -eq "Admin") {
        $TargetDir = "$env:ProgramFiles\LoL Focus Guard"
    } else {
        $TargetDir = Join-Path $env:LOCALAPPDATA "LoL-Focus-Guard-Standard"
    }
}

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$ProjectPath = Join-Path $RootDir "src\LoLFocusGuard\LoLFocusGuard.csproj"

if (-not (Test-Path $ProjectPath)) {
    Write-Error "Project file not found: $ProjectPath"
    exit 1
}

if ([string]::IsNullOrWhiteSpace($DotnetPath)) {
    $preferred = "C:\AI_Work\dotnet-sdk-8\dotnet.exe"
    if (Test-Path $preferred) {
        $DotnetPath = $preferred
    } else {
        $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($cmd) {
            $DotnetPath = $cmd.Source
        }
    }
}

if ([string]::IsNullOrWhiteSpace($DotnetPath)) {
    Write-Error "dotnet SDK not found. Pass -DotnetPath explicitly."
    exit 1
}

$StageDir = Join-Path $RootDir "obj\local-update-$Edition"
if (Test-Path $StageDir) {
    Remove-Item -Path $StageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " Local Update: Building $Edition Edition ($Configuration)" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

if ($Portable) {
    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=$Edition `
        -p:SelfContained=true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $StageDir
    $ExeName = "LoL-Focus-Guard-$Edition.exe"
} else {
    & $DotnetPath publish $ProjectPath `
        -c $Configuration `
        -r win-x64 `
        -p:Edition=$Edition `
        -p:InstallerMode=true `
        -p:SelfContained=true `
        -p:PublishSingleFile=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $StageDir
    $ExeName = "LoL-Focus-Guard.exe"
}

if ($LASTEXITCODE -ne 0) {
    Write-Error "Publish failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

$ProcessNames = @("LoL-Focus-Guard", "LoL-Focus-Guard-Admin", "LoL-Focus-Guard-Standard")
foreach ($procName in $ProcessNames) {
    $running = Get-Process -Name $procName -ErrorAction SilentlyContinue
    if ($running) {
        Write-Host "Stopping running process: $procName ..." -ForegroundColor Yellow
        $running | Stop-Process -Force -ErrorAction SilentlyContinue
        $running | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
    }
}

try {
    if (-not (Test-Path $TargetDir)) {
        New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
    }

    Write-Host "Copying updated files to $TargetDir ..." -ForegroundColor Cyan
    if ($Portable) {
        $srcExe = Join-Path $StageDir $ExeName
        Copy-Item -Path $srcExe -Destination (Join-Path $TargetDir $ExeName) -Force
    } else {
        Copy-Item -Path (Join-Path $StageDir "*") -Destination $TargetDir -Recurse -Force
    }
}
catch [System.UnauthorizedAccessException] {
    Write-Error "Access denied writing to '$TargetDir'. Please run PowerShell as Administrator or pass a user-writable -TargetDir."
    exit 1
}

$TargetExe = Join-Path $TargetDir $ExeName
Write-Host "Local update complete: $TargetExe" -ForegroundColor Green

if (-not $NoLaunch) {
    if (Test-Path $TargetExe) {
        Write-Host "Launching $TargetExe ..." -ForegroundColor Cyan
        Start-Process -FilePath $TargetExe
    } else {
        Write-Warning "Expected executable not found at $TargetExe"
    }
}
