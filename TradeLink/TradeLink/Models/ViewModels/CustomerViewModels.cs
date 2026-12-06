using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace TradeLink.Models;

public class TradesmanCardVm
{
    public int ProfileId { get; set; }
    public int UserId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? PhotoPath { get; set; }
    public string MainTrade { get; set; } = "";
    public string SkillsText { get; set; } = "";
    public string AreasText { get; set; } = "";
    public decimal? StartingPrice { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public int CompletedJobs { get; set; }
    public Availability Availability { get; set; }
    public bool IsVerified { get; set; }
    public bool IsFavorite { get; set; }
    public DateTime JoinedDate { get; set; }
    public int YearsOfExperience { get; set; }
    public List<string> PortfolioPhotos { get; set; } = new();
    public int TotalPortfolioCount { get; set; }
    public List<string> HighlightServices { get; set; } = new();
}

public class CustomerHomeVm
{
    public string? Query { get; set; }
    public int? MinRating { get; set; }
    public List<int> SelectedTradeIds { get; set; } = new();
    public List<int> SelectedCityIds { get; set; } = new();
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public Availability? Availability { get; set; }
    public bool VerifiedOnly { get; set; }
    public bool FavoritesOnly { get; set; }
    public string Sort { get; set; } = "relevance";

    public List<Trade> Trades { get; set; } = new();
    public List<City> Cities { get; set; } = new();
    public List<TradesmanCardVm> Tradesmen { get; set; } = new();

    public int OpenCount { get; set; }
    public int ActiveCount { get; set; }
    public int CompletedCount { get; set; }
    public int UnreadMessagesCount { get; set; }
    public bool IsGuest { get; set; }
}

public class TradesmanOptionVm
{
    public int ProfileId { get; set; }
    public string DisplayName { get; set; } = "";
    public string MainTrade { get; set; } = "";
}

public class CreateJobRequestVm
{
    [Required(ErrorMessage = "Enter a job title.")]
    [MaxLength(120)]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Select a trade.")]
    public int TradeId { get; set; }

    [Required(ErrorMessage = "Select a city.")]
    public int CityId { get; set; }

    [Required(ErrorMessage = "Describe the work needed.")]
    [MaxLength(2000)]
    public string Description { get; set; } = "";

    [Required(ErrorMessage = "Pick a preferred date.")]
    public DateOnly PreferredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(2));

    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public bool IsOpenRequest { get; set; } = true;
    public int? DirectTradesmanProfileId { get; set; }
    public List<IFormFile>? Photos { get; set; }
}

public class TradesmanDetailVm
{
    public int ProfileId { get; set; }
    public int UserId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? PhotoPath { get; set; }
    public string? ContactNumber { get; set; }
    public string MainTrade { get; set; } = "";
    public string SkillsText { get; set; } = "";
    public string AreasText { get; set; } = "";
    public string Description { get; set; } = "";
    public int YearsOfExperience { get; set; }
    public Availability Availability { get; set; }
    public bool IsVerified { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public int CompletedJobs { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsGuest { get; set; }

    public List<Service> Services { get; set; } = new();
    public List<ServiceArea> ServiceAreas { get; set; } = new();
    public List<PortfolioPhoto> PortfolioPhotos { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
    public List<Trade> Trades { get; set; } = new();
    public List<City> Cities { get; set; } = new();
    public CreateJobRequestVm QuickRequest { get; set; } = new();
}

public class JobCardVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string CounterpartName { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string CityName { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public JobStatus Status { get; set; }
    public bool IsPendingGroup { get; set; }
    public string? ThumbnailPath { get; set; }
    public bool IsOpenRequest { get; set; }
    public DateTime? MarkedDoneAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CustomerRequestsVm
{
    public string SortDate { get; set; } = "latest";
    public string StatusFilter { get; set; } = "all";
    public List<JobCardVm> Requests { get; set; } = new();
    public CreateJobRequestVm NewRequest { get; set; } = new();
    public List<Trade> Trades { get; set; } = new();
    public List<City> Cities { get; set; } = new();
    public List<TradesmanOptionVm> TradesmenOptions { get; set; } = new();
}

public class CustomerRequestDetailVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string TradeName { get; set; } = "";
    public int TradeId { get; set; }
    public string CityName { get; set; } = "";
    public int CityId { get; set; }
    public string Description { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public bool IsOpenRequest { get; set; }
    public JobStatus Status { get; set; }
    public bool IsPendingGroup { get; set; }
    public DateTime? MarkedDoneAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CreatedAt { get; set; }

    public int? HiredTradesmanUserId { get; set; }
    public int? HiredTradesmanProfileId { get; set; }
    public string? HiredTradesmanName { get; set; }
    public string? HiredTradesmanPhone { get; set; }

    public List<JobPhoto> Photos { get; set; } = new();
    public List<Quote> Quotes { get; set; } = new();
    public Review? ExistingReview { get; set; }

    public bool CanEdit { get; set; }
    public bool CanCancel { get; set; }
    public bool CanConfirmComplete { get; set; }
    public bool CanReview { get; set; }

    public List<Trade> Trades { get; set; } = new();
    public List<City> Cities { get; set; } = new();
}

public class CustomerProfileVm
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Enter your full name.")]
    [MaxLength(100)]
    public string FullName { get; set; } = "";

    public string? Email { get; set; }

    [MaxLength(30)]
    public string? ContactNumber { get; set; }

    public string? PhotoPath { get; set; }
    public string PrimaryCity { get; set; } = "Metro Manila";
    public DateTime CreatedAt { get; set; }

    public int TotalRequests { get; set; }
    public int ActiveRequests { get; set; }
    public int CompletedRequests { get; set; }

    public List<TradesmanCardVm> FavoriteTradesmen { get; set; } = new();

    public bool HasTradesmanProfile { get; set; }
    public string? TradesmanMainTrade { get; set; }
    public List<Trade> AllTrades { get; set; } = new();

    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    [MinLength(8, ErrorMessage = "New password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    public IFormFile? PhotoFile { get; set; }
}
