using System;

namespace PowerSave.Domain.Entities;

public class UserNotification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public string NotificationType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public int? CurrentTier { get; set; }
    public int? NextTier { get; set; }
    public decimal? KwhLeft { get; set; }
    public int BillingYear { get; set; }
    public int BillingMonth { get; set; }

    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
