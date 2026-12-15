using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>屏幕矿工的 Windows x64 打包窗口，构建仅由用户点击按钮发起。</summary>
public sealed class MineBuildWindow : EditorWindow
{
    #region 窗口
    private const BuildTarget Target = BuildTarget.StandaloneWindows64;
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ExeName = "ScreenMiner.exe";
    private static readonly string[] Tables = { "MineStepInfo", "Language_UIText_cn", "Language_UIText_en", "UIText" };
    private static readonly string[] ProtectedFolders = { "Assets", "Packages", "ProjectSettings", "Library", "Temp", "UserSettings", ".git" };
    [SerializeField] private bool development = true;
    [SerializeField] private bool createZip;
    [SerializeField] private string result, lastExe;
    [SerializeField] private MessageType severity;
    private Vector2 scroll;

    /// <summary>从当前工程推导默认输出位置，各工程分别记住手动选择的目录。</summary>
    private static string OutputKey => $"ScreenMiner.WindowsOutput.{Application.dataPath}";
    /// <summary>项目根目录。</summary>
    private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
    /// <summary>选定的输出父目录，每次构建在其下新建独立子目录。</summary>
    private static string OutputRoot => EditorPrefs.GetString(OutputKey, Path.Combine(ProjectRoot, "Builds"));

    /// <summary>打开窗口，不自动启动构建。</summary>
    [MenuItem("游戏/屏幕矿工/打包 Windows x64", false, 1)]
    public static void Open()
    {
        var window = GetWindow<MineBuildWindow>("屏幕矿工打包");
        window.minSize = new Vector2(500, 390);
        window.Show();
    }

