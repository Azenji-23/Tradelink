namespace TradeLink.Models;

// not needed if you use ASP.NET Core Identity
public class OtpCode
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public string Code { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int Attempts { get; set; }          // wrong tries so far, block after a few
}
