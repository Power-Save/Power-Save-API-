using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;

namespace PowerSave.Application.Interfaces;

public interface IDeviceQuestionService
{
    Task<Result<IReadOnlyList<DeviceQuestionsGroupDto>>> GetQuestionsAsync(
        string? deviceCode = null,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<UnitAnswerItemDto>>> GetUnitAnswersAsync(
        Guid homeOwnerId,
        Guid unitId,
        CancellationToken cancellationToken = default);

    Task<Result<SaveUnitAnswersResponseDto>> SaveUnitAnswersAsync(
        Guid homeOwnerId,
        Guid unitId,
        SaveUnitAnswersRequestDto request,
        CancellationToken cancellationToken = default);
}
