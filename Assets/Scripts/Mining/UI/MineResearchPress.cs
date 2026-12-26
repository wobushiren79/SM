using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>研究圆标监听悬停和按压，拖动与滚轮交给父视口，单击由同一圆标的按钮提交。</summary>
public sealed class MineResearchPress : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ICanvasRaycastFilter
{
    #region 圆标输入
    internal MineResearchMap map;
    internal (Talent, int) key;
    internal bool canBuy, hasRank, hasMark;
    internal float rankScale = 1f;
    private int pointer;

    /// <summary>按固定外框判断圆形、等级签和状态角标，图标弹动不改变点击范围。</summary>
    public bool IsRaycastLocationValid(Vector2 screen, Camera camera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, screen, camera, out var local))
            return false;
        if (MineResearchPath.Contains(local, hasRank, rankScale)) return true;
        var mark = new Vector2(MineResearchPath.MarkX, MineResearchPath.MarkY);
        return hasMark && !map.Overview && (local - mark).sqrMagnitude <= MineResearchPath.MarkRadius * MineResearchPath.MarkRadius;
    }

    /// <summary>已完成和余额不足的圆标同样可以悬停查看详情。</summary>
    public void OnPointerEnter(PointerEventData data) => map.Hover(this);

    /// <summary>失焦后指针仍在同一圆标内时，首次移动即可恢复弹窗。</summary>
    public void OnPointerMove(PointerEventData data) => map.Hover(this);

    /// <summary>仅记录左键按下时的购买资格，避免按住期间刚好入账导致意外购买。</summary>
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || map.Dragging || map.Pressed != null) return;
        pointer = data.pointerId;
        map.BeginPress(this);
    }

    /// <summary>拖动也会派发松开。额外拦截松开同帧才发生的位移和滚轮，此时视口还没收到事件。</summary>
    public void OnPointerUp(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || map.Pressed != this) return;
        int threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 0;
        bool moved = threshold > 0 && (data.position - data.pressPosition).sqrMagnitude >= threshold * threshold;
        var input = data.currentInputModule as InputSystemUIInputModule;
        float scroll = input?.scrollWheel?.action?.ReadValue<Vector2>().y ?? 0f;
        if (pointer != data.pointerId || !data.eligibleForClick || data.dragging || moved || scroll != 0f)
            map.CancelPress();
    }

    /// <summary>移出后即使回到同一圆标松开，也不恢复此次点击。</summary>
    public void OnPointerExit(PointerEventData data)
    {
        if (map.Hovered == this) map.Hover(null);
        if (map.Pressed == this && pointer == data.pointerId) map.CancelPress();
    }

    /// <summary>节点暂时隐藏时清除本次手势。</summary>
    private void OnDisable()
    {
        if (map == null) return;
        if (map.Hovered == this) map.Hover(null);
        if (map.Pressed == this) map.CancelPress();
    }
    #endregion
}
