using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Node = MineResearchLayout.Node;

/// <summary>编辑研究节点、前置关系和开局入口，只有显式保存才会更改项目资源。</summary>
public sealed partial class MineResearchEditorWindow : EditorWindow
{
    #region 资源与工作副本
    internal const string AssetPath = "Assets/Resources/MineResearchLayout.asset";
    [SerializeField] private List<Node> draft, saved;
    [SerializeField] private int selected;
    [SerializeField] private string diskVersion;
    [SerializeField] private bool snap = true;
    private readonly Stack<List<Node>> undo = new(), redo = new();
    private readonly Dictionary<int, Node> index = new();
    private readonly Dictionary<int, MineStepInfoBean> rows = new();
    private readonly Dictionary<Talent, string> names = new();
    private int[] limits;
    private MinePixels pixels;
    private string error, loadError, search = "";
    private int problem;
    private Vector2 scroll;

    /// <summary>打开研究图，保留已经打开的窗口和未保存编辑。</summary>
    [MenuItem("游戏/屏幕矿工/研究树编辑器", false, 2)]
    public static void Open() => GetWindow<MineResearchEditorWindow>("研究树编辑器").Show();

    /// <summary>重载脚本后保留工作副本和视角，重新建立价格、标题与图标缓存。</summary>
    private void OnEnable()
    {
        minSize = new Vector2(870, 500);
        wantsMouseMove = true;
        gesture = Gesture.None;
        beforeDrag = null;
        saveChangesMessage = "研究树有未保存的修改。是否保存到项目配置？";
        pixels = new MinePixels();
        ReadProject(draft == null || draft.Count == 0);
    }

    /// <summary>释放编辑器独占的临时像素图集。</summary>
    private void OnDisable() => pixels?.Dispose();

    /// <summary>读取已导出的成长表和中文标题，不初始化或改写游戏的配置缓存。</summary>
    private void ReadProject(bool reload)
    {
        try
        {
            loadError = null;
            var steps = Resources.Load<TextAsset>("JsonText/MineStepInfo");
            var texts = Resources.Load<TextAsset>("JsonText/Language_UIText_cn");
            if (!steps || !texts) throw new InvalidOperationException("请先导出矿场成长表和中文语言表。");
            rows.Clear();
            foreach (var row in JsonUtil.FromJsonByNet<MineStepInfoBean[]>(steps.text)) rows.Add((int)row.id, row);
            var titles = JsonUtil.FromJsonByNet<LanguageBean[]>(texts.text).ToDictionary(t => t.id, t => t.content);
            limits = new int[MineHud.TalentIcons.Length];
            for (int i = 0; i < limits.Length; i++)
            {
                var talent = (Talent)i;
                names[talent] = titles[MineHud.TalentNameId(talent)];
                while (rows.ContainsKey(MineGame.StepId(talent, limits[i] + 1))) ++limits[i];
                if (limits[i] < MineGame.UnlockLevel) throw new InvalidOperationException($"缺少{names[talent]}的成长配置");
            }
            if (reload)
            {
                var asset = AssetDatabase.LoadAssetAtPath<MineResearchLayout>(AssetPath);
                diskVersion = asset ? EditorJsonUtility.ToJson(asset) : "";
                draft = MineResearchLayout.Defaults(limits);
                if (asset)
                {
                    // 表增删等级时保留其余节点的设计，新等级使用默认位置，失效连线交给校验提示。
                    foreach (var node in draft)
                    {
                        var prior = asset.nodes.Find(n => n != null && n.Id == node.Id);
                        if (prior == null) continue;
                        node.point = prior.point;
                        node.parentId = prior.parentId;
                    }
                }
                saved = asset ? Copy(asset.nodes) : new List<Node>();
                undo.Clear();
                redo.Clear();
                selected = (MineResearchLayout.Start(draft) ?? draft[0]).Id;
                CenterOn(draft.Find(n => n.Id == selected));
            }
            Changed();
        }
        catch (Exception e)
        {
            loadError = $"无法打开研究树。{e.Message}";
        }
    }

