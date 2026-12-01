namespace TradeLink.Models;

// max 5 per job, JPG or PNG, 5 MB each
public class JobPhoto
{
    public int Id { get; set; }

    public int JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public string FilePath { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
