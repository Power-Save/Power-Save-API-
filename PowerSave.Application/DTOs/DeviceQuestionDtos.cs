using System;
using System.Collections.Generic;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.DTOs;

public class DeviceQuestionDto
{
    public Guid Id { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string QuestionKey { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string QuestionTextAr { get; set; } = string.Empty;
    public string QuestionTextEn { get; set; } = string.Empty;
    public DeviceQuestionInputType InputType { get; set; }
    public string InputTypeName { get; set; } = string.Empty;
    public string? UnitAr { get; set; }
    public string? UnitEn { get; set; }
    public List<string> Options { get; set; } = new();
    public string? DependsOnQuestionKey { get; set; }
    public string? DependsOnValue { get; set; }
}

public class DeviceQuestionsGroupDto
{
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceNameAr { get; set; } = string.Empty;
    public string CategoryNameAr { get; set; } = string.Empty;
    public string? VariantsNoteAr { get; set; }
    public List<DeviceQuestionDto> Questions { get; set; } = new();
}

public class UnitAnswerItemDto
{
    public string QuestionKey { get; set; } = string.Empty;
    public string AnswerValue { get; set; } = string.Empty;
}

public class SaveUnitAnswersRequestDto
{
    public List<UnitAnswerItemDto> Answers { get; set; } = new();
}

public class SaveUnitAnswersResponseDto
{
    public Guid UnitId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public double EstimatedDailyKwh { get; set; }
    public double EstimatedMonthlyKwh { get; set; }
    public double? RecordedOperatingHours { get; set; }
    public List<UnitAnswerItemDto> SavedAnswers { get; set; } = new();
}
