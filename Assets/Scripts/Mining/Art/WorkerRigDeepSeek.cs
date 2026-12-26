using UnityEngine;

/// <summary>AI 整模共用的彩色表情、仰挖修正与鲸鱼娘的翻滚支撑点。</summary>
public sealed partial class WorkerRig
{
    #region 仰挖与表情
    // 与仰挖转休息的第一帧共用，以免收镐时突然下坠。
    private const float WholeModelLift = 0.38f;
    private const float WholeModelSwing = 10f;

    /// <summary>待机保留原画。表情图按从左至右、从上至下编号，4 至 11 帧由停工时钟驱动。</summary>
    private static int WholeModelExpression(WorkerPose state) => state switch
    {
        WorkerPose.Idle => -1,
        WorkerPose.Rise => 1,
        WorkerPose.WallMine or WorkerPose.CeilingMine => 2,
        WorkerPose.Eject or WorkerPose.Roll => 3,
        WorkerPose.Drag => 12,
        WorkerPose.Fall => 13,
        WorkerPose.Carry => 14,
        WorkerPose.Throw => 15,
        _ => 0
    };
    #endregion

    #region 翻滚接地
    // 从 DeepSeekBody 双向翻滚与起身的最低点提取，按头骨和髋骨的局部空间保存。
    private static readonly Vector3[] HairSupport =
    {
        new(-0.253f, 1.029f, -0.156f), new(-0.417f, -0.207f, 0.501f), new(-0.097f, 0.549f, 0.508f),
        new(0.282f, 0.710f, -0.368f), new(0.385f, -0.200f, 0.521f), new(0.184f, 0.756f, 0.353f),
        new(-0.491f, -0.482f, 0.296f), new(-0.012f, 1.061f, -0.158f), new(-0.297f, 0.674f, -0.383f),
        new(-0.148f, 0.745f, 0.376f), new(-0.693f, -0.460f, -0.062f), new(0.263f, 0.629f, 0.449f),
        new(-0.354f, 0.946f, -0.187f), new(0.421f, 0.458f, -0.410f), new(-0.510f, -0.331f, 0.403f)
    };

    private static readonly Vector3[] TailSupport =
    {
        new(0.665f, -0.256f, 0.755f), new(0.675f, 0.270f, 0.836f), new(-0.113f, -0.284f, -0.366f),
        new(0.365f, -0.436f, 0.583f), new(0.324f, -0.378f, 0.679f), new(0.250f, -0.262f, -0.375f),
        new(0.991f, 0.054f, 0.703f), new(0.532f, -0.341f, 0.737f)
    };

    /// <summary>按世界竖直方向投影局部支撑点，避免逐帧烘焙整套蒙皮。</summary>
    private static float LowestSupport(Transform bone, Vector3[] points)
    {
        var matrix = bone.localToWorldMatrix;
        Vector3 up = new(matrix.m10, matrix.m11, matrix.m12);
        float low = float.PositiveInfinity;
        foreach (var point in points) low = Mathf.Min(low, Vector3.Dot(up, point));
        return matrix.m13 + low;
    }

    /// <summary>长发和非对称尾鳍可能先于躯干触地，起身后由鞋底支撑。</summary>
    private float DeepSeekGround(float scale)
    {
        float low = Mathf.Min(LowestSupport(head, HairSupport), LowestSupport(hips, TailSupport));
        return Mathf.Min(low, Mathf.Min(left.DeepSeekSole, right.DeepSeekSole)) - 0.006f * scale;
    }
    #endregion
}
