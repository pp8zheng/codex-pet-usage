# 故障排查

## 用量条没有出现

1. 确认 ChatGPT/Codex 桌面宠物当前可见。
2. 右键托盘图标，选择“重新绑定宠物”。
3. 鼠标变为十字后单击宠物，不要单击主窗口或菜单。
4. 打开 `%LOCALAPPDATA%\CodexPetUsage\logs` 查看最新日志。

如果候选窗口分数接近，程序不会自动选择，以避免把菜单或通知错误识别为宠物。

## 显示未连接

在 PowerShell 执行：

```powershell
codex --version
```

若命令不存在，请安装 Codex CLI或从托盘“设置 Codex 路径”选择 `codex.exe`。

## 显示未登录

先在 Codex CLI 或 Codex 桌面应用完成 ChatGPT 登录，然后点击托盘“立即刷新”。本工具不会
读取或保存登录 Token。

## 显示暂无数据

这表示 App Server 没有返回可用的周窗口。日志只记录被选中候选的 limitId、字段路径和窗口
时长，不记录完整响应。

## 位置或 DPI 不正确

重新绑定宠物后再次拖动到目标显示器。如问题仍存在，请附上 `window-probe.json` 中已脱敏的
目标窗口条目、Windows 缩放比例和显示器排列；不要提交账号日志或认证 URL。

## 退出后仍有进程

从托盘选择“退出”。程序会释放 WinEventHook、托盘图标和由它启动的 App Server 子进程。
若直接强制结束进程，子进程由 Windows Job Object 或主进程清理逻辑回收。

