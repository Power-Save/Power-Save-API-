using System;
using PowerSave.Domain.Enums;

namespace PowerSave.Domain.Entities;

public class DeviceQuestion
{
    public Guid Id { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceNameAr { get; set; } = string.Empty;
    public string CategoryNameAr { get; set; } = string.Empty;
    public string? VariantsNoteAr { get; set; }

    public string QuestionKey { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string QuestionTextAr { get; set; } = string.Empty;
    public string QuestionTextEn { get; set; } = string.Empty;

    public DeviceQuestionInputType InputType { get; set; }
    public string? UnitAr { get; set; }
    public string? UnitEn { get; set; }
    public string? OptionsJson { get; set; }

    public string? DependsOnQuestionKey { get; set; }
    public string? DependsOnValue { get; set; }
}
