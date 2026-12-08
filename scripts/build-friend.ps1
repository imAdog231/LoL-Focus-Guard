param(
    [ValidateSet("Admin", "Standard")]
    [string]$Edition = "Admin",
    [string]$Configuration = "Release",
    [string]$DotnetPath = "",
    [string]$VersionSuffix = "",
    [string[]]$EnabledFeatures = @("friend.early-access"),
    [string]$ManifestUrl = "https://raw.githubusercontent.com/imAdog231/LoL-Focus-Guard/main/channels/friend.json",
    [switch]$UpdateManifest
)

$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$ProjectPath = Join-Path $RootDir "src\LoLFocusGuard\LoLFocusGuard.csproj"
$UpdaterProjectPath = Join-Path $RootDir "src\LoLFocusGuard.Updater\LoLFocusGuard.Updater.csproj"
$DistDir = Join-Path $RootDir "dist"
$ManifestPath = Join-Path $RootDir "channels\friend.json"

if (-not (Test-Path $ProjectPath)) {
    Write-Error "Project file not found: $ProjectPath"
    exit 1
}
if (-not (Test-Path $UpdaterProjectPath)) {
    Write-Error "Updater project file not found: $UpdaterProjectPath"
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

[xml]$csprojXml = Get-Content -Path $ProjectPath -Raw
$BaseVersion = ($csprojXml.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if ([string]::IsNullOrWhiteSpace($BaseVersion)) {
    $BaseVersion = "1.0.0"
}

$TagVersion = if ([string]::IsNullOrWhiteSpace($VersionSuffix)) {
    "v$BaseVersion-friend"
} else {
    "v$BaseVersion-friend.$VersionSuffix"
}

$StageDir = Join-Path $RootDir "obj\publish-friend-$Edition"
$UpdaterStageDir = Join-Path $RootDir "obj\publish-friend-updater"

foreach ($dir in @($StageDir, $UpdaterStageDir)) {
    if (Test-Path $dir) {
        Remove-Item -Path $dir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
}

New-Item -ItemType Directory -Path $DistDir -Force | Out-Null

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " Building Friend Channel ($TagVersion / $Edition)" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

& $DotnetPath publish $ProjectPath `
    -c $Configuration `
    -r win-x64 `
    -p:Edition=$Edition `
    -p:InstallerMode=true `
    -p:AppChannel=friend `
    -p:SelfContained=true `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $StageDir

if ($LASTEXITCODE -ne 0) {
    Write-Error "Friend app publish failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " Building Antivirus-Friendly Zip Updater Helper" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

& $DotnetPath publish $UpdaterProjectPath `
    -c $Configuration `
    -r win-x64 `
    -p:SelfContained=true `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $UpdaterStageDir

if ($LASTEXITCODE -ne 0) {
    Write-Error "Updater helper publish failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

Get-ChildItem -Path $UpdaterStageDir -Filter "LoL-Focus-Guard-Updater.*" | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination (Join-Path $StageDir $_.Name) -Force
}

$ChannelConfig = [ordered]@{
    channel         = "friend"
    manifestUrl     = $ManifestUrl
    enabledFeatures = @($EnabledFeatures | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}
$ChannelConfigJson = $ChannelConfig | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText((Join-Path $StageDir "channel.json"), $ChannelConfigJson, (New-Object System.Text.UTF8Encoding($false)))

$ZipName = "LoL-Focus-Guard-Friend-$TagVersion-$Edition.zip"
$ZipPath = Join-Path $DistDir $ZipName
if (Test-Path $ZipPath) {
    Remove-Item -Path $ZipPath -Force
}

Compress-Archive -Path (Join-Path $StageDir "*") -DestinationPath $ZipPath -CompressionLevel Optimal

$HashResult = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$SizeMB = [math]::Round((Get-Item $ZipPath).Length / 1MB, 2)

$ChecksumFile = Join-Path $DistDir "LoL-Focus-Guard-Friend-SHA256SUMS.txt"
[System.IO.File]::WriteAllText($ChecksumFile, "$HashResult  $ZipName`n", (New-Object System.Text.UTF8Encoding($false)))

if ($UpdateManifest) {
    $ManifestObj = [ordered]@{
        channel        = "friend"
        version        = $BaseVersion
        tag            = $TagVersion
        publishedAtUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
        releaseUrl     = "https://github.com/imAdog231/LoL-Focus-Guard/releases/tag/$TagVersion"
        zipDownloadUrl = "https://github.com/imAdog231/LoL-Focus-Guard/releases/download/$TagVersion/$ZipName"
        sha256         = $HashResult
        releaseNotes   = "Friend test channel build ($TagVersion)."
        enabledFeatures = @($EnabledFeatures | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }
    $ManifestJson = $ManifestObj | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText($ManifestPath, "$ManifestJson`n", (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "Updated manifest: $ManifestPath" -ForegroundColor Yellow
}

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " Friend Channel Package Ready!" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Write-Host " Version  : $TagVersion ($Edition)"
Write-Host " Package  : $ZipPath ($SizeMB MB)"
Write-Host " SHA-256  : $HashResult"
Write-Host " Checksum : $ChecksumFile"
Write-Host " Features : $($EnabledFeatures -join ', ')"
Write-Host ""
