using System.Collections.ObjectModel;
using System.Windows.Threading;
using Dotline.Core.Monitoring;
using Dotline.Infrastructure;

namespace Dotline.App.ViewModels;

public sealed class DashboardViewModel : ObservableObject, IDisposable
{
    private NavigationItemViewModel selectedNavigationItem;
    private readonly IHardwareMonitoringService monitoringService;
    private readonly DispatcherTimer refreshTimer;
    private readonly Queue<(DateTimeOffset Timestamp, double Value)> cpuHistory = new();
    private readonly Queue<(DateTimeOffset Timestamp, double Value)> gpuHistory = new();
    private TimeSpan historyRetention;
    private TemperatureUnit temperatureUnit = TemperatureUnit.Celsius;
    private DateTimeOffset lastHistoryTimestamp;
    private HardwareSnapshot snapshot;
    private string monitoringStatus = "STARTING";
    private string statusMessage = "Reading available Windows and hardware sensors.";

    public DashboardViewModel(IHardwareMonitoringService monitoringService, TimeSpan? historyRetention = null)
    {
        this.monitoringService = monitoringService;
        this.historyRetention = historyRetention ?? TimeSpan.FromMinutes(5);
        if (this.historyRetention <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(historyRetention), "Graph history retention must be positive.");
        }
        snapshot = monitoringService.CurrentSnapshot;
        NavigationItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("01", "Overview", "SYSTEM OVERVIEW"),
            new("02", "Processor", "CPU TELEMETRY"),
            new("03", "Graphics", "GPU TELEMETRY"),
            new("04", "Memory", "MEMORY USAGE"),
            new("05", "Storage", "DRIVE ACTIVITY"),
            new("06", "Network", "NETWORK TRAFFIC")
        };

        selectedNavigationItem = NavigationItems[0];
        selectedNavigationItem.IsSelected = true;
        NavigateCommand = new RelayCommand(SelectNavigationItem);

        refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        refreshTimer.Tick += RefreshTimerOnTick;
        refreshTimer.Start();
        _ = StartMonitoringAsync();
    }

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; }
    public event EventHandler<string>? SectionNavigationRequested;
    public RelayCommand NavigateCommand { get; }
    public string StatusNotice => StatusMessage;
    public IReadOnlyList<double> CpuHistory { get; private set; } = Array.Empty<double>();
    public IReadOnlyList<double> GpuHistory { get; private set; } = Array.Empty<double>();

    public HardwareSnapshot Snapshot
    {
        get => snapshot;
        private set => SetProperty(ref snapshot, value);
    }

    public string MonitoringStatus
    {
        get => monitoringStatus;
        private set => SetProperty(ref monitoringStatus, value);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set
        {
            if (SetProperty(ref statusMessage, value))
            {
                OnPropertyChanged(nameof(StatusNotice));
            }
        }
    }

    public NavigationItemViewModel SelectedNavigationItem
    {
        get => selectedNavigationItem;
        private set
        {
            if (SetProperty(ref selectedNavigationItem, value))
            {
                OnPropertyChanged(nameof(ActiveHeading));
                OnPropertyChanged(nameof(ActiveDescription));
            }
        }
    }

    public string ActiveHeading => SelectedNavigationItem.Label;
    public string ActiveDescription => SelectedNavigationItem.Description;
    public bool IsOverviewSelected => ActiveHeading == "Overview";
    public bool ShowCpuCard => ShowCpu && (IsOverviewSelected || ActiveHeading == "Processor");
    public bool ShowGpuCard => ShowGpu && (IsOverviewSelected || ActiveHeading == "Graphics");
    public bool ShowMemoryCard => ShowMemory && (IsOverviewSelected || ActiveHeading == "Memory");
    public bool ShowStorageCard => ShowStorage && (IsOverviewSelected || ActiveHeading == "Storage");
    public bool ShowNetworkCard => ShowNetwork && (IsOverviewSelected || ActiveHeading == "Network");
    public bool ShowPrimaryGrid => ShowCpuCard || ShowGpuCard;
    public bool ShowSecondaryGrid => ShowMemoryCard || ShowStorageCard || ShowNetworkCard;
    public bool ShowOverviewFooter => IsOverviewSelected && (ShowSystem || ShowBattery);
    public int CpuCardColumn => 0;
    public int GpuCardColumn => IsOverviewSelected ? 2 : 0;
    public int PrimaryCardColumnSpan => IsOverviewSelected ? 1 : 3;
    public int MemoryCardColumn => 0;
    public int StorageCardColumn => IsOverviewSelected ? 2 : 0;
    public int NetworkCardColumn => IsOverviewSelected ? 4 : 0;
    public int SecondaryCardColumnSpan => IsOverviewSelected ? 1 : 5;
    public string CpuTemperature => TemperatureFormatter.Format(Snapshot.Cpu.Temperature, temperatureUnit);
    public string GpuTemperature => TemperatureFormatter.Format(Snapshot.Gpu.Temperature, temperatureUnit);
    public bool ShowCpu { get; private set; } = true;
    public bool ShowGpu { get; private set; } = true;
    public bool ShowMemory { get; private set; } = true;
    public bool ShowStorage { get; private set; } = true;
    public bool ShowNetwork { get; private set; } = true;
    public bool ShowSystem { get; private set; } = true;
    public bool ShowBattery { get; private set; } = true;
    public bool ShowTemperatures { get; private set; } = true;
    public string HistoryLabel => $"HISTORY / {(int)historyRetention.TotalMinutes} MIN";

    public void ApplySettings(ApplicationSettings settings)
    {
        settings = settings.Normalize();
        refreshTimer.Interval = TimeSpan.FromMilliseconds(settings.UiRefreshIntervalMilliseconds);
        historyRetention = TimeSpan.FromMinutes(settings.GraphHistoryMinutes);
        temperatureUnit = settings.TemperatureUnit;
        ShowCpu = settings.ShowCpu; ShowGpu = settings.ShowGpu; ShowMemory = settings.ShowMemory;
        ShowStorage = settings.ShowStorage; ShowNetwork = settings.ShowNetwork; ShowSystem = settings.ShowSystem;
        ShowBattery = settings.ShowBattery; ShowTemperatures = settings.ShowTemperatures;
        OnPropertyChanged(nameof(ShowCpu)); OnPropertyChanged(nameof(ShowGpu)); OnPropertyChanged(nameof(ShowMemory));
        OnPropertyChanged(nameof(ShowStorage)); OnPropertyChanged(nameof(ShowNetwork)); OnPropertyChanged(nameof(ShowSystem));
        OnPropertyChanged(nameof(ShowBattery)); OnPropertyChanged(nameof(ShowTemperatures));
        NotifySectionLayoutChanged();
        OnPropertyChanged(nameof(CpuTemperature)); OnPropertyChanged(nameof(GpuTemperature)); OnPropertyChanged(nameof(HistoryLabel));
        PruneHistory(DateTimeOffset.UtcNow);
    }

    private void SelectNavigationItem(object? parameter)
    {
        if (parameter is not NavigationItemViewModel item)
        {
            return;
        }

        if (item != SelectedNavigationItem)
        {
            SelectedNavigationItem.IsSelected = false;
            item.IsSelected = true;
            SelectedNavigationItem = item;
            NotifySectionLayoutChanged();
        }

        SectionNavigationRequested?.Invoke(this, item.Label);
    }

    private void NotifySectionLayoutChanged()
    {
        OnPropertyChanged(nameof(IsOverviewSelected));
        OnPropertyChanged(nameof(ShowCpuCard)); OnPropertyChanged(nameof(ShowGpuCard));
        OnPropertyChanged(nameof(ShowMemoryCard)); OnPropertyChanged(nameof(ShowStorageCard)); OnPropertyChanged(nameof(ShowNetworkCard));
        OnPropertyChanged(nameof(ShowPrimaryGrid)); OnPropertyChanged(nameof(ShowSecondaryGrid));
        OnPropertyChanged(nameof(ShowOverviewFooter));
        OnPropertyChanged(nameof(GpuCardColumn)); OnPropertyChanged(nameof(PrimaryCardColumnSpan));
        OnPropertyChanged(nameof(StorageCardColumn)); OnPropertyChanged(nameof(NetworkCardColumn));
        OnPropertyChanged(nameof(SecondaryCardColumnSpan));
    }

    private async Task StartMonitoringAsync()
    {
        try
        {
            await monitoringService.StartAsync();
            MonitoringStatus = "MONITORING";
            StatusMessage = "Live collection is active. Availability depends on device sensors and drivers.";
            ApplySnapshot(monitoringService.CurrentSnapshot);
        }
        catch (Exception exception)
        {
            MonitoringStatus = "MONITOR ERROR";
            StatusMessage = exception.Message;
        }
    }

    private void RefreshTimerOnTick(object? sender, EventArgs e) => ApplySnapshot(monitoringService.CurrentSnapshot);

    private void ApplySnapshot(HardwareSnapshot next)
    {
        if (next.CapturedAt <= Snapshot.CapturedAt)
        {
            return;
        }

        Snapshot = next;
        StatusMessage = next.System.WindowsVersion.IsAvailable
            ? "Live readings update every second. A dash means the source did not provide a value."
            : next.System.WindowsVersion.Message ?? "Windows system metrics are unavailable.";
        if (next.CapturedAt > lastHistoryTimestamp)
        {
            if (next.Cpu.Utilization.NumericValue is double cpuValue)
            {
                cpuHistory.Enqueue((next.CapturedAt, cpuValue));
            }

            if (next.Gpu.Utilization.NumericValue is double gpuValue)
            {
                gpuHistory.Enqueue((next.CapturedAt, gpuValue));
            }

            lastHistoryTimestamp = next.CapturedAt;
            PruneHistory(next.CapturedAt);
            OnPropertyChanged(nameof(CpuTemperature));
            OnPropertyChanged(nameof(GpuTemperature));
        }
    }

    private void PruneHistory(DateTimeOffset now)
    {
        var cutoff = now - historyRetention;
        while (cpuHistory.TryPeek(out var cpu) && cpu.Timestamp < cutoff) cpuHistory.Dequeue();
        while (gpuHistory.TryPeek(out var gpu) && gpu.Timestamp < cutoff) gpuHistory.Dequeue();
        CpuHistory = cpuHistory.Select(point => point.Value).ToArray();
        GpuHistory = gpuHistory.Select(point => point.Value).ToArray();
        OnPropertyChanged(nameof(CpuHistory)); OnPropertyChanged(nameof(GpuHistory));
    }

    public void Dispose()
    {
        refreshTimer.Stop();
        refreshTimer.Tick -= RefreshTimerOnTick;
    }
}
