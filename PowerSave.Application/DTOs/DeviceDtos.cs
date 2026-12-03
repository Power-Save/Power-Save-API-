using System;

namespace PowerSave.Application.DTOs;

public class DeviceCategoryResponseDto
{
    public Guid Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public int DeviceCount { get; set; }
}

public class DeviceQueryDto
{
    public Guid? CategoryId { get; set; }
    public string? Brand { get; set; }
    public string? Source { get; set; }
    public bool? IsInverter { get; set; }
    public string? Search { get; set; }
}

public class DeviceResponseDto
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryNameAr { get; set; } = string.Empty;
    public string CategoryNameEn { get; set; } = string.Empty;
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
    public string ProductUrl { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Human-readable label suitable for dropdown lists.</summary>
    public string DisplayLabel { get; set; } = string.Empty;
}

public abstract class DeviceMutationRequestDto
{
    public Guid CategoryId { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductNameOriginal { get; set; }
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
    public double? EffectiveWatts { get; set; }
    public double? KwhPerHour { get; set; }
    public string ProductUrl { get; set; } = string.Empty;
}

public class CreateDeviceRequestDto : DeviceMutationRequestDto
{
    public CreateDeviceRequestDto()
    {
        Source = "manual";
        PowerSource = "كهرباء";
        DutyCycle = 1;
        WattsSource = "manual";
    }
}

public class UpdateDeviceRequestDto : DeviceMutationRequestDto
{
}
