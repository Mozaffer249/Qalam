using System;
using System.ComponentModel.DataAnnotations;

namespace Qalam.Data.Entity.Identity;

/// <summary>
/// Flags a student User as an app-store reviewer test account. When active, the
/// student OTP verification endpoint accepts the fixed test code (IOtpService.TestOtpCode)
/// regardless of ASPNETCORE_ENVIRONMENT, and the send-OTP endpoint skips real SMS/email delivery.
/// </summary>
public class ReviewerAccount
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [MaxLength(500)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public int CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
