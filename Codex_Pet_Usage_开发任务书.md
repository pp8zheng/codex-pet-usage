# Codex Pet Usage 开发任务书

> 交给 Codex 直接执行。目标是完成开发、测试、打包，并发布到 GitHub。不要只输出方案或示例代码，应在当前仓库中创建可运行项目并交付 Release。

## 1. 项目概述

项目名称：**Codex Pet Usage**  
建议仓库名：`codex-pet-usage`  
目标平台：Windows 11 x64  
开发技术：C#、.NET 8、WPF  
开源许可证：MIT

本项目是一个非官方的 Windows 小工具，在 ChatGPT/Codex 桌面宠物正下方显示 Codex 周额度剩余比例和距离重置的时间。

唯一主界面内容：

```text
63%｜4天12时
```

含义：

- `63%`：本周额度剩余百分比；
- `4天12时`：距离该额度窗口重置的剩余时间；
- 使用全角竖线 `｜`；
- 不显示“剩余”“重置”“Codex”等其他文字；
- 始终保持单行、居中、极简。

## 2. 核心目标

1. 用量条自动显示在桌面宠物下方，并随宠物移动。
2. 宠物隐藏、最小化或被关闭时，用量条同步隐藏。
3. 宠物重新出现或窗口被重新创建后，自动重新绑定。
4. 通过本机 `codex app-server` 读取 ChatGPT/Codex rate limits。
5. 不创建 Codex thread，不启动 turn，不发送提示词，不调用模型推理。
6. 用量变化后自动刷新；倒计时由本机计算。
7. 软件后台运行，不显示独立任务栏按钮。
8. 完成 GitHub 仓库、自动构建和 Windows Release 发布。

## 3. 明确不做的内容

首个版本不要加入以下功能：

- 不修改 ChatGPT/Codex 安装文件；
- 不注入 DLL、JavaScript 或前端代码；
- 不修改桌面宠物素材；
- 不截图识别用量；
- 不自动点击账户菜单；
- 不调用模型查询用量；
- 不做复杂设置窗口；
- 不做图表、历史曲线或额度预测；
- 不显示五小时额度等其他窗口，首版只显示周额度；
- 不依赖服务器、数据库或云端中转；
- 不收集账号、邮箱、Token、提示词或聊天内容。

## 4. 技术架构

建议解决方案结构：

```text
CodexPetUsage.sln
src/
  CodexPetUsage.App/
    App.xaml
    App.xaml.cs
    OverlayWindow.xaml
    OverlayWindow.xaml.cs
    Services/
      AppServerClient.cs
      RateLimitService.cs
      PetWindowLocator.cs
      PetWindowTracker.cs
      StartupService.cs
      TrayService.cs
      SettingsService.cs
      SingleInstanceService.cs
    Models/
      RateLimitSnapshot.cs
      AppSettings.cs
    Native/
      NativeMethods.cs
      WindowInfo.cs
    Utilities/
      TimeFormatter.cs
      Logger.cs
      PathResolver.cs
  CodexPetUsage.WindowProbe/
    Program.cs
    WindowEnumerator.cs
    EventWatcher.cs
tests/
  CodexPetUsage.Tests/
.github/
  workflows/
    build.yml
    release.yml
assets/
  app-icon.ico
  screenshots/
docs/
  troubleshooting.md
README.md
README.en.md
LICENSE
NOTICE.md
PRIVACY.md
SECURITY.md
CHANGELOG.md
Directory.Build.props
.gitignore
```

原则：

- UI、窗口跟踪、App Server 通信相互解耦；
- 所有外部数据解析均允许出现未知字段；
- 不把窗口类名、进程名、安装路径写死为唯一判断条件；
- 所有后台任务支持取消和异常恢复；
- 应用退出时必须释放 WinEventHook、进程、管道和托盘图标。

## 5. 第一阶段：先确认宠物窗口结构

