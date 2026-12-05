using Dotline.Core.Monitoring;

namespace Dotline.Infrastructure;

public sealed class ApplicationSettings
{
    public int HardwarePollingIntervalMilliseconds { get; set; } = 1000;
    public int UiRefreshIntervalMilliseconds { get; set; } = 500;
    public int GraphHistoryMinutes { get; set; } = 5;
    public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Celsius;
    public string Theme { get; set; } = "Dark";
    public bool EnableLogging { get; set; } = true;
    public bool EnableNotifications { get; set; } = true;
    public bool EnableTemperatureAlerts { get; set; }
    public double CpuTemperatureAlertCelsius { get; set; } = 85;
    public double GpuTemperatureAlertCelsius { get; set; } = 85;
    public bool ShowCpu { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowMemory { get; set; } = true;
    public bool ShowStorage { get; set; } = true;
    public bool ShowNetwork { get; set; } = true;
    public bool ShowSystem { get; set; } = true;
    public bool ShowBattery { get; set; } = true;
    public bool ShowTemperatures { get; set; } = true;

    public ApplicationSettings Normalize() => new()
    {
        HardwarePollingIntervalMilliseconds = Math.Clamp(HardwarePollingIntervalMilliseconds, 250, 5000),
        UiRefreshIntervalMilliseconds = Math.Clamp(UiRefreshIntervalMilliseconds, 250, 2000),
        GraphHistoryMinutes = Math.Clamp(GraphHistoryMinutes, 1, 10),
        TemperatureUnit = Enum.IsDefined(TemperatureUnit) ? TemperatureUnit : TemperatureUnit.Celsius,
        Theme = Theme is "High contrast dark" ? Theme : "Dark",
        EnableLogging = EnableLogging,
        EnableNotifications = EnableNotifications,
        EnableTemperatureAlerts = EnableTemperatureAlerts,
        CpuTemperatureAlertCelsius = Math.Clamp(double.IsFinite(CpuTemperatureAlertCelsius) ? CpuTemperatureAlertCelsius : 85, 60, 110),
        GpuTemperatureAlertCelsius = Math.Clamp(double.IsFinite(GpuTemperatureAlertCelsius) ? GpuTemperatureAlertCelsius : 85, 60, 110),
        ShowCpu = ShowCpu, ShowGpu = ShowGpu, ShowMemory = ShowMemory, ShowStorage = ShowStorage,
        ShowNetwork = ShowNetwork, ShowSystem = ShowSystem, ShowBattery = ShowBattery, ShowTemperatures = ShowTemperatures
    };
}
