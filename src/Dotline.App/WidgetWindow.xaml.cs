using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Dotline.App.ViewModels;
using Dotline.Core.Monitoring;
using Dotline.Infrastructure;

namespace Dotline.App;

public partial class WidgetWindow : Window
{
    private const int HotKeyId = 0xD071;
    private const int WmHotKey = 0x0312;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint VkF12 = 0x7B;
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x20;
    private const int WsExLayered = 0x80000;

    private readonly WidgetViewModel viewModel;
    private readonly WidgetSettingsStore settingsStore;
    private readonly DispatcherTimer saveTimer;
    private HwndSource? hwndSource;
    private bool hotKeyRegistered;
    private bool allowClose;
    private bool resourcesDisposed;

    public WidgetWindow(IHardwareMonitoringService monitoringService, WidgetSettingsStore settingsStore,
        WidgetSettings settings)
    {
        InitializeComponent();
        this.settingsStore = settingsStore;
        viewModel = new WidgetViewModel(monitoringService, settings);
        DataContext = viewModel;
        viewModel.SettingsChanged += ViewModelOnSettingsChanged;

        Width = ClampDimension(settings.Width, 360, 300, 900);
        Height = ClampDimension(settings.Height, 280, 190, 700);
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenTop = SystemParameters.VirtualScreenTop;
        Left = Math.Clamp(double.IsFinite(settings.Left) ? settings.Left : screenLeft + 60,
            screenLeft, screenLeft + Math.Max(0, SystemParameters.VirtualScreenWidth - Width));
        Top = Math.Clamp(double.IsFinite(settings.Top) ? settings.Top : screenTop + 60,
            screenTop, screenTop + Math.Max(0, SystemParameters.VirtualScreenHeight - Height));

        saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        saveTimer.Tick += SaveTimerOnTick;
    }

    public void SaveSettings() => SaveSettingsSafely();

    public void ApplySettings(WidgetSettings settings, Dotline.Core.Monitoring.TemperatureUnit unit)
    {
        viewModel.ApplySettings(settings, unit);
        Topmost = settings.AlwaysOnTop;
        Opacity = Math.Clamp(settings.Opacity, .5, 1);
        SaveSettingsSafely();
    }

    public void CloseForApplicationShutdown()
    {
        if (resourcesDisposed)
        {
            return;
        }

        allowClose = true;
        SaveSettingsSafely();
        if (hwndSource is null)
        {
            DisposeResources();
        }
        else
        {
            Close();
        }
    }

    private static double ClampDimension(double value, double fallback, double min, double max) =>
        Math.Clamp(double.IsFinite(value) ? value : fallback, min, max);

    private void WidgetWindowOnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        hwndSource = HwndSource.FromHwnd(handle);
        hwndSource?.AddHook(WindowMessageHook);
        hotKeyRegistered = RegisterHotKey(handle, HotKeyId, ModControl | ModShift, VkF12);
        if (!hotKeyRegistered && viewModel.IsClickThrough)
        {
            viewModel.IsClickThrough = false;
        }

        ApplyClickThrough();
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam.ToInt32() == HotKeyId)
        {
            viewModel.IsClickThrough = !viewModel.IsClickThrough;
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void ViewModelOnSettingsChanged(object? sender, EventArgs e)
    {
        ApplyClickThrough();
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void WidgetWindowOnGeometryChanged(object? sender, EventArgs e)
    {
        if (IsLoaded)
        {
            saveTimer.Stop();
            saveTimer.Start();
        }
    }

    private void SaveTimerOnTick(object? sender, EventArgs e)
    {
        saveTimer.Stop();
        SaveSettingsSafely();
    }

    private void SaveSettingsSafely()
    {
        try
        {
            settingsStore.Save(viewModel.ToSettings(Left, Top, ActualWidth, ActualHeight));
        }
        catch (IOException)
        {
            // A settings-write failure must not stop monitoring or close the widget.
        }
        catch (UnauthorizedAccessException)
        {
            // A settings-write failure must not stop monitoring or close the widget.
        }
    }

    private void ApplyClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var extendedStyle = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
        extendedStyle |= WsExLayered;
        if (viewModel.IsClickThrough)
        {
            extendedStyle |= WsExTransparent;
        }
        else
        {
            extendedStyle &= ~((long)WsExTransparent);
        }

        SetWindowLongPtr(handle, GwlExStyle, new IntPtr(extendedStyle));
    }

    private void SettingsButtonOnClick(object sender, RoutedEventArgs e) =>
        viewModel.IsSettingsVisible = !viewModel.IsSettingsVisible;

    private void PinButtonOnClick(object sender, RoutedEventArgs e) =>
        viewModel.AlwaysOnTop = !viewModel.AlwaysOnTop;

    private void WidgetWindowOnClosing(object? sender, CancelEventArgs e)
    {
        SaveSettingsSafely();
        if (!allowClose && Application.Current.MainWindow?.IsLoaded == true && !Application.Current.Dispatcher.HasShutdownStarted)
        {
            e.Cancel = true;
            Hide();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        DisposeResources();
        base.OnClosed(e);
    }

    private void DisposeResources()
    {
        if (resourcesDisposed)
        {
            return;
        }

        resourcesDisposed = true;
        saveTimer.Stop();
        saveTimer.Tick -= SaveTimerOnTick;
        viewModel.SettingsChanged -= ViewModelOnSettingsChanged;
        viewModel.Dispose();
        if (hwndSource is not null)
        {
            hwndSource.RemoveHook(WindowMessageHook);
            if (hotKeyRegistered)
            {
                UnregisterHotKey(hwndSource.Handle, HotKeyId);
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr newValue);
}
