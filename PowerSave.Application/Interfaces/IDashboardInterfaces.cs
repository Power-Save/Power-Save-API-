using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Entities;

namespace PowerSave.Application.Interfaces;

public interface ICalculationJobQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken = default);
    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken cancellationToken);
}

public interface IDashboardCalculationService
{
    Task<Guid> TriggerBackgroundCalculationAsync(Guid homeOwnerId, CancellationToken cancellationToken = default);
    Task<Result<CalculationStatusResponseDto>> GetCalculationStatusAsync(Guid homeOwnerId, CancellationToken cancellationToken = default);
    Task<Result<CalculationStatusResponseDto>> RetryCalculationAsync(Guid homeOwnerId, CancellationToken cancellationToken = default);
    Task ProcessJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<DashboardSnapshot> RecalculateCurrentCycleAsync(Guid homeOwnerId, CancellationToken cancellationToken = default);
    Task<DashboardSnapshot> ComputeAndSaveSnapshotAsync(Guid homeOwnerId, int year, int month, CancellationToken cancellationToken = default);
}

public interface IDashboardQueryService
{
    Task<Result<DashboardResponseDto>> GetDashboardAsync(
        Guid currentUserId,
        Guid homeOwnerId,
        int? month,
        int? year,
        CancellationToken cancellationToken = default);
}
