using System;

namespace PowerSave.Domain.Entities;

public class UserApplianceAnswer
{
    public Guid Id { get; set; }
    public Guid UserApplianceId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string QuestionKey { get; set; } = string.Empty;
    public string AnswerValue { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }

    public UserAppliance UserAppliance { get; set; } = null!;
}
