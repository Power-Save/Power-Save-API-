namespace PowerSave.Application.DTOs;

public class UserProfileResponseDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public bool IsPhoneVerified { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string Role { get; set; } = "MainUser";
    public Guid? MainUserId { get; set; }
    public Guid HomeOwnerId { get; set; }
    public string Theme { get; set; } = "Light";
    public bool NotificationsEnabled { get; set; } = true;
    public string? FullName { get; set; }
    public string? AvatarUrl { get; set; }
}

