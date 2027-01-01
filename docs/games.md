# 游戏预设和权限提醒

点 B 站 **书签 → 齿轮 → 游戏与 UP 主 → 游戏**，按游戏名、别名或进程名搜索。预设可单独开关，点「默认 7 款」可恢复默认勾选。批量操作只影响预设游戏，保留手动添加的项目。右键托盘图标选择「游戏检测与权限」，按 F5 刷新检测结果。

- **热键**　游戏在前台时，标准方案用 End 暂停或继续，Del 回退，PgDn 快进。也支持[自动识别与自定义](usage.md#游戏热键)。普通 B 站视频也可使用。
- **降音和小窗**　观看已启用 UP 主的视频时，播放期间游戏音量上限为 20%，攻略暂停时默认放宽到 40%，保留静音和更低的原音量。B 站和系统总音量不变。停用游戏会停止该游戏的联动并尝试恢复原音量。
- **攻略**　标题分类与游戏开关独立。内置作者为「你的影月月」和「[莴苣某人](https://www.bilibili.com/list/1773346?bvid=BV1iTpSz3Esf&oid=115216692087270)」。不同作者的开图主线分开管理。字幕自动暂停需要可用的中文字幕。

## 哪些游戏需要申请权限

在「权限提醒」页，优先显示正在运行和手动标记的游戏。不同区服、启动方式和电脑的结果可能不同。

| 模式 | 何时提示 |
| --- | --- |
| 自动（默认） | 检测到游戏以管理员权限运行时。若无法读取权限，显示未知。 |
| 需授权 | 已确认普通热键无效，启动这款游戏就提醒，包括无法读取权限时。 |
| 不提醒 | 该游戏不再弹出授权提示，保留检测统计。 |

检测到游戏高权限运行只表明可能存在权限差异。**热键正常就可以继续使用普通权限。** 统计中「高权限」是检测到管理员权限的进程次数，「检测」只计算能判断权限的游戏进程。同一进程持续被识别时只计一次，重开遥控器或重新启用游戏可能再次计入。数据从升级后开始在本机积累。未逐款进行真机验证。

开启游戏热键、尚未授权时，屏幕顶部的提示约 12 秒后收起，也可点「稍后」。需要时在提示或 B 站书签里点「申请权限」，按 Windows 提示确认。仅提升独立的热键进程，退出遥控器后失效。独占全屏遮挡提示时，可切出游戏查看书签。

## 默认启用的 7 款游戏

| 游戏 | Windows 进程 | 影月月攻略示例 |
| --- | --- | --- |
| 原神 | `YuanShen.exe` / `GenshinImpact.exe` | [浮光鸣召](https://www.bilibili.com/video/BV1uh4y1W7iw/) |
| 崩坏：星穹铁道 | `StarRail.exe` | [仙舟罗浮宝箱全收集](https://www.bilibili.com/video/BV1sz4y1Y7mP/) |
| 明日方舟：终末地 | `Endfield.exe` | [北部禁区一条龙全收集](https://www.bilibili.com/video/BV1PnKL6iEtY/) |
| 绝区零 | `ZenlessZoneZero.exe` | [满分集卡专家](https://www.bilibili.com/video/BV1fuw5z8EfJ/) |
| 崩坏3 | [`BH3.exe`](https://steamdb.info/app/1671200/config/) | [瑞木宝箱全收集](https://www.bilibili.com/video/BV1PemaYoEcN/) |
| 幻塔 | [`QRSL.exe`](https://steamdb.info/patchnotes/16834225/) | [遗迹宝箱全收集（已停更）](https://www.bilibili.com/video/BV1Ji4y1d77w/) |
| 尘白禁区 | [`Game.exe`](https://steamdb.info/app/2668080/config/) | [1.2 版本大地图收集](https://www.bilibili.com/video/BV1oG41117aP/) |

## 另外 21 款预设

预设用于匹配 Windows 游戏本体。参考链接用于核对进程名，各区服、渠道和版本可能有差异。

| 游戏 | Windows 进程 | 文件名参考 |
| --- | --- | --- |
| 鸣潮 | `Client-Win64-Shipping.exe` | [参考](https://steamdb.info/patchnotes/25858448/) |
| 战双帕弥什 | `PGR.exe` | [参考](https://steamdb.info/app/4125930/config/) |
| 明日方舟 | `Arknights.exe` | [参考](https://github.com/MaaAssistantArknights/MaaAssistantArknights/issues/17653) |
| 异环 | `HTGame.exe` | [参考](https://github.com/Jerry12228/TouchUILaunch/blob/master/README.zh-CN.md) |
| 无限暖暖 | `X6Game-Win64-Shipping.exe` | [参考](https://github.com/AliceJump/ok-infinity-nikki) |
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

## 添加其他游戏

打开任务管理器「详细信息」，找出实际游戏的进程文件名。在「游戏」页点「＋ 添加」，填写文件名和游戏名称，在桌面提示中核对后确认。请勿填写路径、命令、启动器或模拟器进程。自定义游戏仅按进程名匹配，同名程序也可能被识别。

## 没有检测到游戏

1. 进入实际游戏窗口，在任务管理器的「详细信息」中核对进程名。仅打开启动器、网页云游戏或安卓模拟器时不会启用。
2. 鸣潮和尘白禁区使用通用进程名。遥控器还会检查游戏窗口标题或安装路径特征，防止误识别其他同名程序。进程名相同但无法确认身份时不会调节音量。
3. 若已检测到游戏却没有热键，检查托盘的「启用游戏热键」和管理员授权。若没有降音，请确认攻略面板已连接、自动降音已开启，且游戏已开始输出声音。
4. 反馈未识别的客户端时，请提供游戏名、区服和进程文件名即可。请勿公开个人安装路径、账号信息或完整进程列表。
