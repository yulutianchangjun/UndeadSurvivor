<#
.SYNOPSIS
  一键构建 Windows x64 发布包（Release / Development / All），类似前端 npm run build。

.DESCRIPTION
  调用 Unity 批处理模式执行 Assets/Editor/BuildScript.cs 中的对应方法：
    - Release      -> BuildScript.BuildWindowsRelease      -> Build/Release/Windows + Build/Release/UndeadSurvivor_Win64_v<版本>.zip
    - Development  -> BuildScript.BuildWindowsDevelopment  -> Build/Development/Windows
    - All          -> 依次构建 Release 与 Development（任意一个失败立即以非 0 退出）
  日志输出到 Logs/build_release.log / Logs/build_development.log。

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1
  powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration All
  powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration Development -UnityPath "C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
#>
param(
    [ValidateSet("Release", "Development", "All")]
    [string]$Configuration = "Release",

    [string]$UnityPath = "",

    [string]$ProjectPath = ""
)

$ErrorActionPreference = "Stop"
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

# 1. 定位项目根目录（scripts 的上一级）
if (-not $ProjectPath) {
    $ProjectPath = Split-Path -Parent $PSScriptRoot
}

if (-not (Test-Path (Join-Path $ProjectPath "Assets"))) {
    throw "项目目录无效（未找到 Assets）：$ProjectPath"
}

# 2. 定位 Unity 编辑器：-UnityPath > 环境变量 UNITY_PATH > 常见安装位置
if (-not $UnityPath) {
    $candidates = @()
    if ($env:UNITY_PATH) { $candidates += $env:UNITY_PATH }
    $candidates += "E:\DevTools\unity\unity_version\ver.2022.3.22f1\Unity 2022.3.22f1\Editor\Unity.exe"
    $candidates += "C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
    $candidates += "C:\Program Files\Unity\Editor\Unity.exe"
    $UnityPath = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

if (-not $UnityPath -or -not (Test-Path $UnityPath)) {
    throw "找不到 Unity 编辑器。请通过 -UnityPath 参数或 UNITY_PATH 环境变量指定 Unity.exe 的路径。"
}

$logsDir = Join-Path $ProjectPath "Logs"
New-Item -ItemType Directory -Force -Path $logsDir | Out-Null

$configs = if ($Configuration -eq "All") { @("Release", "Development") } else { @($Configuration) }
$methodByConfig = @{
    "Release"     = "BuildScript.BuildWindowsRelease"
    "Development" = "BuildScript.BuildWindowsDevelopment"
}

foreach ($config in $configs) {
    $method = $methodByConfig[$config]
    $logPath = Join-Path $logsDir ("build_{0}.log" -f $config.ToLowerInvariant())

    Write-Host "=========================================================="
    Write-Host "开始构建 Windows x64 - $config"
    Write-Host "  项目：$ProjectPath"
    Write-Host "  Unity：$UnityPath"
    Write-Host "  方法：$method"
    Write-Host "  日志：$logPath"
    Write-Host "=========================================================="

    # 注意：Unity.exe 是 GUI 子系统程序，PowerShell 直接 & 调用不会等待其结束且 $LASTEXITCODE 为空；
    # 必须用 Start-Process -Wait -PassThru 等待整个进程树并读取真实退出码（否则包管理器服务会随父进程提前退出而启动失败）。
    $argumentLine = "-batchmode -nographics -quit -projectPath `"$ProjectPath`" -executeMethod $method -logFile `"$logPath`""
    $process = Start-Process -FilePath $UnityPath -ArgumentList $argumentLine -Wait -PassThru -NoNewWindow
    $exitCode = $process.ExitCode

    if ($exitCode -ne 0) {
        Write-Host "构建失败（exit=$exitCode）。日志关键信息：" -ForegroundColor Red
        if (Test-Path $logPath) {
            Select-String -Path $logPath -Pattern "\[BuildScript\]|error CS\d+|Build Finished|Exception" |
                Select-Object -Last 15 |
                ForEach-Object { Write-Host ("  " + $_.Line) }
        }
        exit $exitCode
    }

    Write-Host "构建成功：$config" -ForegroundColor Green
}

if ($configs -contains "Release") {
    $releaseDir = Join-Path $ProjectPath "Build\Release"
    $zip = Get-ChildItem -Path $releaseDir -Filter "UndeadSurvivor_Win64_v*.zip" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($zip) {
        Write-Host ("发布压缩包：{0}（{1:N1} MB）" -f $zip.FullName, ($zip.Length / 1MB)) -ForegroundColor Green
    }
    Write-Host "Release 目录：$(Join-Path $releaseDir 'Windows')"
}

Write-Host "全部完成。"
exit 0
