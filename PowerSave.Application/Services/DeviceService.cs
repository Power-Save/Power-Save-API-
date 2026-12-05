using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Helpers;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Domain.Entities;

namespace PowerSave.Application.Services;

public class DeviceService : IDeviceService
{
    private const int MaxSourceLength = 50;
    private const int MaxBrandLength = 150;
    private const int MaxModelLength = 150;
    private const int MaxProductNameLength = 500;
    private const int MaxResolutionLength = 50;
    private const int MaxDisplayTechLength = 50;
    private const int MaxPowerSourceLength = 50;
    private const int MaxEnergyClassLength = 20;
    private const int MaxCapacityUnitLength = 50;
    private const int MaxWattsSourceLength = 50;
    private const int MaxProductUrlLength = 850;
    private const int MaxQueryFilterLength = 100;
    private const double MaxRatedWatts = 100_000;
    private const double MaxScreenSizeInch = 500;

    private readonly IDeviceRepository _deviceRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider;

    public DeviceService(
        IDeviceRepository deviceRepository,
        IUnitOfWork unitOfWork,
        IDateTimeProvider dateTimeProvider)
    {
        _deviceRepository = deviceRepository;
        _unitOfWork = unitOfWork;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<Result<IReadOnlyList<DeviceResponseDto>>> GetAllDevicesAsync(
        DeviceQueryDto? query = null,
        CancellationToken cancellationToken = default)
    {
        if (query?.CategoryId == Guid.Empty)
        {
            return Result<IReadOnlyList<DeviceResponseDto>>.Failure(
                AuthErrorCode.InvalidDeviceData,
                400,
                "معرف فئة الجهاز غير صالح.");
        }

        if (query is not null)
        {
            var brand = DeviceTextNormalizer.CleanOptional(query.Brand);
            var source = DeviceTextNormalizer.CleanOptional(query.Source);
            var search = DeviceTextNormalizer.CleanOptional(query.Search);

            if ((brand?.Length > MaxQueryFilterLength)
                || (source?.Length > MaxQueryFilterLength)
                || (search?.Length > MaxQueryFilterLength))
            {
                return Result<IReadOnlyList<DeviceResponseDto>>.Failure(
                    AuthErrorCode.InvalidDeviceData,
                    400,
                    $"نص البحث أو الفلتر يجب ألا يتجاوز {MaxQueryFilterLength} حرف.");
            }
        }

        var devices = await _deviceRepository.GetAllWithCategoryNoTrackingAsync(query, cancellationToken);
        var result = devices.Select(d => MapToDto(d, d.Category)).ToList();

        return Result<IReadOnlyList<DeviceResponseDto>>.Success(result);
    }

    public async Task<Result<DeviceResponseDto>> GetDeviceByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.InvalidDeviceData, 400, "معرف الجهاز غير صالح.");
        }

        var device = await _deviceRepository.GetByIdWithCategoryNoTrackingAsync(id, cancellationToken);
        if (device is null)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DeviceNotFound, 404);
        }

        return Result<DeviceResponseDto>.Success(MapToDto(device, device.Category));
    }

    public async Task<Result<DeviceResponseDto>> CreateDeviceAsync(
        CreateDeviceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateAndNormalize(request, isCreate: true, out var normalized);
        if (validationError is not null)
        {
            return validationError;
        }

        var category = await _unitOfWork.Repository<DeviceCategory>().GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DeviceCategoryNotFound, 404);
        }

        if (await _deviceRepository.ExistsByProductUrlAsync(normalized!.ProductUrl, null, cancellationToken))
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DuplicateDevice, 409);
        }

        var now = _dateTimeProvider.UtcNow;
        var device = new Device
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        ApplyNormalizedFields(device, request.CategoryId, normalized);

        await _deviceRepository.AddAsync(device, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<DeviceResponseDto>.Success(MapToDto(device, category), 201, "تم إضافة الجهاز بنجاح.");
    }

    public async Task<Result<DeviceResponseDto>> UpdateDeviceAsync(
        Guid id,
        UpdateDeviceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.InvalidDeviceData, 400, "معرف الجهاز غير صالح.");
        }

        var validationError = ValidateAndNormalize(request, isCreate: false, out var normalized);
        if (validationError is not null)
        {
            return validationError;
        }

        var device = await _deviceRepository.GetByIdAsync(id, cancellationToken);
        if (device is null)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DeviceNotFound, 404);
        }

        var category = await _unitOfWork.Repository<DeviceCategory>().GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DeviceCategoryNotFound, 404);
        }

        if (await _deviceRepository.ExistsByProductUrlAsync(normalized!.ProductUrl, id, cancellationToken))
        {
            return Result<DeviceResponseDto>.Failure(AuthErrorCode.DuplicateDevice, 409);
        }

        ApplyNormalizedFields(device, request.CategoryId, normalized);
        device.UpdatedAtUtc = _dateTimeProvider.UtcNow;

        _deviceRepository.Update(device);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<DeviceResponseDto>.Success(MapToDto(device, category), message: "تم تحديث الجهاز بنجاح.");
    }

    public async Task<Result<bool>> DeleteDeviceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return Result<bool>.Failure(AuthErrorCode.InvalidDeviceData, 400, "معرف الجهاز غير صالح.");
        }

        var device = await _deviceRepository.GetByIdAsync(id, cancellationToken);
        if (device is null)
        {
            return Result<bool>.Failure(AuthErrorCode.DeviceNotFound, 404);
        }

        _deviceRepository.Remove(device);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true, message: "تم حذف الجهاز بنجاح.");
    }

    public async Task<Result<IReadOnlyList<DeviceCategoryResponseDto>>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var categories = await _deviceRepository.GetCategoriesWithCountsNoTrackingAsync(cancellationToken);
        var result = categories
            .Select(item => new DeviceCategoryResponseDto
            {
                Id = item.Category.Id,
                NameAr = item.Category.NameAr,
                NameEn = item.Category.NameEn,
                DisplayOrder = item.Category.DisplayOrder,
                DeviceCount = item.DeviceCount
            })
            .ToList();

        return Result<IReadOnlyList<DeviceCategoryResponseDto>>.Success(result);
    }

    private static Result<DeviceResponseDto>? ValidateAndNormalize(
        DeviceMutationRequestDto? request,
        bool isCreate,
        out NormalizedDeviceInput? normalized)
    {
        normalized = null;

        if (request is null)
        {
            return Invalid("بيانات الطلب مطلوبة.");
        }

        if (request.CategoryId == Guid.Empty)
        {
            return Invalid("يجب تحديد فئة الجهاز بشكل صحيح.");
        }

        var source = DeviceTextNormalizer.CleanRequired(request.Source);
        var brand = DeviceTextNormalizer.CleanRequired(request.Brand);
        var model = DeviceTextNormalizer.CleanOptional(request.Model);
        var productName = DeviceTextNormalizer.CleanRequired(request.ProductName);
        var productNameOriginal = DeviceTextNormalizer.CleanOptional(request.ProductNameOriginal) ?? productName;
        var resolution = DeviceTextNormalizer.CleanOptional(request.Resolution);
        var displayTech = DeviceTextNormalizer.CleanOptional(request.DisplayTechnology);
        var powerSource = DeviceTextNormalizer.CleanRequired(request.PowerSource);
        var energyClass = DeviceTextNormalizer.CleanOptional(request.EnergyClass);
        var capacityUnit = DeviceTextNormalizer.CleanOptional(request.CapacityUnit);
        var wattsSource = DeviceTextNormalizer.CleanRequired(request.WattsSource);
        var productUrl = DeviceTextNormalizer.CleanRequired(request.ProductUrl);

        if (isCreate)
        {
            if (source.Length == 0) source = "manual";
            if (powerSource.Length == 0) powerSource = "كهرباء";
            if (wattsSource.Length == 0) wattsSource = "manual";
        }
        else if (source.Length == 0 || powerSource.Length == 0 || wattsSource.Length == 0)
        {
            return Invalid("حقول المصدر ومصدر الطاقة ومصدر القدرة مطلوبة عند التحديث.");
        }

        if (brand.Length == 0 || productName.Length == 0 || productUrl.Length == 0)
        {
            return Invalid();
        }

        if (source.Length > MaxSourceLength
            || brand.Length > MaxBrandLength
            || (model?.Length > MaxModelLength)
            || productName.Length > MaxProductNameLength
            || productNameOriginal.Length > MaxProductNameLength
            || (resolution?.Length > MaxResolutionLength)
            || (displayTech?.Length > MaxDisplayTechLength)
            || powerSource.Length > MaxPowerSourceLength
            || (energyClass?.Length > MaxEnergyClassLength)
            || (capacityUnit?.Length > MaxCapacityUnitLength)
            || wattsSource.Length > MaxWattsSourceLength
            || productUrl.Length > MaxProductUrlLength)
        {
            return Invalid("أحد الحقول النصية يتجاوز الحد الأقصى للطول المسموح به.");
        }

        if (!Uri.TryCreate(productUrl, UriKind.Absolute, out var parsedUri)
            || (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps))
        {
            return Invalid("رابط المنتج غير صالح. يجب أن يكون رابط HTTP أو HTTPS صحيح.");
        }

        if (!double.IsFinite(request.RatedWatts) || request.RatedWatts <= 0 || request.RatedWatts > MaxRatedWatts)
        {
            return Invalid("قدرة الجهاز بالواط يجب أن تكون قيمة موجبة صالحة.");
        }

        if (!double.IsFinite(request.DutyCycle) || request.DutyCycle <= 0 || request.DutyCycle > 1)
        {
            return Invalid("معامل التشغيل (DutyCycle) يجب أن يكون أكبر من 0 وأقل من أو يساوي 1.");
        }

        if (request.ScreenSizeInch.HasValue
            && (!double.IsFinite(request.ScreenSizeInch.Value) || request.ScreenSizeInch.Value <= 0 || request.ScreenSizeInch.Value > MaxScreenSizeInch))
        {
            return Invalid("مقاس الشاشة بالبوصة يجب أن يكون قيمة موجبة صالحة.");
        }

        if (request.CapacityValue.HasValue != (capacityUnit is not null))
        {
            return Invalid("يجب إدخال قيمة السعة ووحدتها معاً.");
        }

        if (request.CapacityValue.HasValue
            && (!double.IsFinite(request.CapacityValue.Value) || request.CapacityValue.Value <= 0))
        {
            return Invalid("قيمة السعة يجب أن تكون رقماً موجباً صالحاً.");
        }

        var effectiveWatts = request.EffectiveWatts ?? Math.Round(request.RatedWatts * request.DutyCycle, 4);
        if (!double.IsFinite(effectiveWatts) || effectiveWatts <= 0)
        {
            return Invalid("القدرة الفعلية بالواط يجب أن تكون قيمة موجبة صالحة.");
        }

        var kwhPerHour = request.KwhPerHour ?? Math.Round(effectiveWatts / 1000.0, 6);
        if (!double.IsFinite(kwhPerHour) || kwhPerHour <= 0)
        {
            return Invalid("معدل الاستهلاك (كيلووات/ساعة) يجب أن يكون قيمة موجبة صالحة.");
        }

        normalized = new NormalizedDeviceInput(
            source,
            brand,
            model,
            productName,
            productNameOriginal,
            request.ScreenSizeInch,
            resolution,
            displayTech,
            request.IsSmart,
            request.HasBuiltinReceiver,
            powerSource,
            request.IsInverter,
            energyClass,
            request.CapacityValue,
            capacityUnit,
            request.RatedWatts,
            request.DutyCycle,
            wattsSource,
            effectiveWatts,
            kwhPerHour,
            productUrl);

        return null;
    }

    private static Result<DeviceResponseDto> Invalid(string? message = null)
        => Result<DeviceResponseDto>.Failure(AuthErrorCode.InvalidDeviceData, 400, message);

    private static void ApplyNormalizedFields(Device device, Guid categoryId, NormalizedDeviceInput input)
    {
        device.CategoryId = categoryId;
        device.Source = input.Source;
        device.Brand = input.Brand;
        device.Model = input.Model;
        device.ProductName = input.ProductName;
        device.ProductNameOriginal = input.ProductNameOriginal;
        device.ScreenSizeInch = input.ScreenSizeInch;
        device.Resolution = input.Resolution;
        device.DisplayTechnology = input.DisplayTechnology;
        device.IsSmart = input.IsSmart;
        device.HasBuiltinReceiver = input.HasBuiltinReceiver;
        device.PowerSource = input.PowerSource;
        device.IsInverter = input.IsInverter;
        device.EnergyClass = input.EnergyClass;
        device.CapacityValue = input.CapacityValue;
        device.CapacityUnit = input.CapacityUnit;
        device.RatedWatts = input.RatedWatts;
        device.DutyCycle = input.DutyCycle;
        device.WattsSource = input.WattsSource;
        device.EffectiveWatts = input.EffectiveWatts;
        device.KwhPerHour = input.KwhPerHour;
        device.ProductUrl = input.ProductUrl;
    }

    private static DeviceResponseDto MapToDto(Device device, DeviceCategory? category)
    {
        var displayLabel = !string.IsNullOrWhiteSpace(device.Model)
            && !device.ProductName.Contains(device.Model, StringComparison.OrdinalIgnoreCase)
                ? $"{device.ProductName} - {device.Model}"
                : device.ProductName;

        return new DeviceResponseDto
        {
            Id = device.Id,
            CategoryId = device.CategoryId,
            CategoryNameAr = category?.NameAr ?? string.Empty,
            CategoryNameEn = category?.NameEn ?? string.Empty,
            Source = device.Source,
            Brand = device.Brand,
            Model = device.Model,
            ProductName = device.ProductName,
            ProductNameOriginal = device.ProductNameOriginal,
            ScreenSizeInch = device.ScreenSizeInch,
            Resolution = device.Resolution,
            DisplayTechnology = device.DisplayTechnology,
            IsSmart = device.IsSmart,
            HasBuiltinReceiver = device.HasBuiltinReceiver,
            PowerSource = device.PowerSource,
            IsInverter = device.IsInverter,
            EnergyClass = device.EnergyClass,
            CapacityValue = device.CapacityValue,
            CapacityUnit = device.CapacityUnit,
            RatedWatts = device.RatedWatts,
            DutyCycle = device.DutyCycle,
            WattsSource = device.WattsSource,
            EffectiveWatts = device.EffectiveWatts,
            KwhPerHour = device.KwhPerHour,
            ProductUrl = device.ProductUrl,
            CreatedAtUtc = device.CreatedAtUtc,
            UpdatedAtUtc = device.UpdatedAtUtc,
            DisplayLabel = displayLabel
        };
    }

    private sealed record NormalizedDeviceInput(
        string Source,
        string Brand,
        string? Model,
        string ProductName,
        string ProductNameOriginal,
        double? ScreenSizeInch,
        string? Resolution,
        string? DisplayTechnology,
        bool? IsSmart,
        bool? HasBuiltinReceiver,
        string PowerSource,
        bool IsInverter,
        string? EnergyClass,
        double? CapacityValue,
        string? CapacityUnit,
        double RatedWatts,
        double DutyCycle,
        string WattsSource,
        double EffectiveWatts,
        double KwhPerHour,
        string ProductUrl);
}
