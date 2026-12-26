---
name: mine-achievement
description: 维护新矿成就的解锁、旧档进度、成就册、基地横幅与像素烟花。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-achievement-system
watched_files:
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/Art/MinePixels.cs
  - Assets/Editor/MineAchievementTests.cs
---

# 新矿成就与庆祝

制作人页的烟花只复用 `MineFireworks.Burst`。使用独立图元和音乐时钟，不发出 `AchievementUnlocked`，不重置横幅与待播矿级。

先读 [mine-achievement-system](../skills/mine-achievement-system/SKILL.md)。核对 [MineGame.Upgrade](../../Assets/Scripts/Mining/MineGame.cs) 的购买校验与最高矿级，首个矿点升级到某一新矿种时触发一次。扩容补点、重新载入、招募、入账及后台存档重试都不能重播。

调整[研究树](mine-talent.md)前置后，旧档已达到的矿级仍计入成就。换线后核对管理页的成就数字、点亮的宝石数和册内解锁条目是否一致。悬停研究只显示详情。解锁商店、装备或肤色调节，购买与拾取工具、帽子或服装，修改个人 RGB 都不触发新矿成就。

从 [ScreenMine](../../Assets/Scripts/Mining/ScreenMine.cs) 跟踪当前档位的事件，再检查 [成就册与提示](../../Assets/Scripts/Mining/UI/MineHudAchievements.cs) 和 [烟花](../../Assets/Scripts/Mining/UI/MineFireworks.cs)。中英文切换、移动矿车、关闭特效、计数器折叠都应保持正确的显示和命中。调整目标帧率保留当前横幅和烟花的播放进度。继续游戏不重播已达成的庆祝，确认删除并重建后该槽从零项成就开始。切档不继承庆祝进度，忽略旧档矿块不会改变已解锁矿级。

九项新矿成就按矿级排成三行三列。改矿名时保留进度对应的等级，核对三级「银光初现」、五级「璀璨如钻」、九级「紫金熔光」和十级「星落人间」与对应图标。成就册未解锁的卡片只显示相同的居中纯黑奖杯，不创建矿物图标、名称、条件和状态文字。用 [MineAchievementTests.Run](../../Assets/Editor/MineAchievementTests.cs) 检查首次打开、解锁、重开、读档重建与批量解锁。

调整[矿车图案](mine-pixels.md)时，核对空车和收货后横幅都跟随车位，轮间透明区域不拦截指针。

收放过渡中触发横幅时，以 `CountersExpanded` 为准。横幅期间箭头仍随计数器隐藏，恢复后检查最终展开状态。检查横幅与烟花不拦截可见工人的左键单击与长按，快速隐藏矿场不打断横幅。

涉及实际矿级与文案时联查 [mine-talent](mine-talent.md)、[mine-text](mine-text.md) 与 [mine-save](mine-save.md)。按 [项目规范](../../CLAUDE.md) 运行编辑态回归，Play 由用户手动验证。

[GM](mine-gm.md) 的全成就和一键最强会按升序通知所有新增矿级，批量操作不重复发奖。
