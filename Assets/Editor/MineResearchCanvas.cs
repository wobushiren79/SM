using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Node = MineResearchLayout.Node;

/// <summary>研究树画布。图坐标采用游戏中的圆标中心和向上的 Y 轴。</summary>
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
    private GUIStyle rankStyle, hoverStyle;
    private bool fitPending;
    private readonly List<(int from, int to, bool branch, Vector2[] points)> paths = new();

    /// <summary>将研究坐标换算到当前画布局部坐标。</summary>
    private Vector2 ScreenPoint(Vector2 p) => canvas.size * 0.5f + pan + new Vector2(p.x, -p.y) * zoom;

    /// <summary>计算圆标在当前倍率下的外接矩形。</summary>
    private Rect Card(Node node) => new(ScreenPoint(node.point) - Size * (zoom * 0.5f), Size * zoom);

    /// <summary>右上角拖线端口沿圆周放置，低倍率时避免遮住中心图标。</summary>
    private Rect Port(Rect card)
    {
        float size = zoom < 0.17f ? 0 : Mathf.Min(24 * zoom, Mathf.Clamp(16 * zoom, 9, 28));
        var center = card.center + new Vector2(21, -21) * zoom;
        return new Rect(center - Vector2.one * (size * 0.5f), Vector2.one * size);
    }

    /// <summary>坐标转回游戏的向上 Y 轴，只接收圆标、等级签和右上角加号的点击。</summary>
    private bool Hit(Node node, Vector2 mouse)
    {
        var rect = Card(node);
        var offset = (mouse - rect.center) / zoom;
        return MineResearchPath.Contains(new Vector2(offset.x, -offset.y), limits[(int)node.talent] > MineGame.UnlockLevel)
            || Port(rect).Contains(mouse);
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
        var extent = max - min + Vector2.one * (2 * MineResearchPath.Margin);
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

    /// <summary>裁剪到独立画布。先画网格、线路和箭头，再画圆标，最后画正在拖动的节点。</summary>
    private void DrawCanvas(int id)
    {
        GUI.BeginGroup(canvas);
        var area = new Rect(Vector2.zero, canvas.size);
        var e = Event.current;
        var mouse = e.mousePosition;
        Node hit = Hit(index[selected], mouse) ? index[selected] : draft.Find(n => Hit(n, mouse));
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
            // 最后绘制选中项的连接，防止共用横线覆盖高亮。
            for (int pass = 0; pass < 2; ++pass)
            foreach (var path in paths)
            {
                bool active = path.from == selected || path.to == selected;
                if (active == (pass == 1)) DrawLine(path.points, path.branch ? Mint : Blue, active);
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
            {
                var port = Port(Card(hit));
                bool link = port.Contains(mouse);
                EditorGUIUtility.AddCursorRect(link ? port : Card(hit), link ? MouseCursor.Link : MouseCursor.MoveArrow);
                if (gesture == Gesture.None) DrawHint(hit, area);
            }
        }
        GUI.EndGroup();
    }

    /// <summary>末段箭头指向待解锁的圆标，高亮选中节点的进出线。</summary>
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
        Vector2 d = (b - a).normalized;
        if (d.y < 0) b -= d * (MineResearchPath.RankOverhang + 2) * zoom;
        d *= Mathf.Clamp(6 * zoom, 2, 10);
        Vector2 side = new Vector2(-d.y, d.x) * 0.64f;
        Handles.DrawAAConvexPolygon(b, b - d + side, b - d - side);
    }

    /// <summary>按短边的一半圆角绘制圆标和数字签，不生成编辑器临时纹理。</summary>
    private static void Round(Rect rect, Color tint) =>
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, tint, 0, rect.height * 0.5f);

    /// <summary>编辑器与游戏共用圆标、等级签尺寸和图标选择。右上加号在悬停或选中时出现。</summary>
    private void DrawCard(Node node, bool hover)
    {
        var rect = Card(node);
        Color edge = node.Id == problem ? new Color(1, 0.34f, 0.32f) :
            hover && gesture == Gesture.Link ? Mint : node.Id == selected ? Gold : node.IsStart ? Mint : hover ? Color.white : Blue;
        Round(rect, edge);
        if (zoom < 0.17f) return;
        float inset = Mathf.Max(1f, 3 * zoom);
        var body = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2, rect.height - inset * 2);
        Round(body, node.IsStart ? new Color32(27, 84, 84, 255) :
            node.Id == selected ? new Color32(83, 61, 49, 255) : new Color32(45, 63, 87, 255));
        bool rank = limits[(int)node.talent] > MineGame.UnlockLevel;
        var sprite = MineHud.ResearchIcon(pixels, node.talent, node.level);
        var uv = sprite.rect;
        var tex = sprite.texture;
        var glyph = new Rect(rect.center.x - 16 * zoom, rect.center.y - (rank ? 18 : 16) * zoom, 32 * zoom, 32 * zoom);
        GUI.DrawTextureWithTexCoords(glyph, tex,
            new Rect(uv.x / tex.width, uv.y / tex.height, uv.width / tex.width, uv.height / tex.height));
        if (rank && zoom >= 0.3f)
        {
            float w = Mathf.Max(14, MineResearchPath.RankWidth * zoom);
            float h = Mathf.Max(10, MineResearchPath.RankHeight * zoom);
            var chip = new Rect(rect.center.x - w / 2, rect.yMax + MineResearchPath.RankOverhang * zoom - h, w, h);
            Round(new Rect(chip.x - 1, chip.y - 1, w + 2, h + 2), Background);
            Round(chip, edge);
            rankStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset() };
            rankStyle.normal.textColor = Background;
            rankStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(12 * zoom), 8, 22);
            GUI.Label(chip, node.level.ToString(), rankStyle);
        }
        if (!hover && node.Id != selected) return;
        var port = Port(rect);
        Round(port, hover ? Gold : Mint);
        Vector2 p = port.center;
        float r = port.width * 0.27f;
        EditorGUI.DrawRect(new Rect(p.x - r, p.y - 1, 2 * r, 2), Background);
        EditorGUI.DrawRect(new Rect(p.x - 1, p.y - r, 2, 2 * r), Background);
    }

    /// <summary>只在悬停时显示名称和编号，将提示限制在画布内并避开拖线端口。</summary>
    private void DrawHint(Node node, Rect area)
    {
        var rect = Card(node);
        hoverStyle ??= new GUIStyle(EditorStyles.whiteBoldLabel) { alignment = TextAnchor.MiddleCenter };
        var label = new GUIContent($"{Label(node)}   #{node.Id}");
        float width = hoverStyle.CalcSize(label).x + 20;
        float y = rect.yMin > 38 ? rect.yMin - 35 : rect.yMax + 10;
        var hint = new Rect(Mathf.Clamp(rect.center.x - width / 2, 4, area.width - width - 4), y, width, 24);
        EditorGUI.DrawRect(hint, new Color32(10, 17, 31, 245));
        GUI.Label(hint, label, hoverStyle);
    }
    #endregion

    #region 鼠标与快捷键
    private enum Gesture { None, Pan, Move, Link }
    [System.NonSerialized] private Gesture gesture;
    private Vector2 dragStart;
    [System.NonSerialized] private List<Node> beforeDrag;
    private readonly HashSet<int> moving = new();

    /// <summary>拖圆标调整位置，拖加号改线，空白或中键平移。失焦或取消都不提交未完成动作。</summary>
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
