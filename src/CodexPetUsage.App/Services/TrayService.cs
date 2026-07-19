using System.Diagnostics;
using System.Drawing;
using System.IO;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Utilities;
using Forms = System.Windows.Forms;

namespace CodexPetUsage.App.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon notifyIcon;
    private readonly Forms.ToolStripMenuItem startupItem;
    private readonly List<Forms.ToolStripMenuItem> opacityItems = new();
    private readonly Func<AboutInfo> aboutInfoProvider;
    private readonly Icon trayIcon;
    private bool disposed;

    public TrayService(bool startupEnabled, int opacityPercent, Func<AboutInfo> aboutInfoProvider)
    {
        this.aboutInfoProvider = aboutInfoProvider;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(CreateItem("立即刷新", (_, _) => RefreshRequested?.Invoke()));
        menu.Items.Add(CreateItem("重新绑定宠物", (_, _) => RebindRequested?.Invoke()));
        menu.Items.Add(CreateItem("设置 Codex 路径", (_, _) => SelectCodexPath()));
        menu.Items.Add(CreateOpacityMenu(opacityPercent));
        startupItem = new Forms.ToolStripMenuItem("开机自动启动")
        {
            Checked = startupEnabled,
            CheckOnClick = true,
        };
        startupItem.CheckedChanged += (_, _) => StartupChanged?.Invoke(startupItem.Checked);
        menu.Items.Add(startupItem);
        menu.Items.Add(CreateItem("打开日志目录", (_, _) => OpenLogDirectory()));
        menu.Items.Add(CreateItem("关于", (_, _) => ShowAbout()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(CreateItem("退出", (_, _) => ExitRequested?.Invoke()));

        trayIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (Icon)SystemIcons.Information.Clone();
        notifyIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = menu,
            Icon = trayIcon,
            Text = "Codex Pet Usage",
            Visible = true,
        };
        notifyIcon.DoubleClick += (_, _) => RefreshRequested?.Invoke();
    }

    public event Action? RefreshRequested;
    public event Action? RebindRequested;
    public event Action<string>? CodexPathSelected;
    public event Action<int>? OpacityChanged;
    public event Action<bool>? StartupChanged;
    public event Action? ExitRequested;

    public void ShowAlreadyRunningNotice()
    {
        notifyIcon.ShowBalloonTip(
            2500,
            "Codex Pet Usage",
            "程序已在后台运行。",
            Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        notifyIcon.Visible = false;
        notifyIcon.Dispose();
        trayIcon.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Forms.ToolStripMenuItem CreateItem(string text, EventHandler handler)
    {
        var item = new Forms.ToolStripMenuItem(text);
        item.Click += handler;
        return item;
    }

    private Forms.ToolStripMenuItem CreateOpacityMenu(int selectedOpacityPercent)
    {
        var menu = new Forms.ToolStripMenuItem("显示透明度");
        var selected = OverlayAppearance.ClampOpacityPercent(selectedOpacityPercent);
        foreach (var opacityPercent in new[] { 100, 85, 70, 55, 40 })
        {
            var item = new Forms.ToolStripMenuItem($"{opacityPercent}%")
            {
                Checked = opacityPercent == selected,
                Tag = opacityPercent,
            };
            item.Click += OnOpacityItemClicked;
            opacityItems.Add(item);
            menu.DropDownItems.Add(item);
        }

        return menu;
    }

    private void OnOpacityItemClicked(object? sender, EventArgs eventArgs)
    {
        _ = eventArgs;
        if (sender is not Forms.ToolStripMenuItem { Tag: int opacityPercent })
        {
            return;
        }

        foreach (var item in opacityItems)
        {
            item.Checked = ReferenceEquals(item, sender);
        }

        OpacityChanged?.Invoke(opacityPercent);
    }

    private void SelectCodexPath()
    {
        using var dialog = new Forms.OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "Codex command|codex.exe;codex.cmd;codex.bat|All files|*.*",
            Title = "选择 Codex 命令",
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            CodexPathSelected?.Invoke(dialog.FileName);
        }
    }

    private static void OpenLogDirectory()
    {
        Directory.CreateDirectory(Logger.LogDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            ArgumentList = { Logger.LogDirectory },
            UseShellExecute = true,
        });
    }

    private void ShowAbout()
    {
        var info = aboutInfoProvider();
        var stateText = info.ConnectionState switch
        {
            RateLimitConnectionState.Connected => "已连接",
            RateLimitConnectionState.Connecting => "连接中",
            RateLimitConnectionState.NotLoggedIn => "未登录",
            RateLimitConnectionState.NoData => "暂无数据",
            _ => "未连接",
        };
        var windowText = info.WindowDurationMinutes is null ? "—" : $"{info.WindowDurationMinutes} 分钟";
        var updateText = info.LastSuccessfulUpdateUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "—";
        var message = $"Codex Pet Usage {info.Version}\n\n" +
            "非官方社区工具，与 OpenAI 无隶属或背书关系。\n" +
            "https://github.com/pp8zheng/codex-pet-usage\n\n" +
            $"App Server：{stateText}\n周窗口：{windowText}\n最后更新：{updateText}";
        Forms.MessageBox.Show(
            message,
            "关于 Codex Pet Usage",
            Forms.MessageBoxButtons.OK,
            Forms.MessageBoxIcon.Information);
    }
}
