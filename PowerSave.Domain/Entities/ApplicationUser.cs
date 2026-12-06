using Microsoft.AspNetCore.Identity;
using PowerSave.Domain.Enums;

namespace PowerSave.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = false;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }

    public AccountRole Role { get; set; } = AccountRole.MainUser;
    public Guid? MainUserId { get; set; }
    public AppTheme Theme { get; set; } = AppTheme.Light;
    public bool NotificationsEnabled { get; set; } = true;
    public string? FullName { get; set; }
    public string? AvatarUrl { get; set; }

    public ApplicationUser? MainUser { get; set; }
    public ICollection<ApplicationUser> FamilyMembers { get; set; } = new List<ApplicationUser>();

    public ICollection<UserConsent> Consents { get; set; } = new List<UserConsent>();
    public ICollection<PhoneVerificationOtp> OtpRecords { get; set; } = new List<PhoneVerificationOtp>();
    public UserOtpRateLimit? OtpRateLimit { get; set; }
}

