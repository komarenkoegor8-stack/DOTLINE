using System.Windows.Threading;
using Dotline.Core.Monitoring;
using Dotline.Infrastructure;

namespace Dotline.App.ViewModels;

public sealed class WidgetViewModel : ObservableObject, IDisposable
{
    private readonly IHardwareMonitoringService monitoringService;
    private readonly DispatcherTimer refreshTimer;
    private HardwareSnapshot snapshot;
    private bool alwaysOnTop;
    private double opacity;
    private bool isClickThrough;
    private bool showCpu;
    private bool showGpu;
    private bool showMemory;
    private bool showTemperatures;
    private bool isSettingsVisible;
    private TemperatureUnit temperatureUnit = TemperatureUnit.Celsius;

    public WidgetViewModel(IHardwareMonitoringService monitoringService, WidgetSettings settings)
    {
        this.monitoringService = monitoringService;
        snapshot = monitoringService.CurrentSnapshot;
        alwaysOnTop = settings.AlwaysOnTop;
        opacity = Math.Clamp(settings.Opacity, 0.5, 1.0);
        isClickThrough = settings.IsClickThrough;
        showCpu = settings.ShowCpu;
        showGpu = settings.ShowGpu;
        showMemory = settings.ShowMemory;
        showTemperatures = settings.ShowTemperatures;

        refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        refreshTimer.Tick += RefreshTimerOnTick;
        refreshTimer.Start();
    }

    public event EventHandler? SettingsChanged;

    public HardwareSnapshot Snapshot
    {
        get => snapshot;
        private set => SetProperty(ref snapshot, value);
    }

    public bool AlwaysOnTop { get => alwaysOnTop; set => SetPreference(ref alwaysOnTop, value); }
    public double Opacity { get => opacity; set => SetPreference(ref opacity, Math.Clamp(value, 0.5, 1.0)); }
    public bool IsClickThrough { get => isClickThrough; set => SetPreference(ref isClickThrough, value); }
    public bool ShowCpu { get => showCpu; set => SetPreference(ref showCpu, value); }
    public bool ShowGpu { get => showGpu; set => SetPreference(ref showGpu, value); }
    public bool ShowMemory { get => showMemory; set => SetPreference(ref showMemory, value); }
    public bool ShowTemperatures { get => showTemperatures; set => SetPreference(ref showTemperatures, value); }
    public bool IsSettingsVisible { get => isSettingsVisible; set => SetProperty(ref isSettingsVisible, value); }

    public string CpuTemperature => TemperatureFormatter.Format(Snapshot.Cpu.Temperature, temperatureUnit);
    public string GpuTemperature => TemperatureFormatter.Format(Snapshot.Gpu.Temperature, temperatureUnit);

    public void ApplySettings(WidgetSettings settings, TemperatureUnit unit)
    {
        temperatureUnit = unit;
        AlwaysOnTop = settings.AlwaysOnTop;
        Opacity = settings.Opacity;
        IsClickThrough = settings.IsClickThrough;
        ShowCpu = settings.ShowCpu; ShowGpu = settings.ShowGpu;
        ShowMemory = settings.ShowMemory; ShowTemperatures = settings.ShowTemperatures;
        OnPropertyChanged(nameof(CpuTemperature)); OnPropertyChanged(nameof(GpuTemperature));
    }
    public string CpuTooltip => Snapshot.Cpu.Utilization.Tooltip;
    public string GpuTooltip => Snapshot.Gpu.Utilization.Tooltip;
    public string MemoryTooltip => Snapshot.Memory.Utilization.Tooltip;

    public WidgetSettings ToSettings(double left, double top, double width, double height) => new()
    {
        Left = left,
        Top = top,
        Width = width,
        Height = height,
        AlwaysOnTop = AlwaysOnTop,
        Opacity = Opacity,
        IsClickThrough = IsClickThrough,
        ShowCpu = ShowCpu,
        ShowGpu = ShowGpu,
        ShowMemory = ShowMemory,
        ShowTemperatures = ShowTemperatures
    };

    private void RefreshTimerOnTick(object? sender, EventArgs e)
    {
        var latest = monitoringService.CurrentSnapshot;
        if (latest.CapturedAt <= Snapshot.CapturedAt)
        {
            return;
        }

        Snapshot = latest;
        OnPropertyChanged(nameof(CpuTemperature));
        OnPropertyChanged(nameof(GpuTemperature));
        OnPropertyChanged(nameof(CpuTooltip));
        OnPropertyChanged(nameof(GpuTooltip));
        OnPropertyChanged(nameof(MemoryTooltip));
    }

    private void SetPreference<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (SetProperty(ref field, value, propertyName))
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        refreshTimer.Stop();
        refreshTimer.Tick -= RefreshTimerOnTick;
    }
}
