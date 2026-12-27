# 支持的 Windows 游戏

右键遥控器托盘图标，选择 **支持的游戏**，或点击控制面板底部的热键状态。可按游戏名、别名或进程名搜索。启动游戏后按 **F5** 刷新，已检测到的游戏会排在前面。

- **热键**　切到游戏前台，按 End 暂停或继续、Del 回退、PgDn 快进。切出游戏即释放热键。普通 B 站视频也能使用。
- **音量**　同时打开「你的影月月」攻略时，默认把检测到的游戏分别限制在 20%。保留静音或更低音量，支持单独恢复。B 站和系统总音量保持原值。
- **攻略**　按标题识别游戏。进度、分类与指令暂停仍限「你的影月月」的视频，暂停依赖可用字幕。

## 进程对照表

从 v2.8.2 起，名单仅保留已核实有「你的影月月」（UID 431073645）本人攻略的 Windows 游戏。每款附一条代表视频，已停更的攻略也计入。不同区服、渠道和版本的进程名可能不同，尚未逐款实机验证。

| 游戏 | Windows 进程 | 影月月攻略示例 |
| --- | --- | --- |
| 原神 | `YuanShen.exe` / `GenshinImpact.exe` | [浮光鸣召](https://www.bilibili.com/video/BV1uh4y1W7iw/) |
| 崩坏：星穹铁道 | `StarRail.exe` | [仙舟罗浮宝箱全收集](https://www.bilibili.com/video/BV1sz4y1Y7mP/) |
| 明日方舟：终末地 | `Endfield.exe` | [北部禁区一条龙全收集](https://www.bilibili.com/video/BV1PnKL6iEtY/) |
| 绝区零 | `ZenlessZoneZero.exe` | [满分集卡专家](https://www.bilibili.com/video/BV1fuw5z8EfJ/) |
| 崩坏3 | [`BH3.exe`](https://steamdb.info/app/1671200/config/) | [瑞木宝箱全收集](https://www.bilibili.com/video/BV1PemaYoEcN/) |
| 幻塔 | [`QRSL.exe`](https://steamdb.info/patchnotes/16834225/) | [遗迹宝箱全收集（已停更）](https://www.bilibili.com/video/BV1Ji4y1d77w/) |
| 尘白禁区 | [`Game.exe`](https://steamdb.info/app/2668080/config/) | [1.2 版本大地图收集](https://www.bilibili.com/video/BV1oG41117aP/) |

## 没有检测到游戏

1. 进入实际游戏窗口，在任务管理器的「详细信息」中核对进程名。仅打开启动器、网页云游戏或安卓模拟器时不会启用。
2. 尘白禁区使用通用进程名。遥控器还会检查游戏窗口标题或安装路径特征，防止误识别其他同名程序。进程名相同但无法确认身份时不会调节音量。
3. 若已检测到游戏却没有热键，检查托盘的「启用游戏热键」和管理员授权。若没有降音，请确认攻略面板已连接、自动降音已开启，且游戏已开始输出声音。
4. 反馈未识别的客户端时，请提供游戏名、区服和进程文件名即可。请勿公开个人安装路径、账号信息或完整进程列表。