ChatGPT 桌面宠物的窗口类名和实现细节不是稳定公开接口，禁止直接假设窗口类名。先创建 `CodexPetUsage.WindowProbe` 诊断程序，在当前 Windows 11 电脑上完成实测。

### 5.1 WindowProbe 输出内容

枚举所有顶层窗口，并记录：

- HWND；
- PID；
- 进程名；
- 进程路径；
- Windows Package Family Name，能读取时记录；
- 窗口标题；
- 窗口类名；
- 窗口矩形；
- 可见状态；
- 是否 cloaked；
- owner HWND；
- `GWL_STYLE`；
- `GWL_EXSTYLE`；
- 是否 topmost；
- 是否 layered；
- 是否 tool window；
- 是否出现在任务栏；
- DPI 和显示器编号。

输出到：

```text
%LOCALAPPDATA%\CodexPetUsage\logs\window-probe.json
```

### 5.2 实测流程

1. 启动 ChatGPT 桌面软件并唤醒宠物；
2. 运行 WindowProbe；
3. 拖动宠物三次；
4. 使用 `SetWinEventHook` 监听窗口位置、显示、隐藏和销毁事件；
5. 确认哪个 HWND 的矩形随宠物同步变化；
6. 将确认结果记录到 `docs/window-detection-notes.md`；
7. 如果宠物不是独立顶层窗口，记录真实结构并改用可靠的父窗口或可访问性节点定位。

### 5.3 必须保留的兜底绑定方式

自动识别失败时，提供托盘菜单：

```text
重新绑定宠物
```

点击后：

1. 鼠标指针变为十字选择状态；
2. 用户点击宠物一次；
3. 使用 `WindowFromPoint` 获取窗口；
4. 必要时沿父窗口和 owner 链查找真实目标；
5. 校验目标窗口属于 ChatGPT/Codex 进程树或应用包；
6. 保存窗口指纹，不保存 HWND；
7. 立即开始跟随。

窗口指纹可包含：

- 进程路径或 Package Family Name；
- 窗口类名；
- owner 特征；
- style/exstyle；
-合理的宽高范围；
- 相对显示器和 DPI 特征。

HWND 每次运行可能变化，不得持久化为固定绑定值。

## 6. 宠物窗口识别规则

自动识别采用多条件评分，不采用单一类名判断。

候选条件：

- 属于 ChatGPT/Codex 主进程、子进程或同一应用包；
- 可见的顶层或 owner 浮层窗口；
- 无标准标题栏；
- 不显示在任务栏；
- 尺寸明显小于主窗口；
- 具有 layered、tool window 或 topmost 等浮层特征之一；
- 移动事件与用户拖动宠物行为一致；
- 排除主窗口、菜单、提示框、通知窗口和普通弹窗。

识别过程：

1. 首次扫描全部候选；
2. 监听 `EVENT_OBJECT_LOCATIONCHANGE`；
3. 对最近发生小窗口移动的候选提高评分；
4. 记录连续位置变化，确认后绑定；
5. 目标销毁后自动重新扫描；
6. 多候选无法确定时，不要错误绑定，提示用户手动绑定。

## 7. 用量条窗口

### 7.1 外观

默认视觉要求：

```text
63%｜4天12时
```

建议尺寸：

- 高度：24 px；
- 最小宽度：96 px；
- 最大宽度：130 px；
- 水平内边距：8 px；
- 垂直内边距：2 px；
- 圆角：7 px；
- 字体：`Segoe UI`，中文回退到 `Microsoft YaHei UI`；
- 字号：12 px；
- 字重：SemiBold；
- 文字颜色：`#FFFFFF`；
- 背景：默认约 85% 不透明度的深色中性背景，可从系统托盘调整为 40% 至 100% 并持久化；
- 边框：1 px、低对比度浅色；
- 不显示图标、进度条、阴影动画或闪烁效果。

需在浅色、深色和复杂桌面背景下保持可读性。

### 7.2 位置