    /// <summary>显示版本、构建类型、目录、配置检查和最近一次产物。</summary>
    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("ScreenMiner    /    Windows x64", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"游戏版本 {PlayerSettings.bundleVersion}     ·     Unity {Application.unityVersion}");
        EditorGUILayout.Space(6);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("启动场景", ScenePath);
            development = GUILayout.Toolbar(development ? 0 : 1, new[] { "开发包", "正式包" }, GUILayout.Height(26)) == 0;
            EditorGUILayout.HelpBox(development
                ? "启用 Development Build，显示 FPS、CPU、GPU 和内存，矿车菜单提供 GM 测试工具。"
                : "关闭 Development Build，不包含 GM 测试工具，游戏不主动开启性能浮层。", MessageType.Info);
        }
        EditorGUILayout.Space(6);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("输出目录", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(OutputRoot, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("选择目录…"))
                {
                    string path = EditorUtility.OpenFolderPanel("选择打包输出目录", OutputRoot, "");
                    if (!string.IsNullOrEmpty(path))
                    {
                        EditorPrefs.SetString(OutputKey, path);
                        result = null;
                    }
                }
                if (GUILayout.Button("恢复默认目录"))
                {
                    EditorPrefs.DeleteKey(OutputKey);
                    result = null;
                }
                using (new EditorGUI.DisabledScope(!Directory.Exists(OutputRoot)))
                    if (GUILayout.Button("定位目录")) EditorUtility.RevealInFinder(OutputRoot);
            }
            EditorGUILayout.LabelField("每次新建带时间戳的文件夹，保留已有版本。", EditorStyles.miniLabel);
            createZip = EditorGUILayout.ToggleLeft("同时生成便于分发的 ZIP 压缩包", createZip);
        }
        EditorGUILayout.Space(8);
        bool build;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("检查配置", GUILayout.Height(32)))
                severity = CheckConfiguration(out result) ? MessageType.Info : MessageType.Error;
            using (new EditorGUI.DisabledScope(BuildPipeline.isBuildingPlayer || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode))
                build = GUILayout.Button(development ? "打包开发版" : "打包正式版", GUILayout.Height(32));
        }
        if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, severity);
        if (!string.IsNullOrEmpty(lastExe) && File.Exists(lastExe))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("定位上次生成的程序")) EditorUtility.RevealInFinder(lastExe);
                string zip = $"{Path.GetDirectoryName(lastExe)}.zip";
                if (File.Exists(zip) && GUILayout.Button("定位 ZIP")) EditorUtility.RevealInFinder(zip);
            }
        }
        EditorGUILayout.EndScrollView();
        if (build) Build();
    }
    #endregion

    #region 只读检查
    /// <summary>只读检查编辑器状态、场景、数据、桌面参数及路径，不保存场景或创建目录。</summary>
    public static bool CheckConfiguration(out string message)
    {
        var errors = new List<string>();
        if (EditorApplication.isPlayingOrWillChangePlaymode) errors.Add("请退出运行模式。");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
            errors.Add("请等待脚本编译、资源导入或其他构建结束。");
        if (EditorUtility.scriptCompilationFailed) errors.Add("请先修复控制台中的脚本编译错误。");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, Target))
            errors.Add("请在 Unity Hub 中为当前编辑器安装 Windows Build Support。");
        else if (EditorUserBuildSettings.activeBuildTarget != Target)
            errors.Add("请在 File → Build Profiles 中切换到 Windows x64。");
        if (PlayerSettings.fullScreenMode != FullScreenMode.Windowed || !PlayerSettings.runInBackground ||
            !PlayerSettings.forceSingleInstance)
            errors.Add("请在 Player Settings 选择 Windowed，并启用 Run In Background 和 Force Single Instance。");
        var graphics = PlayerSettings.GetGraphicsAPIs(Target);
        if (PlayerSettings.GetUseDefaultGraphicsAPIs(Target) || graphics.Length == 0 ||
            graphics[0] != GraphicsDeviceType.Direct3D11 || PlayerSettings.useFlipModelSwapchain)
            errors.Add("桌面透明模式需要关闭 Auto Graphics API 和 Flip Model，并将 Direct3D11 设为首选。");

        CheckScene(errors);
        foreach (string name in Tables)
        {
            var table = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/JsonText/{name}.txt");
            if (!table || string.IsNullOrWhiteSpace(table.text)) errors.Add($"缺少有效的 {name}.txt，请检查配置表导出。");
        }
        try
        {
            string root = Path.GetFullPath(OutputRoot);
            if (File.Exists(root)) errors.Add("所选输出位置为文件，请重新选择目录。");
            foreach (string folder in ProtectedFolders)
            {
                string blocked = Path.Combine(ProjectRoot, folder);
                if (root.Equals(blocked, StringComparison.OrdinalIgnoreCase) ||
                    root.StartsWith($"{blocked}{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                    errors.Add($"请在 {folder} 以外选择输出目录。");
            }
        }
        catch (Exception error)
        {
            errors.Add($"输出路径无效。{error.Message}");
        }
        message = errors.Count == 0 ? "配置检查通过。未创建文件或修改项目设置。" : string.Join("\n", errors);
        return errors.Count == 0;
    }

    /// <summary>检查磁盘场景的入口和工人依赖，场景已打开时另检查未保存修改与实例绑定。</summary>
    private static void CheckScene(List<string> errors)
    {
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
        {
            errors.Add($"找不到启动场景 {ScenePath}。");
            return;
        }
        string[] dependencies = AssetDatabase.GetDependencies(ScenePath);
        if (!Array.Exists(dependencies, p => p == "Assets/Scripts/Mining/ScreenMine.cs") ||
            !Array.Exists(dependencies, p => p == "Assets/LoadResources/Characters/Worker/Worker.prefab"))
            errors.Add("启动场景缺少 ScreenMine 脚本或 Worker 预制体依赖。");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (scene.isDirty) errors.Add("启动场景有未保存的修改，请先保存。");
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (var entry in root.GetComponentsInChildren<ScreenMine>(true))
        {
            if (!entry.isActiveAndEnabled) continue;
            count++;
            using var serialized = new SerializedObject(entry);
            if (serialized.FindProperty("workerPrefab")?.objectReferenceValue == null ||
                serialized.FindProperty("worldCamera")?.objectReferenceValue == null)
                errors.Add("请在 ScreenMine 上绑定工人预制体和相机。");
        }
        if (count != 1) errors.Add($"启动场景需要一个启用的 ScreenMine，当前有 {count} 个。");
    }
    #endregion

    #region 手动构建
    /// <summary>目录、同名文件或压缩包已存在时依次追加序号，始终保留历史版本。</summary>
    private static string Destination(string root, bool dev, DateTime now)
    {
        string name = $"ScreenMiner-Win64-{(dev ? "Dev" : "Release")}-{now:yyyyMMdd-HHmmss}";
        for (int i = 1; ; i++)
        {
            string path = Path.Combine(root, i == 1 ? name : $"{name}-{i:00}");
            if (!Directory.Exists(path) && !File.Exists(path) && !File.Exists($"{path}.zip") &&
                !Directory.Exists($"{path}.zip")) return path;
        }
    }

    /// <summary>用户点击后重新检查配置，仅为本次 Windows 玩家构建指定场景和开发标志。</summary>
    private void Build()
    {
        severity = MessageType.Error;
        if (!CheckConfiguration(out result)) return;
        try
        {
            string folder = Destination(Path.GetFullPath(OutputRoot), development, DateTime.Now);
            string exe = Path.Combine(folder, ExeName);
            Directory.CreateDirectory(folder);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = Target,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = development ? BuildOptions.Development : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report == null)
            {
                result = "Unity 没有返回构建报告，请查看 Console。";
                return;
            }
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                severity = summary.result == BuildResult.Cancelled ? MessageType.Warning : MessageType.Error;
                result = $"构建未完成（{summary.result}），{summary.totalErrors} 个错误，{summary.totalWarnings} 个警告。请查看 Console。";
                return;
            }
            if (((summary.options & BuildOptions.Development) != 0) != development || !File.Exists(exe) ||
                !Directory.Exists(Path.Combine(folder, "ScreenMiner_Data")))
            {
                result = $"构建标志或输出文件不符合预期，请检查 {folder}。";
                return;
            }
            lastExe = exe;
            severity = summary.totalWarnings > 0 ? MessageType.Warning : MessageType.Info;
            string kind = development ? "开发包" : "正式包";
            result = $"{kind}完成，耗时 {summary.totalTime.TotalSeconds:F1} 秒，{summary.totalWarnings} 个警告。\n{exe}";
            if (createZip)
            {
                try
                {
                    Archive(folder);
                    result = $"{result}\n压缩包已生成于 {folder}.zip";
                }
                catch (Exception error)
                {
                    severity = MessageType.Warning;
                    result = $"{result}\n程序已保留，压缩失败。{error.Message}";
                }
            }
            Debug.Log(result);
        }
        catch (Exception error)
        {
            result = $"打包失败。{error.Message}";
            Debug.LogException(error);
        }
    }

    /// <summary>保留完整的运行目录结构，排除 Unity 标记为不应分发的调试目录。</summary>
    private static void Archive(string folder)
    {
        string partial = $"{folder}.{Guid.NewGuid():N}.tmp";
        EditorUtility.DisplayProgressBar("屏幕矿工", "正在生成 ZIP 压缩包…", 0.9f);
        try
        {
            using (var zip = ZipFile.Open(partial, ZipArchiveMode.Create))
            {
                foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string relative = path.Substring(folder.Length + 1).Replace('\\', '/');
                    if (relative.Contains("_DoNotShip/") || relative.Contains("_BackUpThisFolder_ButDontShipItWithYourGame/")) continue;
                    zip.CreateEntryFromFile(path, relative, System.IO.Compression.CompressionLevel.Fastest);
                }
            }
            File.Move(partial, $"{folder}.zip");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (File.Exists(partial)) File.Delete(partial);
        }
    }
    #endregion
}
