using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Node = MineResearchLayout.Node;

/// <summary>研究树画布。图坐标采用游戏中的卡片中心和向上的 Y 轴。</summary>
public sealed partial class MineResearchEditorWindow
{
    #region 视角与坐标
    private static readonly Color Background = new Color32(27, 32, 45, 255);
    private static readonly Color Mint = new Color32(92, 218, 175, 255);
    private static readonly Color Gold = new Color32(255, 193, 72, 255);
    private static readonly Color Blue = new Color32(104, 143, 191, 255);
    private static readonly Vector2 Size = new(MineResearchPath.Width, MineResearchPath.Height);
    [SerializeField] private Vector2 pan;
    [SerializeField] private float zoom = 1;
    private Rect canvas;
    private GUIStyle titleStyle, detailStyle;
    private readonly List<(int from, int to, bool branch, Vector2[] points)> paths = new();

    /// <summary>将研究坐标换算到当前画布局部坐标。</summary>
    private Vector2 ScreenPoint(Vector2 p) => canvas.size * 0.5f + pan + new Vector2(p.x, -p.y) * zoom;

    /// <summary>卡片预览和鼠标命中使用与游戏等比例的矩形。</summary>
    private Rect Card(Node node) => new(ScreenPoint(node.point) - Size * (zoom * 0.5f), Size * zoom);

    /// <summary>拖线热区在卡片右侧，低倍率下保持可点击的最小尺寸。</summary>
    private Rect Port(Rect card)
    {
        float size = Mathf.Clamp(22 * zoom, 11, 30);
        return new Rect(card.xMax - size - 3 * zoom, card.center.y - size / 2, size, size);
    }

    /// <summary>标准倍率定位，适合从全图或节点详情跳转。</summary>
    private void CenterOn(Node node)
    {
        selected = node.Id;
        zoom = 1;
        pan = new Vector2(-node.point.x, node.point.y);
        scroll = Vector2.zero;
        Repaint();
    }

    /// <summary>按全部节点外框适配当前画布。</summary>
    private void Fit()
    {
        Vector2 min = draft[0].point, max = min;
        foreach (var node in draft)
        {
            min = Vector2.Min(min, node.point);
            max = Vector2.Max(max, node.point);
        }
        var extent = max - min + Size;
        zoom = Mathf.Min(1.25f, (canvas.width - 40) / extent.x, (canvas.height - 40) / extent.y);
        pan = new Vector2(-min.x - max.x, min.y + max.y) * (0.5f * zoom);
        Repaint();
    }

    /// <summary>以光标或画布中心为缩放锚点，避免目标在滚轮缩放时偏移。</summary>
    private void ScaleAt(float scale, Vector2 mouse)
    {
        var anchor = mouse - canvas.size * 0.5f;
        float next = Mathf.Clamp(scale, Mathf.Min(zoom, 0.14f), 2f);
        pan = anchor + (pan - anchor) * (next / zoom);
        zoom = next;
        Repaint();
    }
    #endregion

    #region 绘图
    /// <summary>只在配置变化时计算游戏使用的正交线路，缩放和平移复用同一组顶点。</summary>
    private void RebuildPaths()
    {
        paths.Clear();
        var centers = draft.ConvertAll(n => (Vector2)n.point);
        foreach (var node in draft)
        {
            if (index.TryGetValue(node.Previous, out var prev))
                paths.Add((prev.Id, node.Id, false, MineResearchPath.Build(prev.point, node.point, centers)));
            if (index.TryGetValue(node.parentId, out var parent))
                paths.Add((parent.Id, node.Id, true, MineResearchPath.Build(parent.point, node.point, centers)));
        }
    }

    /// <summary>裁剪到独立画布。先画网格、线路和箭头，再画卡片，最后画正在拖动的节点。</summary>
    private void DrawCanvas(int id)
    {
        GUI.BeginGroup(canvas);
        var area = new Rect(Vector2.zero, canvas.size);
        var e = Event.current;
        var mouse = e.mousePosition;
        Node hit = Card(index[selected]).Contains(mouse) ? index[selected] : draft.Find(n => Card(n).Contains(mouse));
        if (area.Contains(mouse) || gesture != Gesture.None) Pointer(e, hit, id);
        if (e.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(area, Background);
            float step = 48 * zoom;
            while (step < 24) step *= 2;
            var origin = ScreenPoint(Vector2.zero);
            var grid = new Color(1, 1, 1, 0.045f);
            for (float x = origin.x % step; x < area.width; x += step)
                EditorGUI.DrawRect(new Rect(x, 0, 1, area.height), grid);
            for (float y = origin.y % step; y < area.height; y += step)
                EditorGUI.DrawRect(new Rect(0, y, area.width, 1), grid);
            Handles.BeginGUI();
            foreach (var path in paths)
            {
                bool active = path.from == selected || path.to == selected;
                DrawLine(path.points, path.branch ? Mint : Blue, active);
            }
            if (gesture == Gesture.Link)
            {
                Handles.color = Gold;
                Handles.DrawAAPolyLine(3, Port(Card(index[selected])).center, mouse);
            }
            Handles.color = Color.white;
            Handles.EndGUI();
            foreach (var node in draft)
                if (node.Id != selected && area.Overlaps(Card(node))) DrawCard(node, hit == node);
            DrawCard(index[selected], hit == index[selected]);
            if (hit != null)
                EditorGUIUtility.AddCursorRect(Card(hit), Port(Card(hit)).Contains(mouse) ? MouseCursor.Link : MouseCursor.MoveArrow);
        }
        GUI.EndGroup();
    }

