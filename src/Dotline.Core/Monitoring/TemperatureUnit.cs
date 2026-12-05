using System.Globalization;

namespace Dotline.Core.Monitoring;

public enum TemperatureUnit { Celsius, Fahrenheit }

public static class TemperatureFormatter
{
    public static string Format(MetricReading reading, TemperatureUnit unit, CultureInfo? culture = null)
    {
        if (!reading.IsAvailable || reading.NumericValue is not double celsius)
        {
            return "—";
        }

        var value = unit == TemperatureUnit.Fahrenheit ? celsius * 9d / 5d + 32d : celsius;
        return $"{value.ToString("0.0", culture ?? CultureInfo.CurrentCulture)} {(unit == TemperatureUnit.Fahrenheit ? "°F" : "°C")}";
    }
}
