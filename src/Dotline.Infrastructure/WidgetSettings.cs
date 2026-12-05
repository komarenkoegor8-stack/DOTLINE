namespace Dotline.Infrastructure;

public sealed class WidgetSettings
{
    public double Left { get; set; } = 80;
    public double Top { get; set; } = 100;
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 280;
    public bool AlwaysOnTop { get; set; } = true;
    public double Opacity { get; set; } = 0.96;
    public bool IsClickThrough { get; set; }
    public bool ShowCpu { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowMemory { get; set; } = true;
    public bool ShowTemperatures { get; set; } = true;
}
