using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>研究卡片只监听按压，不接管父视口的拖动和滚轮。最终操作仍由同卡按钮的点击提交。</summary>
public sealed class MineResearchPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    #region 卡片输入
    internal MineResearchMap map;
    internal RectTransform progress;
    internal bool canBuy;
    private int pointer;

    /// <summary>仅记录左键按下时的购买资格，避免按住期间刚好入账导致意外购买。</summary>
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || map.Dragging || map.Pressed != null) return;
        pointer = data.pointerId;
        map.BeginPress(this, Time.unscaledTimeAsDouble);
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

    /// <summary>移出后即使回到同一卡片松开，也不恢复此次点击。</summary>
    public void OnPointerExit(PointerEventData data)
    {
        if (map.Pressed == this && pointer == data.pointerId) map.CancelPress();
    }

    /// <summary>节点暂时隐藏时清除本次手势。</summary>
    private void OnDisable()
    {
        if (map != null && map.Pressed == this) map.CancelPress();
    }
    #endregion
}
