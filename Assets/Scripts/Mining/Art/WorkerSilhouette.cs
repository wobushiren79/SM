using UnityEngine;

/// <summary>采用 AI 整模骨架的角色。用编辑态烘焙的左右轮廓处理发饰、翅膀和尾巴着地。</summary>
[DisallowMultipleComponent]
public sealed class WorkerSilhouette : MonoBehaviour
{
    #region 接地高度
    private const int Intervals = 48;
    private const int Stride = Intervals + 1;
    private const int SampleCount = Stride * 3 * 2;
    [SerializeField, HideInInspector] private float[] heights;

    /// <summary>按动作和朝向读取单位倍率下的骨架高度。出洞只在接地的最后两成采样。</summary>
    internal float GroundHeight(WorkerPose pose, int facing, float phase)
    {
        int motion = pose == WorkerPose.Eject ? 0 : pose == WorkerPose.Roll ? 1 : 2;
        int start = (motion + (facing < 0 ? 3 : 0)) * Stride;
        float t = Mathf.Clamp01(motion == 0 ? (phase - 0.8f) * 5f : phase) * Intervals;
        int step = Mathf.Min((int)t, Intervals - 1);
        return Mathf.Lerp(heights[start + step], heights[start + step + 1], t - step);
    }

    /// <summary>未烘焙时沿用鲸鱼娘的骨骼支撑点，以便首次采样。</summary>
    internal bool Ready => heights != null && heights.Length == SampleCount;
    #endregion

#if UNITY_EDITOR
    #region 编辑态烘焙
    /// <summary>用同一模型在预览场景中的独立副本求轮廓。只保存接地偏移，运行时无需读取网格或烘焙。</summary>
    public void Bake(WorkerRig sample)
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || !sample ||
            !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(sample.gameObject.scene))
            throw new System.InvalidOperationException("请提供编辑态预览实例");
        var body = sample.GetComponentInChildren<SkinnedMeshRenderer>();
        var rig = sample.transform.Find("Rig");
        var mesh = new Mesh();
        var vertices = new System.Collections.Generic.List<Vector3>(body.sharedMesh.vertexCount);
        var samples = new float[SampleCount];
        try
        {
            int index = 0;
            foreach (int side in new[] { 1, -1 })
            foreach (var pose in new[] { WorkerPose.Eject, WorkerPose.Roll, WorkerPose.Rise })
            for (int i = 0; i <= Intervals; i++)
            {
                float t = (float)i / Intervals;
                sample.Pose(pose, side, pose == WorkerPose.Eject ? 0.8f + t * 0.2f : t, 1, 0);
                body.BakeMesh(mesh);
                mesh.GetVertices(vertices);
                var matrix = body.transform.localToWorldMatrix;
                Vector3 up = new(matrix.m10, matrix.m11, matrix.m12);
                float low = float.PositiveInfinity;
                foreach (var v in vertices) low = Mathf.Min(low, Vector3.Dot(up, v));
                samples[index++] = (rig.position.y - matrix.m13 - low) / sample.transform.lossyScale.y;
            }
            heights = samples;
        }
        finally
        {
            DestroyImmediate(mesh);
        }
    }
    #endregion
#endif
}
