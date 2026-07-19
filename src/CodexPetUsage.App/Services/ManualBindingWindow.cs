using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CodexPetUsage.App.Native;

namespace CodexPetUsage.App.Services;

internal sealed class ManualBindingWindow : Window
{
    private readonly TaskCompletionSource<IntPtr?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ManualBindingWindow()
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        AllowsTransparency = true;
        Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
        Cursor = System.Windows.Input.Cursors.Cross;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        KeyDown += OnKeyDown;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        Closed += (_, _) => completion.TrySetResult(null);
    }

    public Task<IntPtr?> SelectAsync()
    {
        Show();
        Activate();
        return completion.Task;
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs eventArgs)
    {
        if (eventArgs.Key == Key.Escape)
        {
            completion.TrySetResult(null);
            Close();
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        eventArgs.Handled = true;
        _ = NativeMethods.GetCursorPos(out var point);
        Hide();
        Dispatcher.BeginInvoke(() =>
        {
            var selected = NativeMethods.WindowFromPoint(point);
            var root = NativeMethods.GetAncestor(selected, NativeMethods.GaRoot);
            completion.TrySetResult(root == IntPtr.Zero ? selected : root);
            Close();
        });
    }
}
