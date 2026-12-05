using Dotline.App.ViewModels;
using Dotline.Core.Monitoring;
using Dotline.Infrastructure;

namespace Dotline.App;

public sealed class SettingsViewModel : ObservableObject
{
    private int hardwareInterval;
    private int uiInterval;
    private int historyMinutes;
    private TemperatureUnit temperatureUnit;
    private string theme;
    private bool logging, notifications, alerts, minimizeToTray, startWithWindows;
    private double cpuThreshold, gpuThreshold;
    private bool showCpu, showGpu, showMemory, showStorage, showNetwork, showSystem, showBattery, showTemperatures;
    private bool widgetCpu, widgetGpu, widgetMemory, widgetTemperatures, widgetAlwaysOnTop, widgetClickThrough;
    private double widgetOpacity;

    public SettingsViewModel(ApplicationSettings settings, WidgetSettings widget, bool minimize, bool startup)
    {
        var s = settings.Normalize();
        hardwareInterval = s.HardwarePollingIntervalMilliseconds; uiInterval = s.UiRefreshIntervalMilliseconds;
        historyMinutes = s.GraphHistoryMinutes; temperatureUnit = s.TemperatureUnit; theme = s.Theme;
        logging = s.EnableLogging; notifications = s.EnableNotifications; alerts = s.EnableTemperatureAlerts;
        cpuThreshold = s.CpuTemperatureAlertCelsius; gpuThreshold = s.GpuTemperatureAlertCelsius;
        showCpu = s.ShowCpu; showGpu = s.ShowGpu; showMemory = s.ShowMemory; showStorage = s.ShowStorage;
        showNetwork = s.ShowNetwork; showSystem = s.ShowSystem; showBattery = s.ShowBattery; showTemperatures = s.ShowTemperatures;
        widgetCpu = widget.ShowCpu; widgetGpu = widget.ShowGpu; widgetMemory = widget.ShowMemory;
        widgetTemperatures = widget.ShowTemperatures; widgetAlwaysOnTop = widget.AlwaysOnTop;
        widgetClickThrough = widget.IsClickThrough; widgetOpacity = Math.Clamp(widget.Opacity, .5, 1);
        minimizeToTray = minimize; startWithWindows = startup;
    }

    public int[] HardwareIntervals { get; } = [250, 500, 1000, 2000, 5000];
    public int[] UiIntervals { get; } = [250, 500, 1000, 2000];
    public int[] HistoryOptions { get; } = [1, 3, 5, 10];
    public TemperatureUnit[] TemperatureUnits { get; } = Enum.GetValues<TemperatureUnit>();
    public string[] Themes { get; } = ["Dark", "High contrast dark"];

    public int HardwareInterval { get => hardwareInterval; set => SetProperty(ref hardwareInterval, value); }
    public int UiInterval { get => uiInterval; set => SetProperty(ref uiInterval, value); }
    public int HistoryMinutes { get => historyMinutes; set => SetProperty(ref historyMinutes, value); }
    public TemperatureUnit TemperatureUnit { get => temperatureUnit; set => SetProperty(ref temperatureUnit, value); }
    public string Theme { get => theme; set => SetProperty(ref theme, value); }
    public bool Logging { get => logging; set => SetProperty(ref logging, value); }
    public bool Notifications { get => notifications; set => SetProperty(ref notifications, value); }
    public bool Alerts { get => alerts; set => SetProperty(ref alerts, value); }
    public double CpuThreshold { get => cpuThreshold; set => SetProperty(ref cpuThreshold, value); }
    public double GpuThreshold { get => gpuThreshold; set => SetProperty(ref gpuThreshold, value); }
    public bool MinimizeToTray { get => minimizeToTray; set => SetProperty(ref minimizeToTray, value); }
    public bool StartWithWindows { get => startWithWindows; set => SetProperty(ref startWithWindows, value); }
    public bool ShowCpu { get => showCpu; set => SetProperty(ref showCpu, value); }
    public bool ShowGpu { get => showGpu; set => SetProperty(ref showGpu, value); }
    public bool ShowMemory { get => showMemory; set => SetProperty(ref showMemory, value); }
    public bool ShowStorage { get => showStorage; set => SetProperty(ref showStorage, value); }
    public bool ShowNetwork { get => showNetwork; set => SetProperty(ref showNetwork, value); }
    public bool ShowSystem { get => showSystem; set => SetProperty(ref showSystem, value); }
    public bool ShowBattery { get => showBattery; set => SetProperty(ref showBattery, value); }
    public bool ShowTemperatures { get => showTemperatures; set => SetProperty(ref showTemperatures, value); }
    public bool WidgetCpu { get => widgetCpu; set => SetProperty(ref widgetCpu, value); }
    public bool WidgetGpu { get => widgetGpu; set => SetProperty(ref widgetGpu, value); }
    public bool WidgetMemory { get => widgetMemory; set => SetProperty(ref widgetMemory, value); }
    public bool WidgetTemperatures { get => widgetTemperatures; set => SetProperty(ref widgetTemperatures, value); }
    public bool WidgetAlwaysOnTop { get => widgetAlwaysOnTop; set => SetProperty(ref widgetAlwaysOnTop, value); }
    public bool WidgetClickThrough { get => widgetClickThrough; set => SetProperty(ref widgetClickThrough, value); }
    public double WidgetOpacity { get => widgetOpacity; set => SetProperty(ref widgetOpacity, Math.Clamp(value, .5, 1)); }

    public ApplicationSettings ToApplicationSettings() => new ApplicationSettings
    {
        HardwarePollingIntervalMilliseconds = HardwareInterval, UiRefreshIntervalMilliseconds = UiInterval,
        GraphHistoryMinutes = HistoryMinutes, TemperatureUnit = TemperatureUnit, Theme = Theme,
        EnableLogging = Logging, EnableNotifications = Notifications, EnableTemperatureAlerts = Alerts,
        CpuTemperatureAlertCelsius = CpuThreshold, GpuTemperatureAlertCelsius = GpuThreshold,
        ShowCpu = ShowCpu, ShowGpu = ShowGpu, ShowMemory = ShowMemory, ShowStorage = ShowStorage,
        ShowNetwork = ShowNetwork, ShowSystem = ShowSystem, ShowBattery = ShowBattery, ShowTemperatures = ShowTemperatures
    }.Normalize();

    public WidgetSettings ToWidgetSettings(WidgetSettings source) => new()
    {
        Left = source.Left, Top = source.Top, Width = source.Width, Height = source.Height,
        AlwaysOnTop = WidgetAlwaysOnTop, IsClickThrough = WidgetClickThrough, Opacity = WidgetOpacity,
        ShowCpu = WidgetCpu, ShowGpu = WidgetGpu, ShowMemory = WidgetMemory, ShowTemperatures = WidgetTemperatures
    };
}