- 用量条位于宠物窗口下方；
- 与宠物底部间距默认 4 px；
- 水平方向以宠物中心对齐；
- 如果下方超出当前显示器工作区，则自动显示到宠物上方；
- 如果左右超出显示器工作区，则限制在工作区内部；
- 支持 100%、125%、150%、175%、200% DPI；
- 跨显示器拖动时立即重新计算 DPI 和边界。

位置计算：

```text
overlayX = petLeft + (petWidth - overlayWidth) / 2
overlayY = petBottom + gap
```

下方空间不足时：

```text
overlayY = petTop - overlayHeight - gap
```

### 7.3 窗口行为

用量条必须：

- 无边框；
- 无标题栏；
- 不进入 Alt+Tab；
- 不显示任务栏按钮；
- 不抢占键盘焦点；
- 不激活前台窗口；
- 默认鼠标穿透；
- 与宠物保持相同的显示层级或紧邻其下的 topmost 层级；
- 不阻挡宠物拖动；
- 不影响其他软件点击；
- 宠物隐藏、销毁或长时间不可见时同步隐藏。

使用 Win32 扩展样式时，评估并正确组合：

```text
WS_EX_TOOLWINDOW
WS_EX_NOACTIVATE
WS_EX_TRANSPARENT
```

不要依赖高频截图或 10 ms 级无限轮询。

## 8. 宠物跟随机制

优先使用事件驱动：

```text
SetWinEventHook
EVENT_OBJECT_LOCATIONCHANGE
EVENT_OBJECT_SHOW
EVENT_OBJECT_HIDE
EVENT_OBJECT_DESTROY
EVENT_SYSTEM_MOVESIZESTART
EVENT_SYSTEM_MOVESIZEEND
```

规则：

- 收到宠物位置变化事件后立即调用 `SetWindowPos` 更新用量条位置；
- 拖动期间可使用 16～33 ms 的节流更新，避免抖动；
- 非拖动状态不进行高频轮询；
- 每 2 秒进行一次低成本存活检查，仅用于处理漏报事件；
- 目标 HWND 失效后，隐藏用量条并开始重新识别；
- 重新识别采用指数退避，避免持续占用 CPU。

性能目标：

- 拖动跟随视觉延迟不高于 100 ms；
- 空闲 CPU 平均占用低于 0.5%；
- 正常内存占用尽量控制在 100 MB 以内。

## 9. Codex App Server 通信

### 9.1 启动方式

默认启动本机进程：

```powershell
codex app-server
```

使用默认 `stdio` 传输，通过换行分隔 JSON（JSONL）通信。不要使用实验性 WebSocket。

启动参数：

- `UseShellExecute = false`；
- 重定向标准输入；
- 重定向标准输出；
- 重定向标准错误；
- 不显示控制台窗口；
- 应用退出时终止由本应用启动的 App Server 子进程。

### 9.2 Codex 命令定位

依次尝试：

1. 用户设置中的自定义路径；
2. `where.exe codex`；
3. 常见用户级安装目录；
4. 从当前环境变量 `PATH` 解析。

不要写死唯一安装路径。

未找到时，显示：

```text
—%｜未连接
```

并在托盘菜单提供：

```text
设置 Codex 路径
```

### 9.3 初始化握手

建立连接后先发送：

```json
{
  "method": "initialize",
  "id": 1,
  "params": {
    "clientInfo": {
      "name": "codex_pet_usage",
      "title": "Codex Pet Usage",
      "version": "0.1.0"
    }
  }
}
```

收到成功响应后发送：

```json
{
  "method": "initialized",
  "params": {}
}
```

初始化完成前不得发送其他方法。

### 9.4 账户状态

调用：

```json
{
  "method": "account/read",
  "id": 2,
  "params": {
    "refreshToken": false
  }
}
```

优先复用 Codex 已有的 ChatGPT managed authentication。不得直接读取、打印或保存访问令牌。

未登录时：

- 用量条显示 `—%｜未登录`；
- 托盘菜单提供“登录 Codex”；
- 可调用官方 `account/login/start` 浏览器登录或设备码登录；
- 登录完成后重新读取 rate limits；
- 日志中不得记录认证 URL 中的敏感查询参数。

