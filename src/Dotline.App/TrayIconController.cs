using System.Drawing;
using System.Windows.Threading;
using Dotline.Core.Monitoring;
using Dotline.Infrastructure;
using Forms = System.Windows.Forms;

namespace Dotline.App;

public sealed class TrayIconController : IDisposable
{
    private readonly App app;
    private readonly IHardwareMonitoringService monitoringService;
    private readonly WindowsStartupManager startupManager;
    private readonly Icon? applicationIcon;
    private readonly Forms.NotifyIcon notifyIcon;
    private readonly Forms.ToolStripMenuItem cpuPreview;
    private readonly Forms.ToolStripMenuItem gpuPreview;
    private readonly Forms.ToolStripMenuItem memoryPreview;
    private readonly Forms.ToolStripMenuItem widgetItem;
    private readonly Forms.ToolStripMenuItem minimizeToTrayItem;
    private readonly Forms.ToolStripMenuItem startupItem;
    private readonly Forms.ToolStripMenuItem settingsItem;
    private readonly DispatcherTimer refreshTimer;
    private bool disposed;

    public TrayIconController(App app, IHardwareMonitoringService monitoringService,
        WindowsStartupManager startupManager)
    {
        this.app = app;
        this.monitoringService = monitoringService;
        this.startupManager = startupManager;
        var executablePath = Environment.ProcessPath;
        applicationIcon = string.IsNullOrWhiteSpace(executablePath) ? null : Icon.ExtractAssociatedIcon(executablePath);

        cpuPreview = DisabledItem("CPU  —");
        gpuPreview = DisabledItem("GPU  —");
        memoryPreview = DisabledItem("RAM  —");
        widgetItem = new Forms.ToolStripMenuItem("Show widget", null, (_, _) => ToggleWidget());
        minimizeToTrayItem = new Forms.ToolStripMenuItem("Minimize to tray")
        {
            CheckOnClick = true,
            Checked = startupManager.MinimizeToTrayEnabled
        };
        minimizeToTrayItem.CheckedChanged += MinimizeToTrayOnCheckedChanged;
        startupItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = startupManager.IsStartWithWindowsEnabled
        };
        startupItem.CheckedChanged += StartupOnCheckedChanged;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(new Forms.ToolStripMenuItem("Open dashboard", null, (_, _) => OpenDashboard()));
        settingsItem = new Forms.ToolStripMenuItem("Settings…", null, (_, _) => app.OpenSettings());
        menu.Items.Add(settingsItem);
        menu.Items.Add(widgetItem);
        var metrics = new Forms.ToolStripMenuItem("Quick metrics");
        metrics.DropDownItems.Add(cpuPreview);
        metrics.DropDownItems.Add(gpuPreview);
        metrics.DropDownItems.Add(memoryPreview);
        menu.Items.Add(metrics);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(startupItem);
        menu.Items.Add(minimizeToTrayItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Exit DOTLINE", null, (_, _) => app.RequestExit()));
        menu.Opening += (_, _) => RefreshPresentation();

        notifyIcon = new Forms.NotifyIcon
        {
            Icon = applicationIcon ?? SystemIcons.Application,
            Text = "DOTLINE · LIVE",
            ContextMenuStrip = menu,
            Visible = true
        };
        notifyIcon.DoubleClick += NotifyIconOnDoubleClick;

        refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        refreshTimer.Tick += RefreshTimerOnTick;
        refreshTimer.Start();
        RefreshPresentation();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        refreshTimer.Stop();
        refreshTimer.Tick -= RefreshTimerOnTick;
        notifyIcon.DoubleClick -= NotifyIconOnDoubleClick;
        minimizeToTrayItem.CheckedChanged -= MinimizeToTrayOnCheckedChanged;
        startupItem.CheckedChanged -= StartupOnCheckedChanged;
        notifyIcon.Visible = false;
        notifyIcon.ContextMenuStrip?.Dispose();
        notifyIcon.Dispose();
        applicationIcon?.Dispose();
    }

    public void RefreshSettings()
    {
        minimizeToTrayItem.Checked = app.MinimizeToTrayEnabled;
        startupItem.Checked = startupManager.IsStartWithWindowsEnabled;
    }

    public void ShowNotification(string title, string message)
    {
        if (!app.NotificationsEnabled || disposed) return;
        notifyIcon.ShowBalloonTip(3000, title, message, Forms.ToolTipIcon.Warning);
    }

    private static Forms.ToolStripMenuItem DisabledItem(string text) => new(text) { Enabled = false };

    private void RefreshTimerOnTick(object? sender, EventArgs e) => RefreshPresentation();

    private void RefreshPresentation()
    {
        var snapshot = monitoringService.CurrentSnapshot;
        var cpu = Format(snapshot.Cpu.Utilization);
        var gpu = Format(snapshot.Gpu.Utilization);
        var memory = Format(snapshot.Memory.Utilization);
        cpuPreview.Text = $"CPU  {cpu}";
        gpuPreview.Text = $"GPU  {gpu}";
        memoryPreview.Text = $"RAM  {memory}";
        notifyIcon.Text = FitToolTip($"DOTLINE · CPU {cpu} · GPU {gpu}");
        widgetItem.Text = app.FloatingWidget?.IsVisible == true ? "Hide widget" : "Show widget";
    }

    private static string Format(MetricReading metric) => metric.IsAvailable
        ? $"{metric.DisplayValue}{metric.Unit}"
        : "—";

    private static string FitToolTip(string text) => text.Length <= 63 ? text : text[..63];

    private void OpenDashboard()
    {
        var window = app.MainWindow;
        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == System.Windows.WindowState.Minimized)
        {
            window.WindowState = System.Windows.WindowState.Normal;
        }

        window.Activate();
    }

    private void ToggleWidget()
    {
        app.ToggleWidget();
        RefreshPresentation();
    }

    private void NotifyIconOnDoubleClick(object? sender, EventArgs e) => OpenDashboard();

    private void MinimizeToTrayOnCheckedChanged(object? sender, EventArgs e)
    {
        var previous = app.MinimizeToTrayEnabled;
        if (!startupManager.TrySetMinimizeToTray(minimizeToTrayItem.Checked))
        {
            minimizeToTrayItem.CheckedChanged -= MinimizeToTrayOnCheckedChanged;
            minimizeToTrayItem.Checked = previous;
            minimizeToTrayItem.CheckedChanged += MinimizeToTrayOnCheckedChanged;
            notifyIcon.ShowBalloonTip(2500, "DOTLINE", "Could not save the minimize-to-tray setting.", Forms.ToolTipIcon.Warning);
            return;
        }

        app.MinimizeToTrayEnabled = minimizeToTrayItem.Checked;
    }

    private void StartupOnCheckedChanged(object? sender, EventArgs e)
    {
        var newValue = startupItem.Checked;
        if (startupManager.TrySetStartWithWindows(newValue))
        {
            return;
        }

        startupItem.CheckedChanged -= StartupOnCheckedChanged;
        startupItem.Checked = !newValue;
        startupItem.CheckedChanged += StartupOnCheckedChanged;
        notifyIcon.ShowBalloonTip(2500, "DOTLINE", "Could not update the Windows startup setting.", Forms.ToolTipIcon.Warning);
    }
}
