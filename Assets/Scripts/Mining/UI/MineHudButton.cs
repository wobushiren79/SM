using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>矿车按钮。根节点保留固定热区，随 UGUI 状态弹动面层或研究图标。</summary>
public sealed class MineHudButton : Button
{
    #region 状态切换
    private RectTransform icon;
    private GTaskCancel motion;
    private float pose, start, goal, elapsed;

    /// <summary>研究卡的边框和底边由解锁与长按控制，交互只作用于居中的图标。</summary>
    internal void UseIcon(RectTransform glyph)
    {
        icon = glyph;
        icon.pivot = Vector2.one * 0.5f;
        icon.anchoredPosition += new Vector2(icon.sizeDelta.x, -icon.sizeDelta.y) * 0.5f;
    }

    /// <summary>保留原有颜色、点击和拖动派发。禁用或重新开窗时立即清掉旧姿态。</summary>
    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);
        if (!isActiveAndEnabled || !targetGraphic || targetGraphic.transform == transform) return;
        if (instant || state == SelectionState.Disabled)
        {
            ResetMotion();
            return;
        }
        MoveTo(state == SelectionState.Pressed ? -1f : state == SelectionState.Highlighted ? 1f : 0f);
    }

    /// <summary>按住移出时放开面层，研究卡的手势取消仍交由 MineResearchPress。</summary>
    public override void OnPointerExit(PointerEventData eventData)
    {
        base.OnPointerExit(eventData);
        MoveTo(0f);
    }

    /// <summary>停用或按压中失焦时停止动画，避免重开面板时残留缩放。</summary>
    protected override void InstantClearState()
    {
        base.InstantClearState();
        ResetMotion();
        // UGUI 失焦时会把仍在显示的目标刷成白色。
        if (isActiveAndEnabled) base.DoStateTransition(currentSelectionState, true);
    }

    /// <summary>取消尚未结束的过渡并回到设计尺寸。</summary>
    private void ResetMotion()
    {
        motion?.Cancel();
        goal = 0f;
        elapsed = 1f;
        if (pose != 0f && targetGraphic) Draw(0f);
    }
    #endregion

    #region 弹性反馈
    /// <summary>按下首帧就压低面层，快速点按也能看到反馈。连续切换沿用正在播放的任务。</summary>
    private void MoveTo(float next)
    {
        if (goal == next) return;
        if (next < 0f) Draw(-0.55f);
        start = pose;
        goal = next;
        elapsed = 0f;
        if (Application.isPlaying && (motion == null || motion.IsCancel)) _ = PlayMotion();
    }

    /// <summary>仅在按钮运动时按未缩放时间采样。</summary>
    private async UniTaskVoid PlayMotion()
    {
        if (motion == null) motion = GTask.NewCancel(gameObject);
        else motion.Reset();
        do
        {
            await GTask.WaitFrame(motion);
        }
        while (Advance(Time.unscaledDeltaTime));
        motion.Cancel();
    }

    /// <summary>悬停和松开时先略过目标再回落，移出或按住时直接收稳。</summary>
    internal bool Advance(float dt)
    {
        elapsed += dt;
        float duration = goal < 0f ? 0.055f : goal > 0f ? 0.17f : 0.1f;
        if (elapsed >= duration)
        {
            Draw(goal);
            return false;
        }
        float t = elapsed / duration;
        float amount = goal > 0f ? 1f + (t - 1f) * (t - 1f) * (3.2f * t - 1f) : t * (2f - t);
        Draw(Mathf.LerpUnclamped(start, goal, amount));
        return true;
    }

    /// <summary>只在按压和回弹过程中缩放文字，悬停稳定后整像素抬起，长按钮限制横向增量。</summary>
    private void Draw(float value)
    {
        pose = value;
        float spring = Mathf.Clamp01((value - 1f) * 5f);
        if (icon)
        {
            float scale = 1f + 0.125f * value;
            icon.localScale = new Vector3(scale, scale, 1f);
            icon.localRotation = Quaternion.Euler(0f, 0f, -9f * spring);
            return;
        }
        var face = targetGraphic.rectTransform;
        float width = Mathf.Min(0.055f, 6f / face.sizeDelta.x);
        float lift = face.sizeDelta.y < 36f ? 1f : 2f;
        face.anchoredPosition = Vector2.up * (lift * value);
        float stretch = value < 0f ? value : spring;
        face.localScale = new Vector3(1f + width * stretch, 1f + (value < 0f ? 0.11f : 0.055f) * stretch, 1f);
    }
    #endregion
}
