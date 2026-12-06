using System;
using PowerSave.Domain.Enums;

namespace PowerSave.Domain.Entities;

public class DashboardCalculationJob
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public CalculationJobStatus Status { get; set; } = CalculationJobStatus.Queued;
    public string CurrentStep { get; set; } = nameof(CalculationJobStatus.Queued);
    public int ProgressPercentage { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime LastUpdatedAtUtc { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
