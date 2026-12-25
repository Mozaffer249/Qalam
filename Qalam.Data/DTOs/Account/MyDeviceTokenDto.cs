namespace Qalam.Data.DTOs.Account;

/// <summary>A device token registered for the signed-in user. Raw token value is never exposed.</summary>
public class MyDeviceTokenDto
{
    public int Id { get; set; }
    public string Platform { get; set; } = "";
    public string? AppVersion { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}