    /// <summary>末段箭头指向待解锁的卡片，高亮选中节点的进出线。</summary>
    private void DrawLine(Vector2[] points, Color color, bool active)
    {
        if (points.Length < 2) return;
        if (!active) color.a = 0.62f;
        Handles.color = color;
        Vector2 a = ScreenPoint(points[0]), b = a;
        for (int i = 1; i < points.Length; ++i)
        {
            a = b;
            b = ScreenPoint(points[i]);
            Handles.DrawAAPolyLine(active ? 4 : 2, a, b);
        }
        Vector2 d = (b - a).normalized * Mathf.Clamp(7 * zoom, 3, 10);
        Vector2 side = new Vector2(-d.y, d.x) * 0.64f;
        Handles.DrawAAConvexPolygon(b, b - d + side, b - d - side);
    }

    /// <summary>复用矿场像素图标。远看保留等级，放大后显示完整名称和编号。</summary>
    private void DrawCard(Node node, bool hover)
    {
        var rect = Card(node);
        Color edge = node.Id == problem ? new Color(1, 0.34f, 0.32f) :
            hover && gesture == Gesture.Link ? Mint : node.Id == selected ? Gold : node.IsStart ? Mint : hover ? Color.white : Blue;
        EditorGUI.DrawRect(rect, edge);
        if (zoom < 0.17f) return;
        float inset = node.Id == selected || node.IsStart || node.Id == problem ? 2 : 1;
        var body = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2, rect.height - inset * 2);
        EditorGUI.DrawRect(body, node.IsStart ? new Color32(29, 70, 69, 255) :
            node.Id == selected ? new Color32(78, 63, 47, 255) : new Color32(44, 54, 75, 255));
        var port = Port(rect);
        titleStyle ??= new GUIStyle(EditorStyles.whiteBoldLabel) { alignment = TextAnchor.MiddleLeft };
        detailStyle ??= new GUIStyle(EditorStyles.whiteMiniLabel) { alignment = TextAnchor.MiddleLeft };
        float left = rect.x + 6 * zoom;
        if (zoom >= 0.45f)
        {
            var sprite = pixels.Icon(MineHud.TalentIcons[(int)node.talent]);
            var uv = sprite.rect;
            var tex = sprite.texture;
            GUI.DrawTextureWithTexCoords(new Rect(left, rect.center.y - 14 * zoom, 28 * zoom, 28 * zoom), tex,
                new Rect(uv.x / tex.width, uv.y / tex.height, uv.width / tex.width, uv.height / tex.height));
            left += 34 * zoom;
        }
        titleStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(13 * zoom), 9, 22);
        float h = zoom >= 0.72f ? rect.height * 0.62f : rect.height;
        string title = zoom >= 0.72f ? Label(node) : zoom >= 0.55f ? $"{names[node.talent]}{node.level}" :
            zoom >= 0.31f ? $"{names[node.talent].Substring(0, 2)}{node.level}" : node.level.ToString();
        GUI.Label(new Rect(left, rect.y, port.x - left, h), title, titleStyle);
        if (zoom >= 0.72f)
        {
            detailStyle.normal.textColor = node.IsStart ? Mint : new Color32(173, 192, 218, 255);
            detailStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(11 * zoom), 9, 18);
            GUI.Label(new Rect(left, rect.y + h - 4 * zoom, port.x - left, rect.height - h),
                node.IsStart ? $"入口    #{node.Id}" : $"#{node.Id}", detailStyle);
        }
        EditorGUI.DrawRect(port, hover ? Gold : Mint);
        Vector2 p = port.center;
        float r = port.width * 0.27f;
        EditorGUI.DrawRect(new Rect(p.x - r, p.y - 1, 2 * r, 2), Background);
        EditorGUI.DrawRect(new Rect(p.x - 1, p.y - r, 2, 2 * r), Background);
    }
    #endregion

    #region 鼠标与快捷键
    private enum Gesture { None, Pan, Move, Link }
    [System.NonSerialized] private Gesture gesture;
    private Vector2 dragStart;
    [System.NonSerialized] private List<Node> beforeDrag;
    private readonly HashSet<int> moving = new();

    /// <summary>拖卡片调整位置，拖加号改线，空白或中键平移。失焦或取消都不提交未完成动作。</summary>
    private void Pointer(Event e, Node hit, int id)
    {
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseMove:
                Repaint();
                return;
            case EventType.ScrollWheel when gesture == Gesture.None:
                ScaleAt(zoom * Mathf.Pow(1.09f, -e.delta.y), e.mousePosition);
                break;
            case EventType.MouseDown when gesture == Gesture.None && e.button is 0 or 2:
                GUI.FocusControl(null);
                GUIUtility.hotControl = id;
                dragStart = e.mousePosition;
                if (hit == null || e.button == 2) gesture = Gesture.Pan;
                else
                {
                    selected = hit.Id;
                    scroll = Vector2.zero;
                    if (Port(Card(hit)).Contains(e.mousePosition)) gesture = Gesture.Link;
                    else StartMove(hit, e.shift);
                }
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                if (gesture == Gesture.Pan) pan += e.delta;
                if (gesture == Gesture.Move) Move(e.mousePosition - dragStart);
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                if (gesture == Gesture.Link && hit != null && hit.Id != selected && new Rect(Vector2.zero, canvas.size).Contains(e.mousePosition))
                    Link(hit, selected);
                if (gesture == Gesture.Move && beforeDrag.Any(n => index[n.Id].point != n.point))
                {
                    undo.Push(beforeDrag);
                    redo.Clear();
                    Changed();
                }
                beforeDrag = null;
                gesture = Gesture.None;
                break;
            default:
                return;
        }
        e.Use();
        Repaint();
    }

    /// <summary>按住 Shift 时收集所有后继，包含跨项解锁节点。集合去重也能安全处理草稿中的环。</summary>
    private void StartMove(Node node, bool branch)
    {
        gesture = Gesture.Move;
        beforeDrag = Copy(draft);
        moving.Clear();
        moving.Add(node.Id);
        if (!branch) return;
        int count;
        do
        {
            count = moving.Count;
            foreach (var child in draft)
                if (moving.Contains(child.Previous) || moving.Contains(child.parentId)) moving.Add(child.Id);
        } while (moving.Count > count);
    }

    /// <summary>对整组使用同一位移，只吸附移动的轴，保持分支相对位置。</summary>
    private void Move(Vector2 delta)
    {
        var start = beforeDrag.Find(n => n.Id == selected).point;
        var offset = Vector2Int.RoundToInt(new Vector2(delta.x, -delta.y) / zoom);
        if (snap)
        {
            if (offset.x != 0) offset.x = Mathf.RoundToInt((start.x + offset.x) / 12f) * 12 - start.x;
            if (offset.y != 0) offset.y = Mathf.RoundToInt((start.y + offset.y) / 12f) * 12 - start.y;
        }
        foreach (var node in beforeDrag)
            if (moving.Contains(node.Id)) index[node.Id].point = node.point + offset;
        Changed();
    }

    /// <summary>取消尚未完成的拖动，不污染撤销历史。</summary>
    private void OnLostFocus()
    {
        if (gesture == Gesture.None) return;
        gesture = Gesture.None;
        GUIUtility.hotControl = 0;
        if (beforeDrag != null) draft = beforeDrag;
        beforeDrag = null;
        Changed();
    }

    /// <summary>文本框优先处理自身编辑。其余操作只针对本窗口草稿。</summary>
    private void Shortcuts(Event e)
    {
        if (e.type != EventType.KeyDown) return;
        bool ctrl = e.control || e.command;
        if (e.keyCode == KeyCode.Escape) OnLostFocus();
        else if (gesture != Gesture.None) return;
        else if (ctrl && e.keyCode == KeyCode.S) SaveChanges();
        else if (EditorGUIUtility.editingTextField) return;
        else if (ctrl && e.keyCode == KeyCode.Z) History(e.shift);
        else if (ctrl && e.keyCode == KeyCode.Y) History(true);
        else if (e.keyCode == KeyCode.Delete) Link(index[selected], 0);
        else if (e.keyCode == KeyCode.F) CenterOn(index[selected]);
        else if (e.keyCode == KeyCode.A && !ctrl) Fit();
        else return;
        e.Use();
    }
    #endregion
}
