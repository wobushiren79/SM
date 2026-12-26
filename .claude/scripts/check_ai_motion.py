"""检查 Unity 图鉴的成片。固定 1920×1080 构图，依赖 OpenCV 和 NumPy。"""
from pathlib import Path

import cv2
import numpy as np


BUILDS = Path(__file__).resolve().parents[2] / "Builds"
CAST = ("DeepSeek", "GPT", "Claude", "Gemini", "Grok", "Kimi", "Qwen", "GLM")


def sole_width(frame, y, x, half_width):
    """在接地线附近测量深色鞋底的水平跨度，排除道具、尾巴及根节点平移。"""
    strip = frame[y - 2:y + 3, x - half_width:x + half_width]
    columns = np.nonzero(cv2.inRange(strip, (0, 0, 0), (133, 110, 110)))[1]
    return int(np.ptp(columns)) if columns.size else 0


def sample(path, cells, count):
    video = cv2.VideoCapture(str(path))
    widths = []
    try:
        if not video.isOpened() or video.get(cv2.CAP_PROP_FPS) != 25:
            raise ValueError(f"{path} 无法打开或帧率不为 25 fps")
        while True:
            ok, frame = video.read()
            if not ok:
                break
            if frame.shape[:2] != (1080, 1920):
                raise ValueError(f"{path} 构图已改变，请重新标定鞋底采样区域")
            widths.append([sole_width(frame, *cell) for cell in cells])
    finally:
        video.release()
    if len(widths) != count:
        raise ValueError(f"{path} 期望 {count} 帧，实际 {len(widths)} 帧")
    return np.array(widths)


def check_walk(path):
    # 第二格步行、第六格抱矿。Move 长 0.8 秒，成片包含六个完整周期。
    widths = sample(path, [(424, 723, 59), (948, 723, 59)], 120)
    cycles = widths.reshape(6, 20, 2)
    if widths.min() < 10 or np.ptp(cycles, axis=1).min() < 40:
        raise ValueError(f"{path} 步行或抱矿的鞋底缺失或步幅不足，请复查逐帧蒙皮")
    if np.abs(cycles - np.median(cycles, axis=0)).mean() > 3:
        raise ValueError(f"{path} 六次迈步的周期不一致")
    print(path.parent.name, "步行、抱矿均完成 6 个周期", widths.min(0), widths.max(0))


def check_turntable(path):
    cells = [(y, x, 80) for y in (481, 984) for x in (240, 720, 1200, 1680)]
    widths = sample(path, cells, 160)
    # 正侧面附近，单纯旋转的鞋底跨度变化很小。分别核对左右两个侧面。
    for start in (39, 99):
        side = widths[start:start + 23]
        for index, name in enumerate(CAST):
            if side[:, index].min() < 10 or np.ptp(side[:, index]) < 65:
                raise ValueError(f"{name} 从第 {start} 帧起的侧面步幅异常")
    print("八人转身视频两侧均可见迈步")


if __name__ == "__main__":
    gallery = BUILDS / "AIWorkers"
    for character in CAST[1:]:
        check_walk(gallery / character / "Motion.mp4")
    check_turntable(gallery / "Turntable.mp4")
    deepseek = BUILDS / "DeepSeekUnity" / "DeepSeek.mp4"
    if deepseek.exists():
        check_walk(deepseek)
