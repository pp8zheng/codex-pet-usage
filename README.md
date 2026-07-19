# Codex Pet Usage

在 ChatGPT/Codex 桌面宠物下方显示周额度和重置倒计时。

```text
      [Codex Pet]
     63%｜4天12时
```

Codex Pet Usage 是一个非官方 Windows 小工具。它在本机运行，通过
`codex app-server` 读取账号限额，不创建 Codex 任务、不发送提示词，也不调用模型推理。

## 功能

- 自动识别 ChatGPT/Codex 桌面宠物，并在正下方显示周额度。
- 宠物移动、隐藏、销毁和重建时自动跟随或重新绑定。
- 自动识别失败时，可从托盘选择“重新绑定宠物”并点击宠物。
- 支持多显示器和每显示器 DPI，靠近屏幕边缘时自动调整位置。
- 监听额度更新，每 1 分钟校验一次；倒计时每 10 分钟在本机更新。
- 可从系统托盘将显示条背景透明度调整为 40% 至 100%，设置自动保存。
- 不显示任务栏按钮，不抢焦点，默认鼠标穿透。
- 无遥测、无广告、无服务器、无数据库。

## 系统要求

- Windows 11 x64。
- ChatGPT/Codex Windows 桌面应用和可用的桌面宠物。
- 已安装并登录 Codex CLI。发布包自带 .NET 运行时。

## 安装

从 [Releases](https://github.com/pp8zheng/codex-pet-usage/releases) 下载
`CodexPetUsage-v0.1.1-win-x64.zip`，解压后运行 `CodexPetUsage.exe`。

当前版本未使用代码签名证书，Windows SmartScreen 可能显示“未知发布者”。请只从本仓库
Release 下载，并用 `SHA256SUMS.txt` 校验文件。

## 首次运行与绑定

启动后程序进入系统托盘并自动扫描宠物窗口。识别成功时用量条自动出现。若未出现，右键
托盘图标，选择“重新绑定宠物”，然后单击宠物一次。程序只保存窗口指纹，不保存易变化的
HWND。

## 找不到 Codex

主用量条显示 `—%｜未连接` 时，请确认 PowerShell 中 `codex --version` 可执行。也可从托盘
选择“设置 Codex 路径”，指定本机 `codex.exe`。详细排查见
[`docs/troubleshooting.md`](docs/troubleshooting.md)。

## 常见问题

**会消耗 Codex Token 吗？**  不会。即使每分钟校验，程序也只允许初始化、账号状态和限额读取相关方法，代码中
没有 thread/turn 请求，不会调用模型推理。

**为什么显示 `—%｜暂无数据`？**  App Server 没有返回包含有效时长和重置时间的限额窗口。
程序不会把五小时窗口冒充为周窗口。

**为什么需要手动绑定？**  桌面宠物窗口结构不是稳定公开接口。自动评分无法唯一确定目标时，
程序选择不误绑。

## 隐私

本工具在用户本机运行，不收集、不上传、不出售任何个人数据。详见
[`PRIVACY.md`](PRIVACY.md)。

## 构建

```powershell
dotnet restore CodexPetUsage.sln
dotnet build CodexPetUsage.sln -c Release --no-restore
dotnet test tests/CodexPetUsage.Tests/CodexPetUsage.Tests.csproj -c Release --no-build
dotnet publish src/CodexPetUsage.App/CodexPetUsage.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## 许可证与声明

[MIT](LICENSE)

Codex Pet Usage is an unofficial community project and is not affiliated with or endorsed by OpenAI.
ChatGPT, Codex, and OpenAI are trademarks of their respective owner.
