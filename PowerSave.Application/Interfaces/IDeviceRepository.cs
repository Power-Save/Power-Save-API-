using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Entities;

namespace PowerSave.Application.Interfaces;

/// <summary>
/// Device catalog repository providing read-only NoTracking queries with category joins
/// and duplicate URL lookups on top of <see cref="IRepository{Device}"/>.
/// </summary>
public interface IDeviceRepository : IRepository<Device>
{
    Task<IReadOnlyList<Device>> GetAllWithCategoryNoTrackingAsync(DeviceQueryDto? filter = null, CancellationToken cancellationToken = default);
    Task<Device?> GetByIdWithCategoryNoTrackingAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsByProductUrlAsync(string productUrl, Guid? excludeId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(DeviceCategory Category, int DeviceCount)>> GetCategoriesWithCountsNoTrackingAsync(CancellationToken cancellationToken = default);
}