    /// <summary>创建独立的节点副本，不持有资源或历史记录中的节点引用。</summary>
    private static List<Node> Copy(List<Node> nodes) => nodes.ConvertAll(node => node.Copy());

    /// <summary>重建节点索引、预览路径和校验结果，更新窗口未保存标志。</summary>
    private void Changed()
    {
        index.Clear();
        foreach (var node in draft) index[node.Id] = node;
        if (!index.ContainsKey(selected)) selected = draft[0].Id;
        error = MineResearchLayout.Validate(draft, limits, out problem);
        hasUnsavedChanges = saved.Count != draft.Count || draft.Any(n =>
        {
            var other = saved.Find(s => s.Id == n.Id);
            return other == null || n.parentId != other.parentId || n.point != other.point;
        });
        RebuildPaths();
        Repaint();
    }

    /// <summary>校验通过后一次写入指定资源。关闭窗口、工具栏和快捷键共用该入口。</summary>
    public override void SaveChanges()
    {
        if (!string.IsNullOrEmpty(loadError) || error != null || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("暂时无法保存", loadError ?? error ?? "请先退出运行模式。", "知道了");
            return;
        }
        try
        {
            var asset = AssetDatabase.LoadAssetAtPath<MineResearchLayout>(AssetPath);
            if ((asset ? EditorJsonUtility.ToJson(asset) : "") != diskVersion &&
                !EditorUtility.DisplayDialog("配置已在外部更改", "覆盖最新配置？取消后可用「重新载入」查看磁盘版本。", "覆盖", "取消")) return;
            bool create = !asset;
            if (create && System.IO.File.Exists(AssetPath)) throw new InvalidOperationException($"无法识别现有文件 {AssetPath}");
            if (create) asset = CreateInstance<MineResearchLayout>();
            asset.nodes = Copy(draft);
            if (create) AssetDatabase.CreateAsset(asset, AssetPath);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            if (!AssetDatabase.Contains(asset) || EditorUtility.IsDirty(asset))
                throw new InvalidOperationException("请检查配置文件是否可写。");
            diskVersion = EditorJsonUtility.ToJson(asset);
            saved = Copy(draft);
            base.SaveChanges();
            ShowNotification(new GUIContent("研究树已保存，下一次进入矿场时生效"));
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("保存研究树失败", e.Message, "知道了");
        }
    }
    #endregion

    #region 编辑命令
    /// <summary>一次拖动、排版或改线只记为一个历史步骤，保存后也可以继续撤销。</summary>
    private void Edit(Action edit)
    {
        undo.Push(Copy(draft));
        redo.Clear();
        edit();
        Changed();
    }

    /// <summary>只撤销或重做研究草稿，避免影响场景和其他资源。</summary>
    private void History(bool forward)
    {
        var source = forward ? redo : undo;
        if (source.Count == 0) return;
        (forward ? undo : redo).Push(draft);
        draft = source.Pop();
        GUI.FocusControl(null);
        Changed();
    }

    /// <summary>替换目标节点的跨项前置。同项逐级关系不随改线而丢失。</summary>
    private void Link(Node child, int parentId)
    {
        if (child.parentId == parentId) return;
        if (parentId != 0 && index[parentId].talent == child.talent)
        {
            ShowNotification(new GUIContent("同项已自动逐级连接，请拖到另一项研究"));
            return;
        }
        selected = child.Id;
        Edit(() => child.parentId = parentId);
    }

    /// <summary>将一个二级节点提为入口，把其他起点挂到它之后。</summary>
    private void MakeStart(Node node)
    {
        Edit(() =>
        {
            node.parentId = 0;
            foreach (var other in draft)
                if (other != node && other.IsStart) other.parentId = node.Id;
        });
    }

    /// <summary>按前置深度从左到右排列，每一列尽量沿用原先的上下顺序。</summary>
    private void Arrange()
    {
        var depth = new Dictionary<int, int> { [0] = -1 };
        while (depth.Count <= draft.Count)
        {
            int count = depth.Count;
            foreach (var node in draft)
                if (depth.TryGetValue(node.Previous, out int previous) && depth.TryGetValue(node.parentId, out int parent))
                    depth[node.Id] = Mathf.Max(previous, parent) + 1;
            if (depth.Count == count)
            {
                ShowNotification(new GUIContent("请先修复缺失或循环的连线"));
                return;
            }
        }
        Edit(() =>
        {
            foreach (var column in draft.GroupBy(n => depth[n.Id]))
            {
                int y = (column.Count() - 1) * 42;
                foreach (var node in column.OrderByDescending(n => n.point.y))
                {
                    node.point = new Vector2Int(column.Key * 208, y);
                    y -= 84;
                }
            }
        });
        Fit();
    }
    #endregion

