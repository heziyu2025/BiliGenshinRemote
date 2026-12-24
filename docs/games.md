# 支持的 Windows 游戏

右键遥控器托盘图标，选择 **支持的游戏**，或点击控制面板底部的热键状态。可按游戏名、别名或进程名搜索。启动游戏后按 **F5** 刷新，已检测到的游戏会排在前面。

- **热键**　切到游戏前台，按 End 暂停或继续、Del 回退、PgDn 快进。切出游戏即释放热键。普通 B 站视频也能使用。
- **音量**　同时打开「你的影月月」攻略时，默认把检测到的游戏分别限制在 20%。保留静音或更低音量，支持单独恢复。B 站和系统总音量保持原值。
- **攻略**　按标题识别游戏。进度、分类与指令暂停仍限「你的影月月」的视频，暂停依赖可用字幕。名单中的游戏不一定有对应攻略。

## 进程对照表

以下是 v2.8.0 内置的 28 款游戏。不同区服、渠道和版本的进程名可能不同。参考链接仅用于核对客户端文件名。自动化测试覆盖名单、模拟音量和界面逻辑，未逐款进行实机验证。

| 游戏 | Windows 进程 | 文件名参考 |
| --- | --- | --- |
| 原神 | `YuanShen.exe` / `GenshinImpact.exe` | — |
| 崩坏：星穹铁道 | `StarRail.exe` | — |
| 明日方舟：终末地 | `Endfield.exe` | — |
| 绝区零 | `ZenlessZoneZero.exe` | — |
| 崩坏3 | `BH3.exe` | [参考](https://steamdb.info/app/1671200/config/) |
| 鸣潮 | `Client-Win64-Shipping.exe` | [参考](https://steamdb.info/patchnotes/25858448/) |
| 战双帕弥什 | `PGR.exe` | [参考](https://steamdb.info/app/4125930/config/) |
| 明日方舟 | `Arknights.exe` | [参考](https://github.com/MaaAssistantArknights/MaaAssistantArknights/issues/17653) |
| 异环 | `HTGame.exe` | [参考](https://github.com/Jerry12228/TouchUILaunch/blob/master/README.zh-CN.md) |
| 幻塔 | `QRSL.exe` | [参考](https://steamdb.info/patchnotes/16834225/) |
| 无限暖暖 | `X6Game-Win64-Shipping.exe` | [参考](https://github.com/AliceJump/ok-infinity-nikki) |
| 尘白禁区 | `Game.exe` | [参考](https://steamdb.info/app/2668080/config/) |
| 二重螺旋 | `EM-Win64-Shipping.exe` | [参考](https://steamdb.info/app/3950020/config/) |
| 深空之眼 | `AetherGazer.exe` | — |
| 重返未来：1999 | `reverse1999.exe` | [参考](https://steamdb.info/app/3092660/config/) |
| 少女前线2：追放 | `GF2_Exilium.exe` | [参考](https://steamdb.info/app/3347400/config/) |
| 胜利女神：妮姬 | `NIKKE.exe` | — |
| 蔚蓝档案 | `BlueArchive.exe` | [参考](https://steamdb.info/app/3557620/config/) |
| 阴阳师 | `onmyoji.exe` | — |
| 女神异闻录：夜幕魅影 | `P5X.exe` / `P5XGame.exe` | [参考](https://steamdb.info/app/3061570/config/) |
| 赛马娘 | `umamusume.exe` / `UmamusumePrettyDerby.exe` | [参考](https://steamdb.info/app/3224770/config/) |
| 炽焰天穹 | `HeavenBurnsRed.exe` | [参考](https://steamdb.info/app/1973710/config/) |
| 边狱巴士公司 | `LimbusCompany.exe` | [参考](https://steamdb.info/app/1973530/config/) |
| 棕色尘埃2 | `BrownDust II.exe` | — |
| 星痕共鸣 | `StarASIA_STEAM.exe` / `StarSEA_STEAM.exe` | [参考](https://steamdb.info/app/4113810/config/) |
| 星塔旅人 | `StellaSora.exe` | [参考](https://steamdb.info/app/4813850/config/) |
| 影之诗：Worlds Beyond | `ShadowverseWB.exe` | [参考](https://steamdb.info/app/2584990/config/) |
| 游戏王：大师决斗 | `masterduel.exe` | [参考](https://steamdb.info/app/1449850/config/) |

## 没有检测到游戏

1. 进入实际游戏窗口，在任务管理器的「详细信息」中核对进程名。仅打开启动器、网页云游戏或安卓模拟器时不会启用。
2. 鸣潮和尘白禁区使用通用进程名。遥控器还会检查游戏窗口标题或安装路径特征，防止误识别其他同名程序。进程名相同但无法确认身份时不会调节音量。
3. 若已检测到游戏却没有热键，检查托盘的「启用游戏热键」和管理员授权。若没有降音，请确认攻略面板已连接、自动降音已开启，且游戏已开始输出声音。
4. 反馈未识别的客户端时，请提供游戏名、区服和进程文件名即可。请勿公开个人安装路径、账号信息或完整进程列表。
