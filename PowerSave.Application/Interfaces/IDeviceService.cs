using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;

namespace PowerSave.Application.Interfaces;

public interface IDeviceService
{
    Task<Result<IReadOnlyList<DeviceResponseDto>>> GetAllDevicesAsync(DeviceQueryDto? query = null, CancellationToken cancellationToken = default);
    Task<Result<DeviceResponseDto>> GetDeviceByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<DeviceResponseDto>> CreateDeviceAsync(CreateDeviceRequestDto request, CancellationToken cancellationToken = default);
    Task<Result<DeviceResponseDto>> UpdateDeviceAsync(Guid id, UpdateDeviceRequestDto request, CancellationToken cancellationToken = default);
    Task<Result<bool>> DeleteDeviceAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<DeviceCategoryResponseDto>>> GetCategoriesAsync(CancellationToken cancellationToken = default);
}
