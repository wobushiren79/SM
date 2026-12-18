using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>研究图的局部输入。只移动裁剪区内的图层，标题、预览和研究按钮始终固定。</summary>
public sealed class MineResearchMap : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    #region 视口
    private const float MinZoom = 0.65f, MaxZoom = 1.5f;
    private readonly List<(Vector2, RectTransform)> nodes = new();
    private RectTransform viewport, graph;
    private Text zoomLabel;
    private Button minus, plus;
    private float zoom = 1f;
    private int? pointer;
    private Vector2 previous;

    /// <summary>仅在有效的左键拖动期间捕获指针。</summary>
    internal bool Dragging => pointer.HasValue;

    /// <summary>图层原点位于视口中心。缩放按钮以此为锚点。</summary>
    internal void Initialize(RectTransform content, Text label, Button decrease, Button increase)
    {
        viewport = (RectTransform)transform;
        graph = content;
        zoomLabel = label;
        minus = decrease;
        plus = increase;
        Center();
    }

    /// <summary>记录节点中心与显隐对象，平移范围随可见分支变化。</summary>
    internal void Include(Vector2 center, RectTransform card) => nodes.Add((center, card));

    /// <summary>手动居中立即接管视口，节点解锁动画继续播放。</summary>
    internal void Center()
    {
        CancelPress();
        following = false;
        SetView(1f, Vector2.zero);
    }

    /// <summary>固定鼠标下的图坐标，滚轮和加减按钮共用相同的缩放上下限。</summary>
    internal void Zoom(float direction, Vector2 anchor)
    {
        CancelPress();
        if (Dragging) return;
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
        minus.interactable = zoom > MinZoom;
        plus.interactable = zoom < MaxZoom;
        Pan(offset);
    }

    /// <summary>按可见图的外接矩形限位，允许连续拖动穿过相距超过一屏的分支之间的空白。</summary>
    private void Pan(Vector2 offset)
    {
        Vector2 edge = viewport.sizeDelta * 0.5f - new Vector2(36, 18);
        Vector2 min = Vector2.zero, max = Vector2.zero;
        foreach (var (center, card) in nodes)
        {
            if (!card.gameObject.activeSelf) continue;
            min = Vector2.Min(min, center);
            max = Vector2.Max(max, center);
        }
        graph.anchoredPosition = Vector2.Max(-edge - max * zoom, Vector2.Min(edge - min * zoom, offset));
    }
    #endregion

    #region 节点按压
    private const double HoldDuration = 0.4, TapDuration = 0.18;
    private GTaskCancel holdCancel;
    private double pressedAt;
    private bool canBuyOnPress;
    internal System.Action<bool> holdChanged;

    /// <summary>正在按住的卡片。同一时间只跟踪一处，避免按住时随解锁动画移动。</summary>
    internal MineResearchPress Pressed { get; private set; }

    /// <summary>显示长按进度时临时预览按下的节点，不改变原选择。</summary>
    internal MineResearchPress Holding { get; private set; }

    /// <summary>玩家亲自点选的卡片。默认选中、自动跳级与关窗前的选择不作确认。</summary>
    internal MineResearchPress Armed { get; set; }

    /// <summary>按下时冻结视口跟随。不可购买的节点仍可点开详情。</summary>
    internal void BeginPress(MineResearchPress card, double now)
    {
        following = false;
        Pressed = card;
        canBuyOnPress = card.canBuy;
        pressedAt = now;
        if (canBuyOnPress && Application.isPlaying) _ = PlayHold();
    }

    /// <summary>短按不闪进度条。使用未缩放时钟，进度满后停止刷新并等待同卡松手。</summary>
    private async UniTaskVoid PlayHold()
    {
        if (holdCancel == null) holdCancel = GTask.NewCancel(gameObject);
        else holdCancel.Reset();
        do
        {
            await GTask.WaitFrame(holdCancel);
        }
        while (!SampleHold(Time.unscaledTimeAsDouble));
    }

    /// <summary>只在开始显示进度和进度满时刷新提示与预览，不在计时中提交研究。</summary>
    internal bool SampleHold(double now)
    {
        double elapsed = now - pressedAt;
        if (elapsed < TapDuration) return false;
        float fill = Mathf.Clamp01((float)((elapsed - TapDuration) / (HoldDuration - TapDuration)));
        Pressed.progress.localScale = new Vector3(fill, 1f, 1f);
        bool ready = elapsed >= HoldDuration;
        if (Holding == null || ready)
        {
            Holding = Pressed;
            holdChanged(ready);
        }
        return ready;
    }

    /// <summary>只消费一次有效点击。进度出现后提前松手仅预览，即使该卡片已选中也不扣费。</summary>
    internal bool TakeClick(MineResearchPress card, out bool buy)
    {
        buy = false;
        if (Pressed != card) return false;
        double elapsed = Time.unscaledTimeAsDouble - pressedAt;
        buy = canBuyOnPress && card.canBuy && (elapsed >= HoldDuration || Armed == card && elapsed < TapDuration);
        CancelPress();
        Armed = card;
        return true;
    }

    /// <summary>丢弃本次按压和计时，后续迟到的按钮点击也不会触发研究。</summary>
    internal void CancelPress()
    {
        if (Pressed == null) return;
        holdCancel?.Cancel();
        Pressed.progress.localScale = new Vector3(0f, 1f, 1f);
        Pressed = null;
        if (Holding == null) return;
        Holding = null;
        holdChanged(false);
    }
    #endregion

    #region 研究解锁
    private const float RevealDuration = 0.58f;
    private GTaskCancel revealCancel;
    private System.Action<float> drawUnlock;
    private Vector2 startOffset, endOffset;
    private float startScale, endScale;
    private bool following;

    /// <summary>新分支越界时移动视口。最小倍率仍无法同时显示时，优先完整展示一个新节点。</summary>
    internal void Reveal(Vector2 min, Vector2 max, System.Action<float> draw, bool hasNewNodes, Vector2 focus)
    {
        Vector2 size = max - min;
        startScale = zoom;
        endScale = Mathf.Max(MinZoom, Mathf.Min(zoom, Mathf.Min(viewport.sizeDelta.x / size.x, viewport.sizeDelta.y / size.y)));
        startOffset = graph.anchoredPosition;
        Vector2 edge = viewport.sizeDelta * 0.5f;
        Vector2 lower = -edge - min * endScale, upper = edge - max * endScale;
        if (lower.x > upper.x || lower.y > upper.y)
        {
            Vector2 half = new Vector2(MineResearchPath.Width, MineResearchPath.Height) * 0.5f;
            lower = -edge - (focus - half) * endScale;
            upper = edge - (focus + half) * endScale;
        }
        endOffset = new Vector2(Mathf.Clamp(startOffset.x, lower.x, upper.x),
            Mathf.Clamp(startOffset.y, lower.y, upper.y));
        following = hasNewNodes && !Dragging && (startOffset != endOffset || startScale != endScale);
        drawUnlock = draw;
        SampleReveal(0f);
        if (Application.isPlaying) _ = PlayReveal();
    }

    /// <summary>只在短暂的解锁过程中逐帧采样，关闭或连续购买时取消上一轮等待。</summary>
    private async UniTaskVoid PlayReveal()
    {
        if (revealCancel == null) revealCancel = GTask.NewCancel(gameObject);
        else revealCancel.Reset();
        float elapsed = 0;
        while (elapsed < RevealDuration)
        {
            await GTask.WaitFrame(revealCancel);
            elapsed += Time.unscaledDeltaTime;
            SampleReveal(Mathf.Min(1f, elapsed / RevealDuration));
        }
    }

    /// <summary>前半段完成视口移动。玩家开始拖动、缩放或居中后只更新节点。</summary>
    internal void SampleReveal(float progress)
    {
        if (following)
        {
            float t = Mathf.SmoothStep(0, 1, progress / 0.5f);
            SetView(Mathf.Lerp(startScale, endScale, t), Vector2.Lerp(startOffset, endOffset, t));
            if (t >= 1f) following = false;
        }
        drawUnlock?.Invoke(progress);
        if (progress >= 1f) drawUnlock = null;
    }

    /// <summary>立即恢复卡片和连线的最终状态，保留当前平移和缩放以便继续操作。</summary>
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
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.pressPosition,
            data.pressEventCamera, out previous)) return;
        following = false;
        pointer = data.pointerId;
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
    }

    /// <summary>将滚轮方向归一化到单步，锚点相对视口中心计算。</summary>
    public void OnScroll(PointerEventData data)
    {
        if (data.scrollDelta.y == 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport, data.position, data.enterEventCamera, out var point)) return;
        Zoom(Mathf.Sign(data.scrollDelta.y), point - viewport.rect.center);
    }

    /// <summary>关闭或失焦时解除捕获，恢复预览边框，防止切回时松手或首次点击误购。</summary>
    internal void ResetInput()
    {
        pointer = null;
        bool resetBorder = Armed != null && Holding == null;
        Armed = null;
        CancelPress();
        if (resetBorder) holdChanged(false);
    }

    /// <summary>关闭面板时清除按压与点击确认，重新打开时只保留预览和研究结果。</summary>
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
