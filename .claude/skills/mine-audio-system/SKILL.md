---
name: mine-audio-system
description: 处理矿场五种合成音效、制作人庆祝曲、音量应用与资源缓存。涉及 MineAudio.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineAudio.cs
  - Assets/Scripts/Enums/AudioEnum.cs
  - Assets/Data/Excel/excel_audio_info[音频信息_FrameWork].xlsx
  - Assets/Resources/JsonText/AudioInfo.txt
  - Assets/Resources/MineCelebration.wav
---

# 矿场音效与音乐维护

## 源码与数据

[MineAudio.cs](../../../Assets/Scripts/Mining/MineAudio.cs) · [AudioEnum.cs](../../../Assets/Scripts/Enums/AudioEnum.cs) · [excel_audio_info[音频信息_FrameWork].xlsx](../../../Assets/Data/Excel/excel_audio_info%5B音频信息_FrameWork%5D.xlsx) · [AudioInfo.txt](../../../Assets/Resources/JsonText/AudioInfo.txt)

## 修改步骤

1. `PrepareMine` 绑定相机上的监听器，只合成 `audio_type = 0` 的五种短音，按 `PathSound` 和枚举名注册到 `dicSoundData`。启动一次准备，切换槽位沿用。
2. `Synthesize(AudioEnum)` 创建 24 kHz 单声道片段。`NoteSamples` 保留敲击、点击和购买的短音。`CoinSamples` 用四次强弱不同的碰撞衬托上行四度，`FractureSamples` 叠加石裂、短促晶响与不等距的碎片声。调共鸣用 `AddRing`，调接触噪声用 `AddGrain`。噪声使用独立的固定种子，避免影响游戏随机序列。
3. 鼠标和矿工共用 `MineWorld.Strike`，由 `ScreenMine.Strike` 根据是否破碎选择 `MineHit` 或 `MineBreak`。手动和自动回收都在矿块抵达车斗时按模拟子步合并入账，`MineGame.Deposit` 触发 `MineCoin`。购买、入账和菜单音走 `MineGame.Sound`。
4. `MineHit` 至 `MineBuy` 的 id 为 1～5。新增时核对音频源表和枚举后导出。播放走 `AudioHandler.PlaySound(AudioEnum)`，音量与静音走 `SetMineVolume`。框架按 id 独立限制 100 毫秒内的重放，单次事件的多次碰撞都合成进同一段采样。
5. `ScreenMine.ApplyAudio` 在每次进场和局内音量或静音变化时调用 `SetMineVolume`，同时更新音效通道和 `mineSilent`。静音或音量为零时在枚举入口返回，跳过框架限频、取片与协程。恢复后仍走原有倍率和限频。

## 制作人庆祝曲

[MineCelebration.wav](../../../Assets/Resources/MineCelebration.wav) 为 48 kHz 立体声，120 BPM，32 秒共 64 拍。AudioInfo 为 1000001、`audio_type = 1`、`volume_scale = 0.65`。首次有声播放时 `PrepareMineMusic` 用 `LoadResourcesUtil` 按资源名取片段，按 `PathMusic/{name_res}` 注册至 `dicMusicData`。`PlayMineMusic(AudioEnum.MineCelebration)` 将档内音量乘配置倍率后交给框架 `PlayMusicForLoop`。关闭时调用 `StopMusic`，再次开启从头播放。

核对 `ScreenMine.CelebrationBeat` 在循环接缝继续计拍。静音和零音量不启动音源，舞步和烟花仍按每拍 0.5 秒采样。换曲时同步节拍和整小节时长。

## 验证

- 编辑态可反射调用 `AudioManager` 的私有静态方法 `Synthesize`，用 `AudioClip.GetData` 取样，用完释放此次创建的片段。对比敲击与破碎、入账与购买，检查单段峰值、首尾与按 100 毫秒间隔重复播放的叠加峰值。
- 核对 `AudioInfo` 的 name_res 等于枚举名。按表内 `volume_scale` 模拟音量，检查静音后购买、快速点击和多件同帧交付的声音。
- 如修改通用播放或限频，另查 [audio-system](../audio-system/SKILL.md)。

配套流程见 [mine-settings-system](../mine-settings-system/SKILL.md)、[mine-trade-system](../mine-trade-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
