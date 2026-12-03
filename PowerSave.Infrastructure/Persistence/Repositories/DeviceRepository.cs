using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Helpers;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for the Devices catalog.
/// </summary>
public class DeviceRepository : GenericRepository<Device>, IDeviceRepository
{
    public DeviceRepository(PowerSaveDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Device>> GetAllWithCategoryNoTrackingAsync(
        DeviceQueryDto? filter = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .AsNoTracking()
            .Include(d => d.Category)
            .AsQueryable();

        if (filter is not null)
        {
            if (filter.CategoryId.HasValue)
            {
                query = query.Where(d => d.CategoryId == filter.CategoryId.Value);
            }

            var brand = DeviceTextNormalizer.CleanOptional(filter.Brand);
            if (brand is not null)
            {
                var brandLower = brand.ToLower();
                query = query.Where(d => d.Brand.ToLower() == brandLower);
            }

            var source = DeviceTextNormalizer.CleanOptional(filter.Source);
            if (source is not null)
            {
                var sourceLower = source.ToLower();
                query = query.Where(d => d.Source.ToLower() == sourceLower);
            }

            if (filter.IsInverter.HasValue)
            {
                query = query.Where(d => d.IsInverter == filter.IsInverter.Value);
            }

            var search = DeviceTextNormalizer.CleanOptional(filter.Search);
            if (search is not null)
            {
                var searchLower = search.ToLower();
                query = query.Where(d =>
                    d.ProductName.ToLower().Contains(searchLower) ||
                    d.ProductNameOriginal.ToLower().Contains(searchLower) ||
                    d.Brand.ToLower().Contains(searchLower) ||
                    (d.Model != null && d.Model.ToLower().Contains(searchLower)) ||
                    d.Category.NameAr.ToLower().Contains(searchLower) ||
                    d.Category.NameEn.ToLower().Contains(searchLower));
            }
        }

        return await query
            .OrderBy(d => d.Category.DisplayOrder)
            .ThenBy(d => d.Brand)
            .ThenBy(d => d.ProductName)
            .ToListAsync(cancellationToken);
    }

    public async Task<Device?> GetByIdWithCategoryNoTrackingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .AsNoTracking()
            .Include(d => d.Category)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsByProductUrlAsync(
        string productUrl,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedLower = DeviceTextNormalizer.CleanRequired(productUrl).ToLower();
        return await _dbSet
            .AsNoTracking()
            .AnyAsync(
                d => d.ProductUrl.ToLower() == normalizedLower && (!excludeId.HasValue || d.Id != excludeId.Value),
                cancellationToken);
    }

    public async Task<IReadOnlyList<(DeviceCategory Category, int DeviceCount)>> GetCategoriesWithCountsNoTrackingAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _context.DeviceCategories
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .Select(c => new
            {
                Category = c,
                Count = c.Devices.Count
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Category, r.Count)).ToList();
    }
}
