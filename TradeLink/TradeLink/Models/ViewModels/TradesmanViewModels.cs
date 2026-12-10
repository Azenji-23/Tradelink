using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace TradeLink.Models;

public class TradesmanHomeVm
{
    public string? Query { get; set; }
    public List<int> SelectedCityIds { get; set; } = new();
    public List<int> SelectedTradeIds { get; set; } = new();
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string SortDate { get; set; } = "latest";

    public List<City> Cities { get; set; } = new();
    public List<Trade> Trades { get; set; } = new();
    public List<JobCardVm> OpenLeads { get; set; } = new();

    public int MatchingLeadsCount { get; set; }
    public int ActiveJobsCount { get; set; }
    public int CompletedJobsCount { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public int UnreadMessagesCount { get; set; }
}

public class AcceptQuoteVm
{
    [Required(ErrorMessage = "Enter a price.")]
    [Range(1, 10000000, ErrorMessage = "Price must be positive.")]
    public decimal PriceMin { get; set; }

    public decimal? PriceMax { get; set; }

    [Required(ErrorMessage = "Describe the scope of work.")]
    [MaxLength(1500)]
    public string ScopeOfWork { get; set; } = "";

    [Required(ErrorMessage = "Select a proposed date and time.")]
    public DateTime ProposedDateTime { get; set; } = DateTime.Today.AddDays(2).AddHours(9);

    [Range(1, 60)]
    public int ValidDays { get; set; } = 7;
}

public class TradesmanLeadDetailVm
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? CustomerContact { get; set; }
    public string? CustomerPhoto { get; set; }

    public string Title { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string CityName { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public string Description { get; set; } = "";
    public bool IsOpenRequest { get; set; }
    public JobStatus Status { get; set; }
    public bool AlreadyResponded { get; set; }

    public List<JobPhoto> Photos { get; set; } = new();
    public AcceptQuoteVm QuoteForm { get; set; } = new();
}

public class TradesmanRequestsVm
{
    public string SortDate { get; set; } = "latest";
    public string StatusFilter { get; set; } = "all";
    public List<JobCardVm> Jobs { get; set; } = new();
}

public class TradesmanJobDetailVm
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? CustomerContact { get; set; }
    public string? CustomerEmail { get; set; }

    public string Title { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string HiredTradesmanName { get; set; } = "";
    public string CityName { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public string Description { get; set; } = "";
    public JobStatus Status { get; set; }
    public bool IsPendingGroup { get; set; }
    public DateTime? MarkedDoneAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CancelReason { get; set; }

    public List<JobPhoto> Photos { get; set; } = new();
    public Quote? AcceptedQuote { get; set; }
    public Review? Review { get; set; }

    public bool CanAcceptDirect { get; set; }
    public bool CanStartWork { get; set; }
    public bool CanMarkCompleted { get; set; }
    public bool AwaitingCustomerConfirm { get; set; }
    public bool CanCancel { get; set; }
}

public class TradesmanProfileVm
{
    public int ProfileId { get; set; }
    public int UserId { get; set; }

    [Required(ErrorMessage = "Display name is required.")]
    [MaxLength(100)]
    public string DisplayName { get; set; } = "";

    public string? Email { get; set; }

    [MaxLength(30)]
    public string? ContactNumber { get; set; }

    public string? PhotoPath { get; set; }
    public int MainTradeId { get; set; }
    public string MainTradeName { get; set; } = "";
    public List<int> OtherTradeIds { get; set; } = new();
    public string SecondaryTradesText { get; set; } = "";

    [Range(0, 70)]
    public int YearsOfExperience { get; set; }

    [MaxLength(2000)]
    public string Description { get; set; } = "";

    public Availability Availability { get; set; }
    public bool IsVerified { get; set; }

    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public int CompletedJobs { get; set; }

    public List<Service> Services { get; set; } = new();
    public List<ServiceArea> ServiceAreas { get; set; } = new();
    public List<PortfolioPhoto> PortfolioPhotos { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
    public List<Trade> AllTrades { get; set; } = new();
    public List<City> AllCities { get; set; } = new();
    public List<int> SelectedCityIds { get; set; } = new();

    public IFormFile? PhotoFile { get; set; }

    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    [MinLength(8, ErrorMessage = "New password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }
}