    #region 窗口与节点详情
    /// <summary>绘制工具栏、可拖动的无限画布、详情和底部校验提示。</summary>
    private void OnGUI()
    {
        if (loadError != null)
        {
            EditorGUILayout.HelpBox(loadError, MessageType.Error);
            if (GUILayout.Button("重试")) ReadProject(true);
            return;
        }
        canvas = new Rect(0, 30, position.width - 260, position.height - 57);
        // 在动态详情面板之前分配控制号，切换选中节点时仍能收到同一次拖动的松开事件。
        int canvasId = GUIUtility.GetControlID(FocusType.Passive);
        Shortcuts(Event.current);
        Toolbar();
        GUILayout.BeginArea(new Rect(canvas.xMax + 9, 34, 242, canvas.height - 4));
        scroll = EditorGUILayout.BeginScrollView(scroll);
        Inspector(index[selected]);
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
        DrawCanvas(canvasId);
        var status = new Rect(0, position.height - 27, position.width, 27);
        EditorGUI.DrawRect(status, error == null ? Background : new Color(0.44f, 0.17f, 0.16f));
        var message = error ?? (gesture == Gesture.Link ? "松开到目标卡片，替换它的跨项前置。Esc 取消" :
            $"共 {draft.Count} 个节点   ·   {draft.Count(n => n.IsStart)} 个入口       拖卡片移动   /   Shift 拖整支   /   从 + 拖线   /   滚轮缩放   /   拖空白平移   /   F 定位");
        GUI.Label(new Rect(10, status.y + 3, position.width - 100, 21), message, EditorStyles.whiteLabel);
        if (error != null && index.TryGetValue(problem, out var bad) &&
            GUI.Button(new Rect(position.width - 88, status.y + 3, 80, 21), "定位问题")) CenterOn(bad);
    }

