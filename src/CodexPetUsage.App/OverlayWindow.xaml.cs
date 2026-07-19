using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CodexPetUsage.App.Native;
using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.App;

public partial class OverlayWindow : Window
{
    private readonly int gapPixels;
    private IntPtr windowHandle;

    public OverlayWindow(int gapPixels, int backgroundOpacityPercent)
    {
        this.gapPixels = Math.Clamp(gapPixels, 0, 32);
        InitializeComponent();
        SetBackgroundOpacity(backgroundOpacityPercent);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        windowHandle = new WindowInteropHelper(this).Handle;
        var extendedStyle = NativeMethods.GetWindowExtendedStyle(windowHandle);
        extendedStyle |= NativeMethods.WsExToolWindow |
            NativeMethods.WsExNoActivate |
            NativeMethods.WsExTransparent;
        extendedStyle &= ~NativeMethods.WsExAppWindow;
        NativeMethods.SetWindowExtendedStyle(windowHandle, extendedStyle);
    }

    public void SetText(string text)
    {
        UsageText.Text = text;
        Title = text;
        UpdateLayout();
    }

    public void SetBackgroundOpacity(int opacityPercent)
    {
        var alpha = OverlayAppearance.ToAlpha(opacityPercent);
        OverlayBorder.Background = new SolidColorBrush(
            System.Windows.Media.Color.FromArgb(alpha, 0x23, 0x25, 0x29));
    }

    public void AttachTo(WindowInfo petWindow)
    {
        if (!petWindow.IsVisible || petWindow.IsCloaked || petWindow.Rectangle.Width <= 0)
        {
            HideOverlay();
            return;
        }

        if (!IsVisible)
        {
            Show();
            UpdateLayout();
        }

        var source = PresentationSource.FromVisual(this);
        var transform = source?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
        var overlayWidth = Math.Max(1, (int)Math.Ceiling(ActualWidth * transform.M11));
        var overlayHeight = Math.Max(1, (int)Math.Ceiling(ActualHeight * transform.M22));
        var workArea = NativeMethods.GetMonitorWorkArea(petWindow.Handle);

        var x = petWindow.Rectangle.Left + (petWindow.Rectangle.Width - overlayWidth) / 2;
        var y = petWindow.Rectangle.Bottom + gapPixels;
        if (y + overlayHeight > workArea.Bottom)
        {
            y = petWindow.Rectangle.Top - overlayHeight - gapPixels;
        }

        x = Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - overlayWidth));
        y = Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - overlayHeight));

        NativeMethods.SetWindowPos(
            windowHandle,
            NativeMethods.HwndTopmost,
            x,
            y,
            overlayWidth,
            overlayHeight,
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
    }

    public void HideOverlay()
    {
        if (IsVisible)
        {
            Hide();
        }
    }
}
