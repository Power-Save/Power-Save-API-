namespace PowerSave.Domain.Enums;

public enum CalculationJobStatus
{
    Queued = 0,
    ReviewingHomeData = 1,
    CalculatingApplianceConsumption = 2,
    EstimatingBillAndTier = 3,
    Completed = 4,
    Failed = 5
}
