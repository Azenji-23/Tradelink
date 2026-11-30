namespace TradeLink.Models;

// matches the Appointment Lifecycle (section 5) of the FSD
public enum JobStatus
{
    Open,
    Accepted,
    InProgress,
    Completed,
    Declined,
    Cancelled,
    Closed
}