### 9.5 读取额度

发送：

```json
{
  "method": "account/rateLimits/read",
  "id": 3
}
```

监听：

```text
account/rateLimits/updated
```

只允许使用以下账户类方法：

```text
initialize
initialized
account/read
account/login/start
account/login/completed
account/updated
account/rateLimits/read
account/rateLimits/updated
```

严禁调用：

```text
thread/start
thread/resume
turn/start
turn/steer
任何模型或对话方法
```

因此，本工具不创建模型推理任务，不发送提示词，不消耗 Codex 模型 Token。读取账户限额仍可能产生少量普通网络流量。

## 10. 周额度选择算法

App Server 可能返回：

- `rateLimits`；
- `rateLimitsByLimitId`；
- 每个 bucket 的 `primary`；
- 每个 bucket 的 `secondary`；
- 不同版本可能增加未知字段。

不得假设周额度永远位于固定的 `primary` 或 `secondary`。

### 10.1 候选窗口提取

从以下位置收集所有非空窗口：

1. `rateLimitsByLimitId[*].primary`；
2. `rateLimitsByLimitId[*].secondary`；
3. `rateLimits.primary`；
4. `rateLimits.secondary`。

每个候选至少包含：

```text
usedPercent
windowDurationMins
resetsAt
limitId
limitName
sourcePath
```

### 10.2 选择规则

优先选择一周窗口：

```text
目标时长 = 10080 分钟
```

算法：

1. 排除缺少 `usedPercent`、`windowDurationMins` 或 `resetsAt` 的候选；
2. 优先选择 `windowDurationMins` 位于 9000～11000 分钟的候选；
3. 多个候选时，选择与 10080 分钟差值最小者；
4. 差值相同时，优先 `limitId = codex`；
5. 再相同时，优先 `limitName` 包含 weekly/week/周的候选；
6. 找不到接近一周的窗口时，选择持续时间最长的候选，但在日志中标记 `weekly-window-fallback`；
7. 完全没有有效候选时显示 `—%｜暂无数据`。

将最终选中的 `limitId`、路径和窗口时长写入调试日志，便于后续适配接口变化。

## 11. 显示数据计算

### 11.1 剩余百分比

```text
remainingPercent = round(100 - usedPercent)
remainingPercent = clamp(remainingPercent, 0, 100)
```

显示整数，不显示小数：

```text
63%
```

### 11.2 距离重置时间

```text
remaining = resetsAt - 当前 UTC 时间
```

格式规则：

| 剩余时间 | 显示格式 | 示例 |
|---|---|---|
| 大于等于 1 天 | `D天H时` | `4天12时` |
| 小于 1 天且大于等于 1 小时 | `H时M分` | `8时25分` |
| 小于 1 小时且大于 0 | `M分` | `36分` |
| 已到重置时间但数据未更新 | `刷新中` | `63%｜刷新中` |

天数和小时使用向下取整；分钟只在不足一天时显示。避免倒计时在短时间内反复跳动。

最终文本：

```text
{remainingPercent}%｜{remainingTimeText}
```

示例：

```text
63%｜4天12时
```

## 12. 自动刷新规则

采用事件通知、定时校验和本地倒计时三级机制：

1. 收到 `account/rateLimits/updated` 后立即重新计算并刷新；
2. 每 1 分钟调用一次 `account/rateLimits/read` 作为兜底；
3. 每 10 分钟仅在本地更新倒计时，不发网络请求；
4. 电脑从睡眠恢复后立即读取一次；
5. 网络恢复后立即读取一次；
6. 到达 `resetsAt` 后立即读取一次；
7. 失败重试采用 5 秒、15 秒、30 秒、60 秒、5 分钟的退避策略；
8. 连续失败时保留最后成功数据，但不要伪装为最新数据。

离线且存在缓存时可继续显示缓存值，托盘详情中注明最后更新时间。主用量条仍保持单行，不增加状态图标。