    /// <summary>提供保存、历史、排版、视角控制和操作说明，运行时只允许修改草稿。</summary>
    private void Toolbar()
    {
        GUILayout.BeginArea(new Rect(4, 3, position.width - 8, 24));
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges || error != null || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var tint = GUI.backgroundColor;
                GUI.backgroundColor = Mint;
                if (GUILayout.Button(new GUIContent(hasUnsavedChanges ? "保存配置 *" : "已保存", "Ctrl + S，重新进入矿场生效"),
                    GUILayout.Width(90), GUILayout.Height(23))) SaveChanges();
                GUI.backgroundColor = tint;
            }
            using (new EditorGUI.DisabledScope(undo.Count == 0))
                if (GUILayout.Button("撤销", GUILayout.Width(46), GUILayout.Height(23))) History(false);
            using (new EditorGUI.DisabledScope(redo.Count == 0))
                if (GUILayout.Button("重做", GUILayout.Width(46), GUILayout.Height(23))) History(true);
            if (GUILayout.Button("重新载入", GUILayout.Height(23)) && (!hasUnsavedChanges ||
                EditorUtility.DisplayDialog("重新载入配置", "放弃当前草稿和撤销记录？", "重新载入", "取消"))) ReadProject(true);
            if (GUILayout.Button("恢复默认", GUILayout.Height(23)))
            {
                Edit(() => draft = MineResearchLayout.Defaults(limits));
                Fit();
            }
            GUILayout.Space(8);
            if (GUILayout.Button(new GUIContent("自动排版", "按研究前置从左往右排，可撤销"), GUILayout.Height(23))) Arrange();
            snap = GUILayout.Toggle(snap, "网格吸附", GUILayout.Width(80), GUILayout.Height(23));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("看全图", GUILayout.Height(23))) Fit();
            if (GUILayout.Button("定位选中", GUILayout.Height(23))) CenterOn(index[selected]);
            if (GUILayout.Button($"{zoom:P0}", GUILayout.Width(62), GUILayout.Height(23))) ScaleAt(1, canvas.size / 2);
            GUILayout.Space(6);
            var help = GUILayoutUtility.GetRect(78, 23, GUILayout.ExpandWidth(false));
            if (GUI.Button(help, "操作说明")) UnityEditor.PopupWindow.Show(help, new OperationHelp());
        }
        GUILayout.EndArea();
    }

    /// <summary>从工具栏展开的操作速查表，独立滚动，不读写研究草稿。</summary>
    private sealed class OperationHelp : PopupWindowContent
    {
        private Vector2 scroll;

        /// <summary>固定两列的阅读宽度，小屏幕保留滚动空间。</summary>
        public override Vector2 GetWindowSize() => new(464, 480);

        /// <summary>按编辑任务列出操作和快捷键，点击关闭或按 Esc 返回画布。</summary>
        public override void OnGUI(Rect rect)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("研究树操作说明", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("关闭", EditorStyles.toolbarButton) ||
                    Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    Event.current.Use();
                    editorWindow.Close();
                    return;
                }
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUILayout.VerticalScope(EditorStyles.inspectorDefaultMargins))
            {
                GUILayout.Label("研究顺序", EditorStyles.boldLabel);
                Row("连接或更换前置", "从前置卡片的「+」拖到要解锁的卡片，也可在右侧选择「跨项前置」。");
                Row("Delete", "选中目标卡片后断开绿线。蓝线表示同一研究的上一级，必须逐级解锁。");
                Row("设为唯一入口", "选中二级卡片后点击右侧同名按钮，其他入口会接在它后面。");
                Row("Esc", "取消正在进行的移动或连线。");

                EditorGUILayout.Space(6);
                GUILayout.Label("位置与排版", EditorStyles.boldLabel);
                Row("拖动卡片", "移动单个节点，也可在右侧输入 X、Y 坐标。");
                Row("Shift + 拖动卡片", "一起移动该节点和它的所有后续节点。");
                Row("网格吸附", "勾选后按网格移动，取消勾选可自由微调。");
                Row("自动排版", "按前置顺序从左向右排列，保留连线。");

                EditorGUILayout.Space(6);
                GUILayout.Label("画布与定位", EditorStyles.boldLabel);
                Row("滚轮 / 拖动空白", "滚轮缩放，拖动空白或按住中键拖动平移。");
                Row("F / A", "F 居中选中节点，A 查看全图。点击倍率恢复 100%。");
                Row("右侧搜索框", "输入研究名称或编号，点击结果跳转。");

                EditorGUILayout.Space(6);
                GUILayout.Label("撤销与保存", EditorStyles.boldLabel);
                Row("Ctrl + Z / Ctrl + Y", "撤销或重做，也可用 Ctrl + Shift + Z 重做。");
                Row("恢复默认", "把草稿恢复到初始研究树，可撤销。");
                Row("重新载入", "读取已保存的配置，放弃草稿并清空撤销记录。");
                Row("Ctrl + S", "保存配置，重新进入矿场后生效。若无法保存，点击底部「定位问题」检查连线或间距。");
            }
            EditorGUILayout.EndScrollView();
        }

        /// <summary>左列显示操作，右列按可用宽度自动换行。</summary>
        private static void Row(string action, string description)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(action, GUILayout.Width(124));
                GUILayout.Label(description, EditorStyles.wordWrappedLabel);
            }
        }
    }

    /// <summary>按研究名、级别或编号查找节点。输入坐标、换前置或跳转到相邻卡片。</summary>
    private void Inspector(Node node)
    {
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
        if (search.Length > 0)
        {
            foreach (var result in draft.Where(n => Label(n).Contains(search) || n.Id.ToString().Contains(search)))
                if (GUILayout.Button($"{Label(result)}    #{result.Id}"))
                {
                    search = "";
                    CenterOn(result);
                    break;
                }
            if (GUILayout.Button("清空搜索")) search = "";
        }
        EditorGUILayout.Space(9);
        EditorGUILayout.LabelField($"{Label(node)}    #{node.Id}", EditorStyles.boldLabel);
        long cost = rows[node.Id].cost;
        if (node.talent == Talent.Ore) cost = 1 + (cost - 1) / rows[MineGame.StepId(Talent.Veins, 1)].amount;
        EditorGUILayout.LabelField(node.talent == Talent.Ore ? $"每处消耗 {cost:N0} 金币" : $"研究消耗 {cost:N0} 金币");
        EditorGUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("X", GUILayout.Width(14));
            int x = EditorGUILayout.DelayedIntField(node.point.x);
            GUILayout.Label("Y", GUILayout.Width(14));
            int y = EditorGUILayout.DelayedIntField(node.point.y);
            if (x != node.point.x || y != node.point.y)
                Edit(() => node.point = new Vector2Int(Mathf.Clamp(x, -30000, 30000), Mathf.Clamp(y, -30000, 30000)));
        }
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("解锁条件", EditorStyles.boldLabel);
        if (node.Previous != 0)
        {
            if (GUILayout.Button($"同项必需    {Label(index[node.Previous])}")) CenterOn(index[node.Previous]);
        }
        else if (node.IsStart)
            EditorGUILayout.LabelField(MineResearchLayout.Start(draft) == node ? "开局可见 · 默认居中" : "开局可见");
        EditorGUILayout.LabelField("跨项前置");
        string current = node.parentId == 0 ? "无" : index.TryGetValue(node.parentId, out var parent) ? Label(parent) : "前置已失效";
        if (GUILayout.Button(current, EditorStyles.popup)) ParentMenu(node);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!index.ContainsKey(node.parentId)))
                if (GUILayout.Button("查看前置")) CenterOn(index[node.parentId]);
            using (new EditorGUI.DisabledScope(node.parentId == 0))
                if (GUILayout.Button("断开前置")) Link(node, 0);
        }
        if (node.Previous == 0 && GUILayout.Button("设为唯一入口")) MakeStart(node);
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("后续节点", EditorStyles.boldLabel);
        bool any = false;
        foreach (var child in draft)
        {
            if (child.Previous != node.Id && child.parentId != node.Id) continue;
            any = true;
            if (GUILayout.Button(Label(child))) CenterOn(child);
        }
        if (!any) EditorGUILayout.LabelField("暂无后续");
        EditorGUILayout.Space(12);
        EditorGUILayout.HelpBox("蓝线连接同项的相邻等级，绿线表示跨项前置。两项条件都满足后才能研究。\n\n从卡片的 + 拖到目标卡片可换前置。选中目标后按 Delete 可断开跨项连线。", MessageType.None);
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            EditorGUILayout.HelpBox("请在退出运行模式后保存。", MessageType.Info);
    }

    /// <summary>提供与鼠标拖线等价的分组菜单，方便跨屏连接指定等级。</summary>
    private void ParentMenu(Node node)
    {
        var menu = new GenericMenu();
        menu.AddItem(new GUIContent("无跨项前置"), node.parentId == 0, () => Link(node, 0));
        foreach (var candidate in draft)
            if (candidate.talent != node.talent)
                menu.AddItem(new GUIContent($"{names[candidate.talent]}/{candidate.level} 级"), candidate.Id == node.parentId,
                    () => Link(node, candidate.Id));
        menu.ShowAsContext();
    }

    /// <summary>用统一的中文研究名和等级标识一张卡片。</summary>
    private string Label(Node node) => $"{names[node.talent]} {node.level} 级";
    #endregion
}

/// <summary>通过资源检查器直接打开图形编辑器，避免手动修改序列化行号。</summary>
[CustomEditor(typeof(MineResearchLayout))]
internal sealed class MineResearchLayoutInspector : Editor
{
    #region 入口
    /// <summary>显示节点总数和编辑入口。</summary>
    public override void OnInspectorGUI()
    {
        var layout = (MineResearchLayout)target;
        EditorGUILayout.LabelField("研究节点", layout.nodes.Count.ToString());
        if (GUILayout.Button("打开研究树编辑器")) MineResearchEditorWindow.Open();
    }
    #endregion
}
