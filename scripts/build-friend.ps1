param(
    [ValidateSet("Admin", "Standard")]
    [string]$Edition = "Admin",
    [string]$Configuration = "Release",
    [string]$DotnetPath = "",
    [string]$VersionSuffix = "",
    [string[]]$EnabledFeatures = @("friend.early-access", "friend.random-quote-pool", "friend.lobby-multi-search"),
    [string]$ManifestUrl = "https://raw.githubusercontent.com/imAdog231/LoL-Focus-Guard/main/channels/friend.json",
    [switch]$UpdateManifest,
    [switch]$InstallLocal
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

Get-ChildItem -Path $UpdaterStageDir -Filter "LoLFocusGuard.Updater.*" | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination (Join-Path $StageDir $_.Name) -Force
}

$ChannelConfig = [ordered]@{
    channel         = "friend"
    manifestUrl     = $ManifestUrl
    enabledFeatures = @($EnabledFeatures | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}
$ChannelConfigJson = $ChannelConfig | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText((Join-Path $StageDir "channel.json"), $ChannelConfigJson, (New-Object System.Text.UTF8Encoding($false)))

$GuideContent = @"
============================================================
 LoL Focus Guard (Friend Test Channel / $TagVersion)
 首次使用與免 UAC 一鍵更新指南
============================================================

【1. 建議安裝路徑（免 UAC 一鍵自動更新）】
請將本壓縮包所有檔案解壓縮至一般使用者可寫入的目錄：
  %LocalAppData%\LoL-Focus-Guard-Friend\

快速開啟該資料夾的方式：
  1. 按下鍵盤 Win + R
  2. 貼上 %LocalAppData%\LoL-Focus-Guard-Friend 後按 Enter（若提示找不到，請先於 %LocalAppData% 內新建「LoL-Focus-Guard-Friend」資料夾）
  3. 將壓縮包內所有檔案完整放入該資料夾，再雙擊 LoL-Focus-Guard.exe 即可使用。

說明：放置於 %LocalAppData%\LoL-Focus-Guard-Friend\ 時，日後點擊「檢查更新 → 一鍵更新」將由純 C# 更新程式 LoLFocusGuard.Updater.exe 直接完成背景覆蓋與重啟，全程無需跳出 UAC 提權視窗。

【2. 若出現 Windows SmartScreen 提示】
因本專案為無付費商業數位簽章的公開原始碼測試版，初次執行若出現「Windows 已保護您的電腦」：
  請點擊「其他資訊」→「仍要執行」即可正常啟動。

【3. 設定檔獨立隔離】
朋友測試版使用獨立設定檔（%LocalAppData%\LoL-Focus-Guard\settings.friend.json），不會覆蓋正式版設定。

【4. 選用：Windows 安全性（Defender）資料夾排除設定】
若希望完全避免背景防護掃描延遲，可手動將安裝資料夾加入排除清單：
  1. 開啟「Windows 安全性」→「病毒與威脅防護」
  2. 點擊「管理設定」→ 捲動至「排除項目」→「新增或移除排除項目」
  3. 點擊「新增排除項目」→「資料夾」，選擇：
     %LocalAppData%\LoL-Focus-Guard-Friend
"@
[System.IO.File]::WriteAllText((Join-Path $StageDir "README-First-Run.txt"), $GuideContent, (New-Object System.Text.UTF8Encoding($true)))

if ($InstallLocal) {
    $LocalFriendDir = Join-Path $env:LOCALAPPDATA "LoL-Focus-Guard-Friend"
    New-Item -ItemType Directory -Path $LocalFriendDir -Force | Out-Null
    Copy-Item -Path (Join-Path $StageDir "*") -Destination $LocalFriendDir -Recurse -Force
    Write-Host "Installed local friend build to: $LocalFriendDir" -ForegroundColor Yellow
}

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
Write-Host " Install  : %LocalAppData%\LoL-Focus-Guard-Friend\"
Write-Host " Package  : $ZipPath ($SizeMB MB)"
Write-Host " SHA-256  : $HashResult"
Write-Host " Checksum : $ChecksumFile"
Write-Host " Features : $($EnabledFeatures -join ', ')"
Write-Host ""
