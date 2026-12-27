using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 一键构建与发布脚本（类比前端项目的 build + 打包 dist）。
///
/// 菜单入口（Tools/Build/...）：
/// - Windows x64 - Release（正式版：Build/Release/Windows + zip）
/// - Windows x64 - Development（开发版：Build/Development/Windows）
/// - 应用推荐构建设置（应用名/公司名/版本/图标/窗口模式(Windowed 可缩放)/分辨率/后端/剥离级别）
/// - 打开产物目录
///
/// 命令行入口（Unity 路径按本机调整）：
///   Unity.exe -batchmode -nographics -quit -projectPath &lt;项目目录&gt; -executeMethod BuildScript.BuildWindowsRelease -logFile &lt;日志&gt;
///   Unity.exe -batchmode -nographics -quit -projectPath &lt;项目目录&gt; -executeMethod BuildScript.BuildWindowsDevelopment -logFile &lt;日志&gt;
///
/// 约定：
/// - 场景列表读取 Build Settings 中已启用的场景；要求 MainMenu 在首位（启动场景）、Game 存在且启用；
/// - 构建前自动检查配置/场景/平台支持，并把推荐设置对齐（幂等）；
/// - 每次构建先清空该配置的输出目录，避免旧文件混入；
/// - Release 成功后生成 zip（zip 顶层目录 UndeadSurvivor/，排除 *_DoNotShip 调试目录）；
/// - 任意失败（含配置检查）都会输出明确错误，并以非 0 退出码结束（菜单模式弹出提示后抛 BuildFailedException）。
/// - Build/ 已被 .gitignore 忽略，构建产物不进入版本库。
/// </summary>
public static class BuildScript
{
    private const string BuildRootFolder = "Build";
    private const string ExecutableName = "UndeadSurvivor.exe";
    private const string ZipRootFolderName = "UndeadSurvivor";
    private const string AppName = "UndeadSurvivor";
    private const string CompanyName = "UndeadSurvivor";
    private const string DefaultVersion = "1.0";
    private const string AppIconAssetPath = "Assets/Art/UI/AppIcon.png";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    // 窗口模式默认尺寸（16:9，与 UI 设计分辨率同比例）：启动为带标题栏的普通可缩放窗口（1600×900），
    // 可拖动边框自由缩放、点击最大化/还原；F11 或 Alt+Enter 可切无边框全屏。
    // 注：实测 Unity 2022.3 在 Windows 下把 FullScreenMode.MaximizedWindow 当作 FullScreenWindow（无边框全屏）处理，
    // 没有标题栏与最大化按钮，因此默认模式使用 Windowed + Resizable Window。
    private const int DefaultScreenWidth = 1600;
    private const int DefaultScreenHeight = 900;

    private enum BuildConfiguration
    {
        Development,
        Release
    }

    // ------------------------------------------------------------------
    // 菜单与公开构建入口
    // ------------------------------------------------------------------

    /// <summary>菜单：把项目对齐到推荐的发布设置（名称、图标、窗口模式/可缩放、分辨率、后端、剥离级别）。</summary>
    [MenuItem("Tools/Build/应用推荐构建设置（名称/图标/分辨率/后端）", false, 1)]
    public static void ApplyRecommendedSettings()
    {
        bool changed = false;

        if (PlayerSettings.productName != AppName)
        {
            PlayerSettings.productName = AppName;
            changed = true;
            Debug.Log($"[BuildScript] 设置 Product Name = {AppName}");
        }

        if (PlayerSettings.companyName != CompanyName)
        {
            PlayerSettings.companyName = CompanyName;
            changed = true;
            Debug.Log($"[BuildScript] 设置 Company Name = {CompanyName}");
        }

        if (string.IsNullOrEmpty(PlayerSettings.bundleVersion))
        {
            PlayerSettings.bundleVersion = DefaultVersion;
            changed = true;
            Debug.Log($"[BuildScript] 设置 Version = {DefaultVersion}");
        }

        if (PlayerSettings.defaultScreenWidth != DefaultScreenWidth)
        {
            PlayerSettings.defaultScreenWidth = DefaultScreenWidth;
            changed = true;
            Debug.Log($"[BuildScript] 设置默认宽度 = {DefaultScreenWidth}");
        }

        if (PlayerSettings.defaultScreenHeight != DefaultScreenHeight)
        {
            PlayerSettings.defaultScreenHeight = DefaultScreenHeight;
            changed = true;
            Debug.Log($"[BuildScript] 设置默认高度 = {DefaultScreenHeight}");
        }

        // 默认「可缩放窗口」（1600×900，带标题栏，可拖动边框缩放/点击最大化/还原，F11 切无边框全屏）；
        // 不再用不可缩放的固定全屏窗口，UI 由 CanvasScaler(Expand) 自动跟随窗口尺寸变化。
        if (PlayerSettings.fullScreenMode != FullScreenMode.Windowed)
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            changed = true;
            Debug.Log("[BuildScript] 设置默认窗口模式 = Windowed（1600×900 可缩放窗口，F11 切全屏）");
        }

