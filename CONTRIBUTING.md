# 开发与测试

## 构建

先安装 [README 中的构建依赖](README.md#从源码构建)。运行普通权限的 Windows PowerShell 5.1 或 PowerShell 7。构建脚本优先从 Visual Studio 安装记录查找 MSBuild，再从 Windows Kits 查找支持的最新 `Windows.winmd`。自定义安装可传入 `-MSBuild` 和 `-WindowsMetadata` 的完整文件路径。

```powershell
.\build.ps1
.\build.ps1 -Configuration Debug
```

## 自动化测试

基础测试还需要 Node.js 22 或 24。它们使用合成数据、模拟音频通道和临时存档，不需要 B 站登录、游戏进程或管理员权限。

```powershell
.\build.ps1 -Test
```

完整测试另需 npm 及本机安装的 Chrome 或 Edge。首次安装测试依赖需要访问 npm 仓库。测试在独立的无头浏览器上下文中运行，拦截测试页面的全部网络请求。可以通过环境变量 `TEST_BROWSER` 选择 `chrome` 或 `msedge`。

```powershell
npm ci --prefix tests --ignore-scripts --no-audit --no-fund
.\build.ps1 -BrowserTest
.\tools\verify.ps1
```

`-BrowserTest` 包含基础测试。测试程序和界面截图在 `artifacts\tests\Release`。文档示例图来自 `singleScreen.png`。预览图请仅使用合成数据，禁止用带个人记录的实机截图替换。

`tools\verify.ps1` 检查构建目录、四个嵌入资源、常见隐私文件和部分凭据格式。它在 Git 工作区检查已纳入版本控制的文件，否则检查源码目录。请同时人工审查 `git diff --cached`，检查器不能识别全部敏感数据。GitHub Actions 只执行构建、隔离测试和检查，不自动发布。

## 代码位置

| 路径 | 职责 |
| --- | --- |
| `src/App.cs`、`Desktop.cs` | 进程启动、系统热键、托盘和独立面板 |
| `src/Hotkeys.cs`、`KeyboardProfile.cs`、`HotkeyDialog.cs` | 键盘识别、快捷键方案、按键录入和热键进程同步 |
| `src/Shortcuts.cs`、`IntegrationUi.cs`、`Updates.cs` | 快捷方式备份与还原、启动权限、插件设置和正式版检查 |
| `src/Games.cs`、`GameList.cs` | 游戏进程、标题别名、音量恢复文件名及名单查询窗口 |
| `src/Player.cs`、`Screens.cs` | Windows 媒体会话、窗口操作与双屏移动 |
| `src/Support.cs`、`Permissions.cs` | 名单校验与持久化、游戏进程权限检测、统计及授权提示 |
| `src/Overlay.cs`、`OverlayUi.cs` | 单屏攻略小窗、视频区域、位置偏好与快捷键 |
| `src/PageLink.cs`、`Guide.cs` | 本机连接校验、进度同步、主窗口和播放页命令 |
| `src/PanelScripts.cs`、`src/Panel/` | 内嵌界面、样式、字幕时间轴和指令判断 |
| `src/Catalog.cs`、`Storage.cs` | 攻略识别、分组、归档、备份与恢复 |
| `src/AudioInterop.cs`、`GameVolume.cs`、`SoundUi.cs` | 游戏音频会话、音量恢复及状态通知 |
| `tools/MakeIcon.cs` | 自制图标生成源码，生成的 `src/remote.ico` 随源码提交 |
| `tests/` | 合成测试数据、C# 回归测试、字幕和浏览器测试 |

## 提交前

- 修改字幕判断时，同时补一条应触发和一条不应触发的用例。请使用自写短句，不要提交整段字幕。
- 修改存档时验证既有数据的迁移、撤销、备份恢复和用户手动定位点。不要把个人数据目录、真实视频记录或绝对路径放进测试。
- 修改权限、联网行为、日志或本地数据时，更新 [安全说明](SECURITY.md)。不在页面中执行从网络或用户目录加载的脚本。
- 真机验收需要另行检查 Windows 授权同意与取消、游戏前台切换、后台播放控制、双屏、音量恢复，以及退出客户端后的端口关闭。自动化测试不覆盖所有驱动、客户端版本和实际桌面环境。

## 发布准备

从干净检出构建，测试通过后核对程序版本和嵌入资源。需要输出 SHA-256 时可单独运行 `.\tools\verify.ps1 -ShowFileHash`。发布附件建议仅包含 `artifacts\Release` 中的 EXE、`LICENSE`、`SECURITY.md` 及 `docs/usage.md`。不要打包整个开发目录，也不要提交签名证书或私钥。
