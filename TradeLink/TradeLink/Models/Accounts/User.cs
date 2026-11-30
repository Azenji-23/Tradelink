namespace TradeLink.Models;

public class User
{
    public int Id { get; set; }

    // login uses email OR mobile 
    // at least one must be filled in, check this in the controller
    public string? Email { get; set; }
    public string? MobileNumber { get; set; }
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }
    public string FullName { get; set; } = "";
    public string? ContactNumber { get; set; }
    public string? PhotoPath { get; set; }

    public bool IsVerified { get; set; }       // true after the OTP is entered (FR-002)
    public bool IsSuspended { get; set; }      // set by an admin
    public DateTime? DeletedAt { get; set; }   // soft delete (FR-006), null = active account

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // only filled in if this user is a tradesman
    public TradesmanProfile? TradesmanProfile { get; set; }
}
