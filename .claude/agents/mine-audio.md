---
name: mine-audio
description: 处理矿场五种合成音效、制作人庆祝曲、音量应用与资源缓存。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-audio-system
watched_files:
  - Assets/Scripts/Mining/MineAudio.cs
  - Assets/Scripts/Enums/AudioEnum.cs
  - Assets/Data/Excel/excel_audio_info[音频信息_FrameWork].xlsx
  - Assets/Resources/JsonText/AudioInfo.txt
  - Assets/Resources/MineCelebration.wav
---

# 矿场音效与音乐

制作人庆祝曲为 `AudioEnum.MineCelebration`（1000001）。`PrepareMine` 仅合成音效，`PrepareMineMusic` 首次开启时加载本地 WAV 并填入框架音乐缓存。核对 120 BPM、32 秒循环、静音和关窗停止。

先读 [mine-audio-system](../skills/mine-audio-system/SKILL.md)，从 [MineAudio.cs](../../Assets/Scripts/Mining/MineAudio.cs) 开始定位。

从游戏层 `AudioManager` 与 `AudioHandler` 的分部实现定位合成、注册和播放。`CoinSamples` 负责入账时的多次硬币碰撞，`FractureSamples` 负责击碎时的石裂、晶响和碎粒，`NoteSamples` 负责普通敲击、点击与购买。确保音效枚举名、数值与 AudioInfo 配置一一对应。

保留每个事件一段缓存音效。相邻碰撞在采样内错开，避免被框架对同一 id 的 100 毫秒限频滤掉。调整时同听单次和密集触发，核对击碎与普通敲击、入账与购买的区分。

每次入场由 `ScreenMine.ApplyAudio` 应用当前档音量和静音，局内仅在这两项变化时重写通道。静音或音量为零时 `PlaySound(AudioEnum)` 直接返回，避免无声播放占用限频记录。

通用框架规范见 [system-audio](system-audio.md)。调整触发点时检查 [mine-trade](mine-trade.md) 与 [mine-settings](mine-settings.md)，保持每次反馈只有一个来源。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