## 13. 本地缓存与设置

目录：

```text
%LOCALAPPDATA%\CodexPetUsage\
```

文件：

```text
settings.json
cache.json
logs\app-YYYYMMDD.log
```

`settings.json` 建议字段：

```json
{
  "codexExecutablePath": null,
  "startWithWindows": true,
  "overlayGapPx": 4,
  "overlayOpacityPercent": 85,
  "manualPetFingerprint": null,
  "lastMonitorDeviceName": null,
  "logLevel": "Information"
}
```

缓存只能保存：

- 剩余比例；
- 窗口时长；
- 重置时间；
- 最后成功更新时间；
- 被选中的 limitId 和 sourcePath。

不得保存：

- access token；
- refresh token；
- cookies；
- 邮箱；
- 聊天内容；
- 提示词；
- App Server 原始完整响应。

## 14. 系统托盘

应用默认只显示宠物下方用量条和系统托盘图标，不显示普通主窗口。

托盘右键菜单保持精简：

```text
立即刷新
重新绑定宠物
设置 Codex 路径
开机自动启动  ✓
打开日志目录
关于
退出
```

“关于”内容包含：

- 软件版本；
- GitHub 仓库；
- 非官方工具声明；
- 当前 App Server 连接状态；
- 当前周窗口时长；
- 最后成功更新时间。

## 15. 开机启动与单实例

- 默认安装版可勾选开机启动；
- 便携版首次运行不强制写入开机启动；
- 使用当前用户范围的启动项，不请求管理员权限；
- 使用命名 Mutex 保证单实例；
- 第二个实例启动时通知已有实例并退出；
- 卸载或关闭开机启动时清理相应启动项。

## 16. 异常状态显示

仍保持单行：

| 状态 | 显示文本 |
|---|---|
| 正常 | `63%｜4天12时` |
| 正在连接 | `—%｜连接中` |
| 未找到 Codex | `—%｜未连接` |
| 未登录 | `—%｜未登录` |
| 没有周额度数据 | `—%｜暂无数据` |
| 重置时间已到 | `63%｜刷新中` |

异常详细信息仅写入日志和托盘“关于”，不在宠物下方展开。

## 17. 日志与隐私

使用滚动文本日志：

- 单文件最大 5 MB；
- 最多保留 7 天；
- 默认 Information；
- Release 版本不记录 App Server 全量原始 JSON；
- 对认证 URL、账号标识和潜在 Token 进行脱敏；
- 提供“打开日志目录”；
- 不上传遥测；
- 不接入第三方统计 SDK；
- 不自动发送错误报告。

`PRIVACY.md` 明确说明：

```text
本工具在用户本机运行，不收集、不上传、不出售任何个人数据。
```

## 18. 测试要求

### 18.1 单元测试

至少覆盖：

- 剩余百分比计算；
- 百分比上下限；
- `D天H时` 格式；
- `H时M分` 格式；
- `M分` 格式；
- reset 已过期；
- 时区和夏令时不影响 Unix 时间差计算；
- 周额度候选选择；
- `primary`、`secondary` 和多 bucket 兼容；
- 缺失字段和未知字段；
- 1 分钟刷新节流；
- 10 分钟倒计时显示节流；
- 缓存读写损坏恢复。

### 18.2 App Server 集成测试

使用可替换的 `IAppServerTransport`，创建假 JSONL 服务，测试：

- 初始化握手；
- 初始化完成前禁止读取额度；
- rateLimits/read 正常响应；
- rateLimits/updated 通知；
- 错误响应；
- 子进程意外退出；
- 自动重连；
- 非法 JSON 行；
- stdout 与 stderr 分离；
- 请求 ID 匹配；
- 超时和取消。

### 18.3 窗口跟随测试

至少人工验证：

