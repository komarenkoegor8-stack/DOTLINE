using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Dotline.App.ViewModels;
using Dotline.Core.Monitoring;
using Dotline.Hardware;
using Dotline.Infrastructure;
using Application = System.Windows.Application;

namespace Dotline.App;

public partial class App : Application
{
    private HardwareMonitoringService? monitoringService;
    private DashboardViewModel? dashboardViewModel;
    private WidgetSettingsStore? widgetSettingsStore;
    private ApplicationSettingsStore? applicationSettingsStore;
    private DotlineFileLogger? logger;
    private WindowsStartupManager? startupManager;
    private TrayIconController? trayIconController;
    private ApplicationSettings applicationSettings = new();
    private readonly Dictionary<string, DateTimeOffset> lastTemperatureAlerts = new();
    private Mutex? instanceMutex;
    private bool ownsInstanceMutex;
    private bool isShuttingDown;
    public WidgetWindow? FloatingWidget { get; private set; }
    public bool MinimizeToTrayEnabled { get; set; } = true;
    public bool NotificationsEnabled => applicationSettings.EnableNotifications;

    private void AppStartup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
#if DEBUG
        const string instanceMutexName = @"Local\DOTLINE.SingleInstance.Debug";
#else
        const string instanceMutexName = @"Local\DOTLINE.SingleInstance";
#endif
        instanceMutex = new Mutex(true, instanceMutexName, out ownsInstanceMutex);
        if (!ownsInstanceMutex)
        {
            ActivateRunningInstance();
            Shutdown(); return;
        }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        applicationSettingsStore = new ApplicationSettingsStore();
        applicationSettings = applicationSettingsStore.Load();
        logger = new DotlineFileLogger(applicationSettingsStore);
        startupManager = new WindowsStartupManager();
        monitoringService = new HardwareMonitoringService(TimeSpan.FromMilliseconds(applicationSettings.HardwarePollingIntervalMilliseconds), logger);
        monitoringService.SnapshotUpdated += OnSnapshotUpdated;
        widgetSettingsStore = new WidgetSettingsStore();
        MinimizeToTrayEnabled = startupManager.MinimizeToTrayEnabled;
        dashboardViewModel = new DashboardViewModel(monitoringService);
        dashboardViewModel.ApplySettings(applicationSettings);
        ApplyTheme(applicationSettings.Theme);
        var window = new MainWindow { DataContext = dashboardViewModel };
        MainWindow = window;
        var widget = widgetSettingsStore.Load();
        FloatingWidget = new WidgetWindow(monitoringService, widgetSettingsStore, widget);
        FloatingWidget.ApplySettings(widget, applicationSettings.TemperatureUnit);
        window.Closing += MainWindowOnClosing;
        trayIconController = new TrayIconController(this, monitoringService, startupManager);
        window.Show();
    }

    private static void ActivateRunningInstance()
    {
        var existingWindow = FindWindow(null, "DOTLINE — LIVE SYSTEM TELEMETRY");
        if (existingWindow == IntPtr.Zero) return;

        ShowWindow(existingWindow, ShowWindowRestore);
        SetForegroundWindow(existingWindow);
    }

    private const int ShowWindowRestore = 9;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? className, string? windowName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    private void MainWindowOnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (isShuttingDown) return;
        if (MinimizeToTrayEnabled) { e.Cancel = true; MainWindow?.Hide(); return; }
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RequestExit));
    }

    public void OpenSettings()
    {
        if (applicationSettingsStore is null || widgetSettingsStore is null || startupManager is null || FloatingWidget is null) return;
        var existingWidget = widgetSettingsStore.Load();
        var vm = new SettingsViewModel(applicationSettings, existingWidget, MinimizeToTrayEnabled, startupManager.IsStartWithWindowsEnabled);
        var dialog = new SettingsWindow(vm) { Owner = MainWindow };
        if (dialog.ShowDialog() != true) return;
        var next = vm.ToApplicationSettings();
        var nextWidget = vm.ToWidgetSettings(existingWidget);
        try { applicationSettingsStore.Save(next); widgetSettingsStore.Save(nextWidget); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger?.LogError("Settings", ex);
            MessageBox.Show("DOTLINE could not save the settings. Check the user settings folder and try again.", "DOTLINE settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var startupOk = startupManager.TrySetStartWithWindows(vm.StartWithWindows);
        var trayOk = startupManager.TrySetMinimizeToTray(vm.MinimizeToTray);
        applicationSettings = next;
        MinimizeToTrayEnabled = trayOk ? vm.MinimizeToTray : startupManager.MinimizeToTrayEnabled;
        monitoringService?.SetPollingInterval(TimeSpan.FromMilliseconds(next.HardwarePollingIntervalMilliseconds));
        dashboardViewModel?.ApplySettings(next);
        FloatingWidget.ApplySettings(nextWidget, next.TemperatureUnit);
        ApplyTheme(next.Theme);
        trayIconController?.RefreshSettings();
        if (!startupOk || !trayOk)
        {
            logger?.LogWarning("Settings", "One or more Windows startup settings could not be updated.");
            MessageBox.Show("Some Windows startup preferences could not be changed. Other settings were saved.", "DOTLINE settings", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnSnapshotUpdated(object? sender, HardwareSnapshot snapshot)
    {
        if (!applicationSettings.EnableNotifications || !applicationSettings.EnableTemperatureAlerts || trayIconController is null) return;
        CheckTemperatureAlert("CPU", snapshot.Cpu.Temperature, applicationSettings.CpuTemperatureAlertCelsius);
        CheckTemperatureAlert("GPU", snapshot.Gpu.Temperature, applicationSettings.GpuTemperatureAlertCelsius);
    }

    private void CheckTemperatureAlert(string device, MetricReading metric, double threshold)
    {
        if (!metric.IsAvailable || metric.NumericValue is not double value || value < threshold) return;
        var now = DateTimeOffset.UtcNow;
        if (lastTemperatureAlerts.TryGetValue(device, out var previous) && now - previous < TimeSpan.FromMinutes(5)) return;
        lastTemperatureAlerts[device] = now;
        Dispatcher.BeginInvoke(() => trayIconController?.ShowNotification($"DOTLINE · {device} temperature", $"{device} temperature is {value:0} °C, at or above the {threshold:0} °C alert threshold."));
    }

    private void ApplyTheme(string theme)
    {
        var hc = theme == "High contrast dark";
        SetBrush("Brush.Background", hc ? "#000000" : "#0A0A0A");
        SetBrush("Brush.Surface", hc ? "#090909" : "#151515"); SetBrush("Brush.SurfaceRaised", hc ? "#111111" : "#1A1A1A");
        SetBrush("Brush.SurfaceSecondary", hc ? "#1A1A1A" : "#202020"); SetBrush("Brush.TextPrimary", hc ? "#FFFFFF" : "#F2F2F2");
        SetBrush("Brush.TextSecondary", hc ? "#C0C0C0" : "#A0A0A0"); SetBrush("Brush.TextMuted", hc ? "#929292" : "#707070");
        SetBrush("Brush.TextDim", hc ? "#666666" : "#454545"); SetBrush("Brush.Border", hc ? "#555555" : "#303030");
        SetBrush("Brush.BorderSoft", hc ? "#383838" : "#242424");
    }
    private void SetBrush(string key, string hex)
    {
        Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    }
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e) => logger?.LogError("Dispatcher", e.Exception);
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e) { if (e.ExceptionObject is Exception ex) logger?.LogError("AppDomain", ex); }
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e) { logger?.LogError("Background task", e.Exception); e.SetObserved(); }

    public void ToggleWidget()
    {
        if (FloatingWidget is null) return;
        if (FloatingWidget.IsVisible) FloatingWidget.Hide(); else { FloatingWidget.Show(); FloatingWidget.Activate(); }
    }
    public void RequestExit() { isShuttingDown = true; FloatingWidget?.CloseForApplicationShutdown(); Shutdown(); }
    protected override void OnExit(ExitEventArgs e)
    {
        isShuttingDown = true;
        trayIconController?.Dispose();
        if (monitoringService is not null) monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
        FloatingWidget?.SaveSettings(); FloatingWidget?.CloseForApplicationShutdown(); dashboardViewModel?.Dispose();
        if (monitoringService is not null) monitoringService.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (ownsInstanceMutex) instanceMutex?.ReleaseMutex(); instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
