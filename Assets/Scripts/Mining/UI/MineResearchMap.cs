using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>研究图的局部输入。只移动图层，悬停弹窗在视口内保持原大小。</summary>
public sealed class MineResearchMap : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    #region 视口
    private const float MinZoom = 0.5f, MaxZoom = 1.5f;
    private readonly List<(Vector2, RectTransform)> nodes = new();
    private RectTransform viewport, graph, popup;
    private MineResearchEffects effects;
    private CanvasGroup popupGroup;
    private MineResearchPress covered;
    private Text zoomLabel;
    private Button minus, plus;
    private float zoom = 1f;
    private int? pointer;
    private Vector2 previous, savedOffset;
    private float savedScale;
    private System.Action<bool> overviewChanged;

    /// <summary>全图中点按只定位，不会消耗金币。</summary>
    internal bool Overview { get; private set; }

    /// <summary>仅在有效的左键拖动期间捕获指针。</summary>
    internal bool Dragging => pointer.HasValue;

    /// <summary>图层原点位于视口中心。缩放按钮以此为锚点。</summary>
    internal void Initialize(RectTransform content, MineResearchEffects overlay, Text label, Button decrease, Button increase,
        RectTransform details, System.Action<MineResearchPress> preview, System.Action<bool> changeOverview)
    {
        viewport = (RectTransform)transform;
        graph = content;
        effects = overlay;
        zoomLabel = label;
        minus = decrease;
        plus = increase;
        popup = details;
        popupGroup = popup.gameObject.AddComponent<CanvasGroup>();
        hoverChanged = preview;
        overviewChanged = changeOverview;
        Center();
    }

    /// <summary>记录节点中心与显隐对象，平移范围随可见分支变化。</summary>
    internal void Include(Vector2 center, RectTransform card) => nodes.Add((center, card));

    /// <summary>让起点落在视口下方正中，给上方的连续等级留出空间。</summary>
    internal void Center()
    {
        CancelPress();
        following = Overview = false;
        overviewChanged(false);
        SetView(1f, Vector2.down * (viewport.sizeDelta.y * 0.5f - MineResearchPath.Margin));
    }

    /// <summary>进入全图前保存原视角，返回时按原倍率和位置恢复。</summary>
    internal void ToggleOverview()
    {
        CancelPress();
        following = false;
        Overview = !Overview;
        overviewChanged(Overview);
        if (!Overview)
        {
            SetView(savedScale, savedOffset);
            return;
        }
        savedScale = zoom;
        savedOffset = graph.anchoredPosition;
        RefreshOverview();
    }

    /// <summary>只适配已揭示分支，隐藏的研究不占空间也不透露位置。</summary>
    internal void RefreshOverview()
    {
        if (!Overview) return;
        Bounds(out var min, out var max);
        var size = max - min + Vector2.one * (2 * MineResearchPath.Margin);
        float fit = Mathf.Min(1f, Mathf.Min(viewport.sizeDelta.x / size.x, viewport.sizeDelta.y / size.y));
        SetView(fit, -(min + max) * (0.5f * fit));
    }

    /// <summary>固定鼠标下的图坐标，滚轮和加减按钮共用相同的缩放上下限。</summary>
    internal void Zoom(float direction, Vector2 anchor)
    {
        CancelPress();
        if (Dragging || Overview) return;
        following = false;
        float scale = Mathf.Clamp(zoom + direction * 0.1f, MinZoom, MaxZoom);
        if (Mathf.Approximately(scale, zoom)) return;
        SetView(scale, anchor + (graph.anchoredPosition - anchor) * (scale / zoom));
    }

    /// <summary>更新倍率、缩放边界按钮和图层位置。</summary>
    private void SetView(float scale, Vector2 offset)
    {
        zoom = scale;
        graph.localScale = new Vector3(zoom, zoom, 1);
        zoomLabel.text = $"{Mathf.RoundToInt(zoom * 100f)}%";
        minus.interactable = !Overview && zoom > MinZoom;
        plus.interactable = !Overview && zoom < MaxZoom;
        Pan(offset);
        if (Hovered != null && !Dragging) PlacePopup();
    }

    /// <summary>全图与拖动共用已揭示圆标中心的包围盒。</summary>
    private void Bounds(out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        foreach (var (center, card) in nodes)
        {
            if (!card.gameObject.activeSelf) continue;
            min = Vector2.Min(min, center);
            max = Vector2.Max(max, center);
        }
    }

    /// <summary>按可见图的外接矩形限位，允许拖动穿过相距超过一屏的分支之间的空白。</summary>
    private void Pan(Vector2 offset)
    {
        Vector2 edge = viewport.sizeDelta * 0.5f - Vector2.one * MineResearchPath.Margin * zoom;
        Bounds(out var min, out var max);
        graph.anchoredPosition = Vector2.Max(-edge - max * zoom, Vector2.Min(edge - min * zoom, offset));
        effects.SetView(new Rect((-viewport.sizeDelta * 0.5f - graph.anchoredPosition) / zoom, viewport.sizeDelta / zoom),
            zoom, Overview);
    }
    #endregion

    #region 悬停与单击
    private System.Action<MineResearchPress> hoverChanged;
    private bool canBuyOnPress;

    /// <summary>当前指针下的圆标。拖动时只记录目标，松手后再恢复详情。</summary>
    internal MineResearchPress Hovered { get; private set; }

    /// <summary>正在按住的圆标。同一时间只跟踪一处。</summary>
    internal MineResearchPress Pressed { get; private set; }

    /// <summary>指针在同一圆标内移动时不重复排版或更新文字。</summary>
    internal void Hover(MineResearchPress card)
    {
        if (Hovered == card) return;
        Hovered = card;
        if (!Dragging) RefreshHover();
    }

    /// <summary>移出或拖动时隐藏弹窗，并同步恢复原圆标的边框。</summary>
    private void RefreshHover()
    {
        bool show = Hovered != null && !Dragging;
        popupGroup.alpha = covered != null && covered == Hovered ? 0f : 1f;
        if (show) PlacePopup();
        hoverChanged(show ? Hovered : null);
        popup.gameObject.SetActive(show);
    }

    /// <summary>仅在流光抵达前让购买圆标的详情让出连线，移到其它圆标仍即时预览。</summary>
    internal void CoverPopup(MineResearchPress card)
    {
        if (covered == card) return;
        covered = card;
        popupGroup.alpha = covered != null && covered == Hovered ? 0f : 1f;
    }

    /// <summary>弹窗与图层同级，优先贴在圆标侧边以免挡住上下等级，空间不足时再放到上方或下方。</summary>
    private void PlacePopup()
    {
        var border = (RectTransform)Hovered.transform.parent;
        var point = graph.anchoredPosition + border.anchoredPosition * zoom;
        var limit = (viewport.sizeDelta - popup.sizeDelta) * 0.5f - Vector2.one * 4f;
        float gap = MineResearchPath.Radius * zoom + 12f;
        float side = point.x + (point.x > 0 ? -1 : 1) * (gap + popup.sizeDelta.x * 0.5f);
        if (Mathf.Abs(side) <= limit.x) point.x = side;
        else point.y += (point.y > 0 ? -1 : 1) * (gap + popup.sizeDelta.y * 0.5f);
        popup.anchoredPosition = new Vector2(Mathf.Round(Mathf.Clamp(point.x, -limit.x, limit.x)),
            Mathf.Round(Mathf.Clamp(point.y, -limit.y, limit.y)));
    }

    /// <summary>按下时停止视口跟随，并记住该时刻的购买资格。</summary>
    internal void BeginPress(MineResearchPress card)
    {
        following = false;
        Pressed = card;
        canBuyOnPress = card.canBuy;
    }

    /// <summary>按下和在同一圆标松手时都可购买才提交一次，迟到或重复的点击无效。</summary>
    internal bool TakeClick(MineResearchPress card)
    {
        if (Pressed != card) return false;
        bool buy = canBuyOnPress && card.canBuy;
        CancelPress();
        if (!Overview) return buy;
        Overview = false;
        Hover(null);
        overviewChanged(false);
        SetView(1f, -((RectTransform)card.transform.parent).anchoredPosition);
        return false;
    }

    /// <summary>丢弃此次按压，保留指针下的详情。</summary>
    internal void CancelPress() => Pressed = null;
    #endregion

    #region 研究解锁
    private float revealDuration;
    private GTaskCancel revealCancel;
    private System.Action<float> drawUnlock;
    private Vector2 startOffset, endOffset;
    private float startScale, endScale;
    private bool following;

    /// <summary>新分支越界时移动视口。最小倍率仍无法同时显示时，优先完整展示一个新节点。</summary>
    internal void Reveal(Vector2 min, Vector2 max, System.Action<float> draw, bool hasNewNodes, Vector2 focus, float duration)
    {
        Vector2 size = max - min;
        startScale = zoom;
        // 向下取整到显示的百分比，留出屏幕边距，避免两侧恰好贴边时浮点误差触发单点回退。
        float fit = Mathf.Min((viewport.sizeDelta.x - 12) / size.x, (viewport.sizeDelta.y - 12) / size.y);
        endScale = Mathf.Clamp(Mathf.Floor(fit * 100f) / 100f, MinZoom, zoom);
        startOffset = graph.anchoredPosition;
        Vector2 edge = viewport.sizeDelta * 0.5f;
        Vector2 lower = -edge - min * endScale, upper = edge - max * endScale;
        if (lower.x > upper.x || lower.y > upper.y)
        {
            Vector2 half = Vector2.one * MineResearchPath.Margin;
            lower = -edge - (focus - half) * endScale;
            upper = edge - (focus + half) * endScale;
        }
        var anchored = startOffset * (endScale / startScale);
        endOffset = new Vector2(Mathf.Clamp(anchored.x, lower.x, upper.x), Mathf.Clamp(anchored.y, lower.y, upper.y));
        following = hasNewNodes && !Dragging && (startOffset != endOffset || startScale != endScale);
        drawUnlock = draw;
        revealDuration = duration;
        if (duration <= 0f)
        {
            SampleReveal(1f);
            return;
        }
        SampleReveal(0f);
        if (Application.isPlaying) _ = PlayReveal();
    }

    /// <summary>只在短暂的解锁过程中逐帧采样，关闭或连续购买时取消上一轮等待。</summary>
    private async UniTaskVoid PlayReveal()
    {
        if (revealCancel == null) revealCancel = GTask.NewCancel(gameObject);
        else revealCancel.Reset();
        float elapsed = 0;
        while (elapsed < revealDuration)
        {
            await GTask.WaitFrame(revealCancel);
            elapsed += Time.unscaledDeltaTime;
            SampleReveal(Mathf.Min(1f, elapsed / revealDuration));
        }
    }

    /// <summary>保留原先 0.29 秒的跟随时间。玩家接管后只更新节点，关闭特效时直接定位。</summary>
    internal void SampleReveal(float progress)
    {
        if (following)
        {
            float t = revealDuration > 0f ? Mathf.SmoothStep(0, 1, progress * revealDuration / 0.29f) : 1f;
            SetView(Mathf.Lerp(startScale, endScale, t), Vector2.Lerp(startOffset, endOffset, t));
            if (t >= 1f) following = false;
        }
        drawUnlock?.Invoke(progress);
        if (progress >= 1f) drawUnlock = null;
    }

    /// <summary>立即恢复圆标和连线的最终状态，保留当前平移和缩放以便继续操作。</summary>
    internal void FinishReveal()
    {
        revealCancel?.Cancel();
        following = false;
        SampleReveal(1f);
    }
    #endregion

    #region UGUI 输入
    /// <summary>在空白或节点上越过拖动阈值后取消本次节点点击。</summary>
    public void OnBeginDrag(PointerEventData data)
    {
        if (Dragging || data.button != PointerEventData.InputButton.Left) return;
        CancelPress();
        if (Overview)
        {
            data.eligibleForClick = false;
            return;
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.pressPosition,
            data.pressEventCamera, out previous)) return;
        following = false;
        pointer = data.pointerId;
        if (Hovered != null) RefreshHover();
        data.eligibleForClick = false;
    }

    /// <summary>以视口局部位移平移，跨显示器时保持指针和图像同步。</summary>
    public void OnDrag(PointerEventData data)
    {
        if (pointer != data.pointerId || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport, data.position, data.pressEventCamera, out var point)) return;
        Pan(graph.anchoredPosition + point - previous);
        previous = point;
    }

    /// <summary>只释放发起拖动的指针。</summary>
    public void OnEndDrag(PointerEventData data)
    {
        if (pointer != data.pointerId) return;
        OnDrag(data);
        pointer = null;
        if (Hovered != null) RefreshHover();
    }

    /// <summary>将滚轮方向归一化到单步，锚点相对视口中心计算。</summary>
    public void OnScroll(PointerEventData data)
    {
        if (data.scrollDelta.y == 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport, data.position, data.enterEventCamera, out var point)) return;
        Zoom(Mathf.Sign(data.scrollDelta.y), point - viewport.rect.center);
    }

    /// <summary>关闭或失焦时解除捕获，隐藏详情，防止切回时松手误购。</summary>
    internal void ResetInput()
    {
        pointer = null;
        CancelPress();
        Hover(null);
    }

    /// <summary>关闭面板时清除按压与悬停状态，保留视口和研究结果。</summary>
    private void OnDisable()
    {
        ResetInput();
        FinishReveal();
    }

    /// <summary>窗口失焦时结束本次操作。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetInput();
    }
    #endregion
}