- 宠物在主显示器移动；
- 宠物跨显示器移动；
- 100%、125%、150%、200% DPI；
- 宠物靠近屏幕底部；
- 宠物靠近左右边缘；
- 唤醒宠物；
- Tuck Away Pet；
- ChatGPT 软件关闭再打开；
- 宠物窗口 HWND 被重建；
- Windows 睡眠和恢复；
- 切换虚拟桌面；
- 多显示器拔插；
- 全屏应用上方显示行为；
- 用量条不抢焦点、不阻挡鼠标。

## 19. 验收标准

全部满足后才算完成：

- [ ] 启动后可自动找到桌面宠物；
- [ ] 自动识别失败时可以手动点击绑定；
- [ ] 用量条严格显示为 `63%｜4天12时` 这类单行格式；
- [ ] 用量条位于宠物正下方并水平居中；
- [ ] 拖动宠物时跟随延迟不高于 100 ms；
- [ ] 宠物隐藏时用量条同步隐藏；
- [ ] 宠物重新出现时自动恢复；
- [ ] 跨显示器和不同 DPI 下位置正确；
- [ ] 能读取 App Server 周额度；
- [ ] 能监听额度更新通知；
- [ ] 每 1 分钟自动校验；
- [ ] 剩余时间每 10 分钟在本机更新；
- [ ] 不调用 thread、turn 或模型推理接口；
- [ ] 不保存认证 Token；
- [ ] 不显示任务栏按钮；
- [ ] 单实例运行；
- [ ] 可选开机启动；
- [ ] 空闲 CPU 平均低于 0.5%；
- [ ] Release 包可在干净的 Windows 11 x64 环境运行；
- [ ] GitHub Actions 构建成功；
- [ ] GitHub Release 包含可下载程序、校验值和使用说明。

## 20. 打包方式

发布目标：

```text
win-x64
self-contained
single-file
Release
```

建议命令：

```powershell
dotnet publish src/CodexPetUsage.App/CodexPetUsage.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=None `
  -p:DebugSymbols=false
```

Release 文件：

```text
CodexPetUsage-v0.1.0-win-x64.zip
SHA256SUMS.txt
```

压缩包至少包含：

```text
CodexPetUsage.exe
README.txt
LICENSE
```

不要将官方 Codex 宠物图片、OpenAI Logo 或 ChatGPT Logo打包进项目。应用图标使用中性的百分比或状态牌图形。

## 21. GitHub Actions

### 21.1 build.yml

触发条件：

```text
push
pull_request
```

步骤：

1. checkout；
2. 安装 .NET 8 SDK；
3. restore；
4. build Release；
5. test；
6. publish win-x64；
7. 上传构建 artifact。

### 21.2 release.yml

触发条件：

```text
push tag: v*
```

步骤：

1. 执行完整测试；
2. 发布 self-contained single-file；
3. 生成 ZIP；
4. 计算 SHA-256；
5. 根据 `CHANGELOG.md` 生成 Release Notes；
6. 创建 GitHub Release；
7. 上传 ZIP 和 `SHA256SUMS.txt`。

无代码签名证书时，在 README 中明确说明 Windows SmartScreen 可能提示“未知发布者”，不得声称已签名。

## 22. README 要求

README 首页必须包含：

1. 一句话说明：

```text
在 ChatGPT/Codex 桌面宠物下方显示周额度和重置倒计时。
```

2. 效果示意：

```text
      [Codex Pet]
     63%｜4天12时