        if (!PlayerSettings.resizableWindow)
        {
            PlayerSettings.resizableWindow = true;
            changed = true;
            Debug.Log("[BuildScript] 开启 Resizable Window（允许拖动缩放与最大化）");
        }

        if (!PlayerSettings.allowFullscreenSwitch)
        {
            PlayerSettings.allowFullscreenSwitch = true;
            changed = true;
            Debug.Log("[BuildScript] 开启 Allow Fullscreen Switch（Alt+Enter 切换）");
        }

        if (!PlayerSettings.runInBackground)
        {
            PlayerSettings.runInBackground = true;
            changed = true;
            Debug.Log("[BuildScript] 开启 Run In Background");
        }

        // 脚本后端：当前 Unity 安装仅带 Mono 变体（PlaybackEngines/windowsstandalonesupport/Variations 下只有 mono），
        // 因此显式固定 Mono；托管剥离关闭，避免对序列化/枚举等反射路径产生误删风险。
        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            changed = true;
            Debug.Log("[BuildScript] 设置 Scripting Backend = Mono2x");
        }

        if (PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone) != ManagedStrippingLevel.Disabled)
        {
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);
            changed = true;
            Debug.Log("[BuildScript] 设置 Managed Stripping Level = Disabled");
        }

        // 应用图标：AppIcon.png 统一导入为 Default/Point/无压缩/无 Mipmap，并写入 Standalone 各尺寸槽位
        EnsureAppIconImportSettings();
        if (ApplyAppIcon())
        {
            changed = true;
        }

        if (changed)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[BuildScript] 推荐构建设置已更新并保存。");
        }
    }

    /// <summary>菜单 / CLI：构建 Windows x64 Release（正式版）并生成 zip。</summary>
    [MenuItem("Tools/Build/Windows x64 - Release（正式版：构建 + 压缩 zip）", false, 10)]
    public static void BuildWindowsRelease()
    {
        if (!BuildWindowsInternal(BuildConfiguration.Release, out string outputDirectory))
        {
            return;
        }

        string zipPath = CreateReleaseZip(outputDirectory);
        if (!string.IsNullOrEmpty(zipPath))
        {
            Debug.Log($"[BuildScript] 正式版压缩包：{zipPath}（{FormatSize(new FileInfo(zipPath).Length)}）");
            if (!Application.isBatchMode)
            {
                EditorUtility.RevealInFinder(zipPath);
            }
        }
    }

    /// <summary>菜单 / CLI：构建 Windows x64 Development（开发调试版，不压缩）。</summary>
    [MenuItem("Tools/Build/Windows x64 - Development（开发版：可调试，不压缩）", false, 11)]
    public static void BuildWindowsDevelopment()
    {
        if (!BuildWindowsInternal(BuildConfiguration.Development, out string outputDirectory))
        {
            return;
        }

        if (!Application.isBatchMode)
        {
            EditorUtility.RevealInFinder(Path.Combine(outputDirectory, ExecutableName));
        }
    }

    /// <summary>
    /// 兼容旧入口 / 流水线快捷方式：等同 <see cref="BuildWindowsRelease"/>。
    /// </summary>
    public static void BuildWindows()
    {
        BuildWindowsRelease();
    }

    /// <summary>菜单：在资源管理器中打开 Build/ 目录。</summary>
    [MenuItem("Tools/Build/打开产物目录", false, 30)]
    public static void OpenBuildFolder()
    {
        string directory = Path.Combine(GetProjectRoot(), BuildRootFolder);
        Directory.CreateDirectory(directory);
        EditorUtility.RevealInFinder(directory);
    }

    // ------------------------------------------------------------------
    // 构建核心
    // ------------------------------------------------------------------

    private static bool BuildWindowsInternal(BuildConfiguration configuration, out string outputDirectory)
    {
        string projectRoot = GetProjectRoot();
        outputDirectory = Path.Combine(projectRoot, BuildRootFolder, configuration.ToString(), "Windows");
        string executablePath = Path.Combine(outputDirectory, ExecutableName);

        // 先把推荐设置对齐（幂等），再进行校验，保证 Development / Release 两套配置完全一致
        ApplyRecommendedSettings();

        var errors = new List<string>();
        ValidateConfiguration(errors);
        if (errors.Count > 0)
        {
            Fail($"构建前配置检查未通过（{errors.Count} 项）：\n- " + string.Join("\n- ", errors));
            return false;
        }

        // 每次构建清空当前配置的输出目录，避免上次构建的残留文件混入
        if (Directory.Exists(outputDirectory))
        {
            Directory.Delete(outputDirectory, true);
        }

        Directory.CreateDirectory(outputDirectory);

        BuildOptions buildOptions = configuration == BuildConfiguration.Development
            ? BuildOptions.Development
            : BuildOptions.None;

        string[] scenes = GetEnabledScenes();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = executablePath,
            target = BuildTarget.StandaloneWindows64,
            options = buildOptions
        };

        LogConfiguration(configuration, executablePath, scenes);

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report != null ? report.summary : default;
        if (report == null || summary.result != BuildResult.Succeeded)
        {
            string detail = report != null
                ? $"result={summary.result}, errors={summary.totalErrors}, warnings={summary.totalWarnings}"
                : "BuildPipeline.BuildPlayer 返回 null";
            Fail($"Windows x64 {configuration} 构建失败：{detail}\n请查看日志中的 error / [BuildScript] 信息。");
            return false;
        }

        Debug.Log($"[BuildScript] {configuration} 构建成功：{FormatSize((long)summary.totalSize)}，耗时 {summary.totalTime.TotalSeconds:0.0}s，输出 {summary.outputPath}");
        return true;
    }

    /// <summary>
    /// 构建前检查：场景、应用身份、分辨率/全屏、图标、平台支持、脚本后端。
    /// 所有问题收集进 errors 一次性报告，便于定位。
    /// </summary>
    private static void ValidateConfiguration(List<string> errors)
    {
        // 1. 场景：两个必需场景都启用且文件存在，且 MainMenu 必须是第一个启用场景（启动场景）
        EditorBuildSettingsScene[] allScenes = EditorBuildSettings.scenes ?? Array.Empty<EditorBuildSettingsScene>();
        List<EditorBuildSettingsScene> enabledScenes = allScenes.Where(scene => scene != null && scene.enabled).ToList();
        EditorBuildSettingsScene mainMenu = enabledScenes.FirstOrDefault(scene => scene.path == MainMenuScenePath);
        EditorBuildSettingsScene game = enabledScenes.FirstOrDefault(scene => scene.path == GameScenePath);

        if (mainMenu == null)
        {
            errors.Add($"Build Settings 缺少已启用的场景 {MainMenuScenePath}（主菜单入口）");
        }

        if (game == null)
        {
            errors.Add($"Build Settings 缺少已启用的场景 {GameScenePath}（游戏主场景）");
        }

        if (enabledScenes.Count == 0 || enabledScenes[0].path != MainMenuScenePath)
        {
            errors.Add($"Build Settings 的第一个启用场景必须是 {MainMenuScenePath}（否则启动进入的不是主菜单）");
        }

        foreach (EditorBuildSettingsScene scene in enabledScenes)
        {
            if (!File.Exists(Path.Combine(GetProjectRoot(), scene.path)))
            {
                errors.Add($"Build Settings 中的场景文件不存在：{scene.path}");
            }
        }

        // 2. 应用身份
        if (string.IsNullOrWhiteSpace(PlayerSettings.productName))
        {
            errors.Add("Product Name 为空");
        }

        if (string.IsNullOrWhiteSpace(PlayerSettings.companyName))
        {
            errors.Add("Company Name 为空");
        }

        if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
        {
            errors.Add("Version（bundleVersion）为空");
        }

        // 3. 窗口模式与分辨率：默认最大化窗口 + 可缩放 + 允许全屏切换
        if (PlayerSettings.defaultScreenWidth < 640 || PlayerSettings.defaultScreenHeight < 480)
        {
            errors.Add($"默认分辨率过小：{PlayerSettings.defaultScreenWidth}×{PlayerSettings.defaultScreenHeight}");
        }

        if (PlayerSettings.fullScreenMode != FullScreenMode.Windowed)
        {
            errors.Add($"默认窗口模式应为 Windowed（1600×900 可缩放窗口，带标题栏可最大化；F11/Alt+Enter 切全屏），当前为 {PlayerSettings.fullScreenMode}");
        }

        if (!PlayerSettings.resizableWindow)
        {
            errors.Add("Resizable Window 未开启（窗口无法拖动缩放/最大化）");
        }

        if (!PlayerSettings.allowFullscreenSwitch)
        {
            errors.Add("Allow Fullscreen Switch 未开启（Alt+Enter 无法切换全屏）");
        }

        // 4. 图标
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAssetPath);
        if (icon == null)
        {
            errors.Add($"缺少应用图标资产 {AppIconAssetPath}");
        }
        else
        {
            Texture2D[] icons = PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Application);
            if (icons == null || icons.Length == 0 || icons.Any(texture => texture == null))
            {
                errors.Add("Standalone Application 图标未完整赋值（请执行 Tools/Build/应用推荐构建设置）");
            }
        }

        // 5. 目标平台支持（是否安装了 Windows Build Support）
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
        {
            errors.Add("当前 Unity 未安装 Windows Build Support（StandaloneWindows64）模块");
        }
    }

    private static void LogConfiguration(BuildConfiguration configuration, string executablePath, string[] scenes)
    {
        Debug.Log(
            "[BuildScript] 构建配置：" +
            $"配置={configuration}, 目标=StandaloneWindows64, 后端={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)}, " +
            $"剥离={PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone)}, " +
            $"应用={PlayerSettings.companyName}/{PlayerSettings.productName} v{PlayerSettings.bundleVersion}, " +
            $"默认窗口={PlayerSettings.defaultScreenWidth}×{PlayerSettings.defaultScreenHeight} ({PlayerSettings.fullScreenMode}, resizable={PlayerSettings.resizableWindow}), " +
            $"Development={configuration == BuildConfiguration.Development}");
        Debug.Log($"[BuildScript] 场景顺序（{scenes.Length}）：{string.Join(" → ", scenes)}");
        Debug.Log($"[BuildScript] 输出路径：{executablePath}");
    }

    private static string[] GetEnabledScenes()
    {
        return EditorBuildSettings.scenes
            .Where(scene => scene != null && scene.enabled && !string.IsNullOrEmpty(scene.path))
            .Select(scene => scene.path)
            .ToArray();
    }

    // ------------------------------------------------------------------
    // 图标
    // ------------------------------------------------------------------

    private static void EnsureAppIconImportSettings()
    {
        if (!File.Exists(Path.Combine(GetProjectRoot(), AppIconAssetPath)))
        {
            return;
        }

        if (!(AssetImporter.GetAtPath(AppIconAssetPath) is TextureImporter importer))
        {
            return;
        }

        bool dirty = false;
        if (importer.textureType != TextureImporterType.Default)
        {
            importer.textureType = TextureImporterType.Default;
            dirty = true;
        }

        if (importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            dirty = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            dirty = true;
        }

        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            dirty = true;
        }

        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            dirty = true;
        }

        if (importer.maxTextureSize != 256)
        {
            importer.maxTextureSize = 256;
            dirty = true;
        }

        if (importer.npotScale != TextureImporterNPOTScale.None)
        {
            importer.npotScale = TextureImporterNPOTScale.None;
            dirty = true;
        }

        if (dirty)
        {
            importer.SaveAndReimport();
            Debug.Log($"[BuildScript] 已更新图标导入设置：{AppIconAssetPath}");
        }
    }

    /// <summary>把 AppIcon.png 写入 Standalone 的 Application 图标槽位；返回是否发生变更。</summary>
    private static bool ApplyAppIcon()
    {
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAssetPath);
        if (icon == null)
        {
            Debug.LogWarning($"[BuildScript] 未找到图标 {AppIconAssetPath}，跳过图标设置（构建前检查会报错）。");
            return false;
        }

        int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
        if (sizes == null || sizes.Length == 0)
        {
            Debug.LogWarning("[BuildScript] 无法获取 Standalone 图标尺寸列表，跳过图标设置。");
            return false;
        }

        Texture2D[] current = PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Application);
        bool needUpdate = current == null || current.Length != sizes.Length || current.Any(texture => texture != icon);
        if (!needUpdate)
        {
            return false;
        }

        // Unity 允许用同一张源图填充各尺寸槽位（构建时按槽位尺寸生成对应图标）
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < icons.Length; i++)
        {
            icons[i] = icon;
        }

        PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
        Debug.Log($"[BuildScript] 已设置应用图标 = {AppIconAssetPath}（Standalone Application，{sizes.Length} 个槽位）");
        return true;
    }

    // ------------------------------------------------------------------
    // 压缩
    // ------------------------------------------------------------------

    /// <summary>
    /// 把 Release 可执行目录压缩为 zip：zip 内顶层目录为 UndeadSurvivor/，解压后运行其中的 UndeadSurvivor.exe。
    /// 自动排除名称含 _DoNotShip 的 Unity 调试信息目录（例如 *_BurstDebugInformation_DoNotShip）。
    /// 使用纯托管 ZipArchive 逐条写流，不依赖外部压缩工具。
    /// </summary>
    private static string CreateReleaseZip(string sourceDirectory)
    {
        if (string.IsNullOrEmpty(sourceDirectory) || !Directory.Exists(sourceDirectory))
        {
            Debug.LogWarning("[BuildScript] 没有可压缩的 Release 产物目录。");
            return null;
        }

        string releaseRoot = Path.Combine(GetProjectRoot(), BuildRootFolder, BuildConfiguration.Release.ToString());
        Directory.CreateDirectory(releaseRoot);

        string version = string.IsNullOrEmpty(PlayerSettings.bundleVersion) ? DefaultVersion : PlayerSettings.bundleVersion;
        string zipPath = Path.Combine(releaseRoot, $"{AppName}_Win64_v{version}.zip");
        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        string fullSource = Path.GetFullPath(sourceDirectory);
        int included = 0;
        int skipped = 0;

        using (var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(fullSource, "*", SearchOption.AllDirectories))
            {
                string relativePath = Path.GetRelativePath(fullSource, file).Replace('\\', '/');
                if (relativePath.Contains("_DoNotShip"))
                {
                    skipped++;
                    continue;
                }

                string entryName = $"{ZipRootFolderName}/{relativePath}";
                ZipArchiveEntry entry = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);

                using (FileStream input = File.OpenRead(file))
                using (Stream output = entry.Open())
                {
                    input.CopyTo(output);
                }

                included++;
            }
        }

        Debug.Log($"[BuildScript] 已压缩 Release 产物：{included} 个文件（跳过 {skipped} 个调试信息文件）→ {zipPath}");
        return zipPath;
    }

    // ------------------------------------------------------------------
    // 工具
    // ------------------------------------------------------------------

    private static string GetProjectRoot()
    {
        // Application.dataPath 指向 <项目根>/Assets
        return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double kilobytes = bytes / 1024d;
        if (kilobytes < 1024d)
        {
            return $"{kilobytes:0.0} KB";
        }

        return $"{kilobytes / 1024d:0.0} MB";
    }

    private static void Fail(string message)
    {
        Debug.LogError($"[BuildScript] {message}");

        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("构建失败", message, "确定");
        }

        // 以异常终止当前调用：-executeMethod 批处理会因此返回非 0 退出码，菜单调用也会中止后续步骤
        throw new BuildFailedException(message);
    }
}
