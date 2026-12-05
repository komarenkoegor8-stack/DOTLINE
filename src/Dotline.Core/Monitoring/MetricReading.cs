using System.Globalization;

namespace Dotline.Core.Monitoring;

public sealed record MetricReading
{
    private MetricReading(double? numericValue, string? textValue, string unit, DateTimeOffset timestamp,
        MetricAvailability availability, string source, string? message)
    {
        NumericValue = numericValue;
        TextValue = textValue;
        Unit = unit;
        Timestamp = timestamp;
        Availability = availability;
        Source = source;
        Message = message;
    }

    public double? NumericValue { get; }
    public string? TextValue { get; }
    public string Unit { get; }
    public DateTimeOffset Timestamp { get; }
    public MetricAvailability Availability { get; }
    public string Source { get; }
    public string? Message { get; }
    public bool IsAvailable => Availability == MetricAvailability.Available;
    public string Tooltip => IsAvailable
        ? $"{Availability} · {Source} · {Timestamp.ToLocalTime():T}"
        : $"{Availability} · {Source} · {Message}";

    public string DisplayValue => !IsAvailable
        ? "—"
        : TextValue ?? NumericValue?.ToString(Unit is "cores" or "threads" ? "0" : "0.0", CultureInfo.CurrentCulture) ?? "—";

    public string DisplayWithUnit => !IsAvailable || string.IsNullOrWhiteSpace(Unit)
        ? DisplayValue
        : $"{DisplayValue} {Unit}";

    public static MetricReading Numeric(double value, string unit, string source, DateTimeOffset timestamp)
    {
        if (!double.IsFinite(value))
        {
            return Unavailable(unit, source, timestamp, "The sensor returned a non-finite value.");
        }

        return new MetricReading(value, null, unit, timestamp, MetricAvailability.Available, source, null);
    }

    public static MetricReading Text(string value, string source, DateTimeOffset timestamp) =>
        string.IsNullOrWhiteSpace(value)
            ? Unavailable(string.Empty, source, timestamp, "The source returned no value.")
            : new MetricReading(null, value, string.Empty, timestamp, MetricAvailability.Available, source, null);

    public static MetricReading Unavailable(string unit, string source, DateTimeOffset timestamp, string message) =>
        new(null, null, unit, timestamp, MetricAvailability.Unavailable, source, message);

    public static MetricReading Failed(string unit, string source, DateTimeOffset timestamp, string message) =>
        new(null, null, unit, timestamp, MetricAvailability.Error, source, message);
}