```

3. 功能特点；
4. 系统要求；
5. 安装方式；
6. 首次运行和宠物绑定；
7. Codex 命令找不到时的处理；
8. 常见问题；
9. 隐私说明；
10. 构建方法；
11. 开源许可证；
12. 非官方声明。

非官方声明：

```text
Codex Pet Usage is an unofficial community project and is not affiliated with or endorsed by OpenAI.
ChatGPT, Codex, and OpenAI are trademarks of their respective owner.
```

## 23. GitHub 发布前检查

- [ ] 删除调试账号信息、绝对路径和本机用户名；
- [ ] 删除测试 Token 和原始认证响应；
- [ ] 检查日志脱敏；
- [ ] 检查 MIT LICENSE 年份和作者；
- [ ] README 截图不暴露聊天内容和账号信息；
- [ ] 不包含官方宠物素材；
- [ ] Release 在干净虚拟机中测试；
- [ ] 验证卸载或删除后无残留后台进程；
- [ ] 校验 ZIP 的 SHA-256；
- [ ] 创建 `v0.1.0` 标签并发布 Release。

## 24. Codex 执行顺序

严格按顺序执行：

### 阶段 A：仓库初始化

1. 建立解决方案和目录结构；
2. 创建 MIT License、README、隐私文件和基础工作流；
3. 提交 `chore: initialize repository`。

### 阶段 B：窗口探测

1. 完成 WindowProbe；
2. 在本机唤醒并拖动宠物；
3. 记录真实窗口结构；
4. 确定自动识别策略；
5. 提交 `feat: add pet window diagnostics`。

### 阶段 C：静态覆盖层

1. 建立透明无激活窗口；
2. 先固定显示模拟文本 `63%｜4天12时`；
3. 完成宠物绑定、跟随、隐藏和重建；
4. 完成 DPI 与边界处理；
5. 提交 `feat: attach usage overlay to pet`。

### 阶段 D：App Server

1. 完成 Codex 路径发现；
2. 完成 JSONL 进程通信；
3. 完成 initialize/initialized；
4. 完成 account/read；
5. 完成 rateLimits/read 和 updated；
6. 严格禁止 thread/turn 调用；
7. 提交 `feat: read Codex rate limits`。

### 阶段 E：数据与异常

1. 完成周窗口选择；
2. 完成百分比与倒计时格式；
3. 完成缓存、重连、睡眠恢复和异常状态；
4. 完成托盘菜单；
5. 提交 `feat: add resilient refresh and tray controls`。

### 阶段 F：测试和发布

1. 补齐单元测试和集成测试；
2. 执行人工窗口测试；
3. 优化 CPU 和内存；
4. 完成 GitHub Actions；
5. 发布 `v0.1.0`；
6. 在最终回复中提供仓库地址、Release 地址、测试结果和已知限制。

## 25. 最终交付要求

Codex 最终不能只回复“已完成”，必须提供：

```text
1. GitHub 仓库地址
2. v0.1.0 Release 下载地址
3. 构建与测试结果
4. 宠物窗口实际识别方式
5. App Server 实际返回的周额度字段路径
6. 是否存在需要用户手动绑定的情况
7. 当前已知限制
8. 下一版本建议
```

如果 GitHub 尚未登录或没有推送权限：

1. 仍需完成本地仓库、全部提交和 Release 文件；
2. 不得伪造 GitHub 地址；
3. 明确列出只需用户完成的登录或授权步骤；
4. 用户授权后再执行推送和发布。

## 26. 官方技术依据

开发时以当前安装版本生成的 Schema 和 OpenAI 官方文档为准：

- Codex App Server：`https://learn.chatgpt.com/docs/app-server`
- ChatGPT/Codex Pets：`https://learn.chatgpt.com/docs/pets`
- Windows 桌面应用：`https://learn.chatgpt.com/docs/windows/windows-app`
- OpenAI Codex 开源仓库：`https://github.com/openai/codex`

关键依据：

- `codex app-server` 默认使用 stdio JSONL；
- 连接后必须先发送 `initialize`，再发送 `initialized`；
- `account/rateLimits/read` 用于读取 ChatGPT rate limits；
- `account/rateLimits/updated` 在额度变化时通知客户端；
- `usedPercent` 表示已使用比例；
- `windowDurationMins` 表示额度窗口长度；
- `resetsAt` 是下一次重置的 Unix 秒时间戳；
- 桌面宠物是可浮在其他应用窗口上方的浮层，位置会在重新打开应用后保留。

---

项目首版的判断标准只有一个：**用户在桌面上看到 Codex 宠物时，宠物下面应稳定、低占用地显示类似 `63%｜4天12时` 的实时周额度信息。**
