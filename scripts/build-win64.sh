#!/usr/bin/env bash
# 一键构建 Windows x64（Git Bash 版本；Windows 下推荐 scripts/build-win64.ps1）。
# 用法：
#   scripts/build-win64.sh                      # 默认 Release（Build/Release/Windows + zip）
#   BUILD_CONFIG=Development scripts/build-win64.sh
#   BUILD_CONFIG=All scripts/build-win64.sh     # 先 Release 后 Development
# 可通过环境变量 UNITY_PATH 指定 Unity 编辑器：
#   UNITY_PATH="/c/Program Files/Unity/Hub/Editor/2022.3.22f1/Editor/Unity.exe" scripts/build-win64.sh
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY_PATH="${UNITY_PATH:-/e/DevTools/unity/unity_version/ver.2022.3.22f1/Unity 2022.3.22f1/Editor/Unity.exe}"
BUILD_CONFIG="${BUILD_CONFIG:-Release}"

if [ ! -f "$UNITY_PATH" ]; then
    echo "找不到 Unity 编辑器：$UNITY_PATH" >&2
    echo "请通过环境变量 UNITY_PATH 指定 Unity.exe 的路径。" >&2
    exit 1
fi

# Unity 是原生 Windows 程序，传给它 Windows 风格路径，避免 Git Bash 路径转换问题
if command -v cygpath >/dev/null 2>&1; then
    PROJECT_WIN="$(cygpath -w "$PROJECT_ROOT")"
else
    PROJECT_WIN="$PROJECT_ROOT"
fi

mkdir -p "$PROJECT_ROOT/Logs"

case "$BUILD_CONFIG" in
    Release)     CONFIGS=("Release"); METHODS=("BuildWindowsRelease") ;;
    Development) CONFIGS=("Development"); METHODS=("BuildWindowsDevelopment") ;;
    All)         CONFIGS=("Release" "Development"); METHODS=("BuildWindowsRelease" "BuildWindowsDevelopment") ;;
    *) echo "未知 BUILD_CONFIG=$BUILD_CONFIG（可选 Release / Development / All）" >&2; exit 2 ;;
esac

for i in "${!CONFIGS[@]}"; do
    CONFIG="${CONFIGS[$i]}"
    METHOD="${METHODS[$i]}"
    LOG_WIN="$PROJECT_WIN\\Logs\\build_${CONFIG,,}.log"

    echo "开始构建 Windows x64 - $CONFIG ($METHOD) ..."
    echo "  项目：$PROJECT_WIN"
    echo "  Unity：$UNITY_PATH"
    echo "  日志：$LOG_WIN"

    set +e
    "$UNITY_PATH" -batchmode -nographics -quit \
        -projectPath "$PROJECT_WIN" \
        -executeMethod "BuildScript.$METHOD" \
        -logFile "$LOG_WIN"
    EXIT_CODE=$?
    set -e

    if [ "$EXIT_CODE" -ne 0 ]; then
        echo "构建失败（exit=$EXIT_CODE），请查看日志：$LOG_WIN" >&2
        grep -nE "\[BuildScript\]|error CS[0-9]+|Build Finished" "$PROJECT_ROOT/Logs/build_${CONFIG,,}.log" | tail -20 >&2 || true
        exit "$EXIT_CODE"
    fi
    echo "构建成功：$CONFIG"
done

echo "产物："
ls -lh "$PROJECT_ROOT/Build/Release" 2>/dev/null || true
ls -lh "$PROJECT_ROOT/Build/Development" 2>/dev/null || true
ls -lh "$PROJECT_ROOT/Build/Release/Windows/UndeadSurvivor.exe" "$PROJECT_ROOT/Build/Development/Windows/UndeadSurvivor.exe" 2>/dev/null || true
