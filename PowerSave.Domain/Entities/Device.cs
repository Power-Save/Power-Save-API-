using System;

namespace PowerSave.Domain.Entities;

/// <summary>
/// Product-level device catalog entry imported from retailer listings
/// (e.g. elaraby / raneen cleaned dataset).
/// </summary>
public class Device
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }

    /// <summary>Retailer / scrape source (e.g. elaraby, raneen).</summary>
    public string Source { get; set; } = string.Empty;

    public string Brand { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductNameOriginal { get; set; } = string.Empty;

    public double? ScreenSizeInch { get; set; }
    public string? Resolution { get; set; }
    public string? DisplayTechnology { get; set; }
    public bool? IsSmart { get; set; }
    public bool? HasBuiltinReceiver { get; set; }

    public string PowerSource { get; set; } = string.Empty;
    public bool IsInverter { get; set; }
    public string? EnergyClass { get; set; }

    public double? CapacityValue { get; set; }
    public string? CapacityUnit { get; set; }

    public double RatedWatts { get; set; }
    public double DutyCycle { get; set; }
    public string WattsSource { get; set; } = string.Empty;
    public double EffectiveWatts { get; set; }
    public double KwhPerHour { get; set; }

    /// <summary>Unique product listing URL; used as the import deduplication key.</summary>
    public string ProductUrl { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public DeviceCategory Category { get; set; } = null!;
}
