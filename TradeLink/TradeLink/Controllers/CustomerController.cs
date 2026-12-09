using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Controllers;

[Authorize(Roles = nameof(UserRole.Customer))]
public class CustomerController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IPasswordHasher<User> _hasher;

    public CustomerController(AppDbContext db, IWebHostEnvironment env, IPasswordHasher<User> hasher)
    {
        _db = db;
        _env = env;
        _hasher = hasher;
    }

    // ---------- Customer Home / Tradesman Directory (FR-013..FR-017) ----------

    [HttpGet]
    public async Task<IActionResult> Index(
        string? query,
        int? minRating,
        List<int>? selectedTradeIds,
        List<int>? selectedCityIds,
        decimal? minPrice,
        decimal? maxPrice,
        Availability? availability,
        bool verifiedOnly = false,
        bool favoritesOnly = false,
        string sort = "relevance")
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        selectedTradeIds ??= new List<int>();
        selectedCityIds ??= new List<int>();

        var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
        var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();

        var favIds = await _db.Favorites
            .AsNoTracking()
            .Where(f => f.CustomerId == uid.Value)
            .Select(f => f.TradesmanProfileId)
            .ToHashSetAsync();

        var profiles = await _db.TradesmanProfiles
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.MainTrade)
            .Include(p => p.OtherTrades).ThenInclude(ot => ot.Trade)
            .Include(p => p.ServiceAreas).ThenInclude(sa => sa.City)
            .Include(p => p.Services)
            .Include(p => p.PortfolioPhotos)
            .Where(p => p.UserId != uid.Value && p.User != null && p.User.IsVerified && !p.User.IsSuspended && p.User.DeletedAt == null)
            .ToListAsync();

        var reviewsByProfile = await _db.Reviews
            .AsNoTracking()
            .GroupBy(r => r.TradesmanProfileId)
            .Select(g => new { ProfileId = g.Key, Avg = g.Average(x => x.Rating), Count = g.Count() })
            .ToDictionaryAsync(x => x.ProfileId, x => (x.Avg, x.Count));

        var completedByProfile = await _db.Quotes
            .AsNoTracking()
            .Where(q => q.Status == QuoteStatus.Accepted && q.JobRequest != null && q.JobRequest.Status == JobStatus.Completed)
            .GroupBy(q => q.TradesmanProfileId)
            .Select(g => new { ProfileId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ProfileId, x => x.Count);

        var cards = profiles.Select(p =>
        {
            var tradeIds = new List<int> { p.MainTradeId };
            tradeIds.AddRange(p.OtherTrades.Select(ot => ot.TradeId));

            var skillNames = new List<string>();
            if (p.MainTrade != null) skillNames.Add(p.MainTrade.Name);
            skillNames.AddRange(p.OtherTrades.Where(ot => ot.Trade != null).Select(ot => ot.Trade!.Name));

            var areaNames = p.ServiceAreas.Where(sa => sa.City != null).Select(sa => sa.City!.Name).Distinct().ToList();
            var cityIds = p.ServiceAreas.Select(sa => sa.CityId).Distinct().ToList();

            var pricedServices = p.Services.Where(s => s.StartingPrice.HasValue).Select(s => s.StartingPrice!.Value).ToList();
            decimal? startingPrice = pricedServices.Count > 0 ? pricedServices.Min() : null;

            reviewsByProfile.TryGetValue(p.Id, out var rev);
            completedByProfile.TryGetValue(p.Id, out var doneCount);

            return new
            {
                TradeIds = tradeIds,
                CityIds = cityIds,
                Description = p.Description,
                Card = new TradesmanCardVm
                {
                    ProfileId = p.Id,
                    UserId = p.UserId,
                    DisplayName = p.DisplayName,
                    PhotoPath = p.PhotoPath ?? p.User?.PhotoPath,
                    MainTrade = p.MainTrade?.Name ?? "Tradesman",
                    SkillsText = string.Join(", ", skillNames.Distinct()),
                    AreasText = areaNames.Count > 0 ? string.Join(", ", areaNames) : "Metro Manila",
                    StartingPrice = startingPrice,
                    AverageRating = Math.Round(rev.Avg, 1),
                    ReviewCount = rev.Count,
                    CompletedJobs = doneCount,
                    Availability = p.Availability,
                    IsVerified = p.IsVerified,
                    IsFavorite = favIds.Contains(p.Id),
                    JoinedDate = p.User?.CreatedAt ?? DateTime.UtcNow,
                    YearsOfExperience = p.YearsOfExperience,
                    PortfolioPhotos = p.PortfolioPhotos
                        .OrderByDescending(ph => ph.UploadedAt)
                        .Take(4)
                        .Select(ph => ph.FilePath)
                        .ToList(),
                    TotalPortfolioCount = p.PortfolioPhotos.Count,
                    HighlightServices = p.Services
                        .Take(2)
                        .Select(s => s.StartingPrice.HasValue ? $"{s.Name} · ₱{s.StartingPrice.Value:N0}" : s.Name)
                        .ToList()
                }
            };
        }).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            cards = cards.Where(x =>
                x.Card.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Card.SkillsText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Card.AreasText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Description.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (selectedTradeIds.Count > 0)
        {
            cards = cards.Where(x => x.TradeIds.Any(id => selectedTradeIds.Contains(id)));
        }

        if (selectedCityIds.Count > 0)
        {
            cards = cards.Where(x => x.CityIds.Any(id => selectedCityIds.Contains(id)));
        }

        if (minRating.HasValue)
        {
            cards = cards.Where(x => x.Card.AverageRating >= minRating.Value);
        }

        if (minPrice.HasValue)
        {
            cards = cards.Where(x => x.Card.StartingPrice.HasValue && x.Card.StartingPrice.Value >= minPrice.Value);
        }

        if (maxPrice.HasValue)
        {
            cards = cards.Where(x => x.Card.StartingPrice.HasValue && x.Card.StartingPrice.Value <= maxPrice.Value);
        }

        if (availability.HasValue)
        {
            cards = cards.Where(x => x.Card.Availability == availability.Value);
        }

        if (verifiedOnly)
        {
            cards = cards.Where(x => x.Card.IsVerified);
        }

        if (favoritesOnly)
        {
            cards = cards.Where(x => x.Card.IsFavorite);
        }

        var sorted = sort switch
        {
            "rating" => cards.OrderByDescending(x => x.Card.AverageRating).ThenByDescending(x => x.Card.ReviewCount),
            "completed" => cards.OrderByDescending(x => x.Card.CompletedJobs).ThenByDescending(x => x.Card.AverageRating),
            _ => cards.OrderByDescending(x => x.Card.IsVerified).ThenByDescending(x => x.Card.AverageRating)
        };

        var myReqs = await _db.JobRequests
            .AsNoTracking()
            .Where(j => j.CustomerId == uid.Value)
            .Select(j => j.Status)
            .ToListAsync();

        var unread = await _db.Messages
            .AsNoTracking()
            .CountAsync(m => m.ReadAt == null && m.SenderId != uid.Value && m.Conversation != null && m.Conversation.CustomerId == uid.Value);

        return View(new CustomerHomeVm
        {
            Query = query,
            MinRating = minRating,
            SelectedTradeIds = selectedTradeIds,
            SelectedCityIds = selectedCityIds,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            Availability = availability,
            VerifiedOnly = verifiedOnly,
            FavoritesOnly = favoritesOnly,
            Sort = sort,
            Trades = trades,
            Cities = cities,
            Tradesmen = sorted.Select(x => x.Card).ToList(),
            OpenCount = myReqs.Count(s => s == JobStatus.Open),
            ActiveCount = myReqs.Count(s => s is JobStatus.Accepted or JobStatus.InProgress),
            CompletedCount = myReqs.Count(s => s == JobStatus.Completed),
            UnreadMessagesCount = unread,
            IsGuest = false
        });
    }

    [HttpGet]
    public async Task<IActionResult> Tradesman(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await _db.TradesmanProfiles
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.MainTrade)
            .Include(p => p.OtherTrades).ThenInclude(ot => ot.Trade)
            .Include(p => p.Services)
            .Include(p => p.ServiceAreas).ThenInclude(sa => sa.City)
            .Include(p => p.PortfolioPhotos)
            .FirstOrDefaultAsync(p => p.Id == id && p.User != null && p.User.IsVerified && !p.User.IsSuspended && p.User.DeletedAt == null);

        if (profile == null)
        {
            return NotFound();
        }

        if (profile.UserId == uid.Value)
        {
            TempData["Notice"] = "This is your own tradesman profile. Switch to Tradesman mode from your profile to manage it.";
            return RedirectToAction(nameof(Profile));
        }

        var isFav = await _db.Favorites.AnyAsync(f => f.CustomerId == uid.Value && f.TradesmanProfileId == id);

        var reviews = await _db.Reviews
            .AsNoTracking()
            .Include(r => r.Customer)
            .Where(r => r.TradesmanProfileId == id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var completedJobs = await _db.Quotes
            .AsNoTracking()
            .CountAsync(q => q.TradesmanProfileId == id && q.Status == QuoteStatus.Accepted && q.JobRequest != null && q.JobRequest.Status == JobStatus.Completed);

        var skillNames = new List<string>();
        if (profile.MainTrade != null) skillNames.Add(profile.MainTrade.Name);
        skillNames.AddRange(profile.OtherTrades.Where(ot => ot.Trade != null).Select(ot => ot.Trade!.Name));
        var areas = profile.ServiceAreas.Where(sa => sa.City != null).Select(sa => sa.City!.Name).Distinct().ToList();

        var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
        var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();

        return View(new TradesmanDetailVm
        {
            ProfileId = profile.Id,
            UserId = profile.UserId,
            DisplayName = profile.DisplayName,
            PhotoPath = profile.PhotoPath ?? profile.User?.PhotoPath,
            ContactNumber = profile.User?.ContactNumber ?? profile.User?.MobileNumber,
            MainTrade = profile.MainTrade?.Name ?? "Tradesman",
            SkillsText = string.Join(", ", skillNames.Distinct()),
            AreasText = areas.Count > 0 ? string.Join(", ", areas) : "Metro Manila",
            Description = profile.Description,
            YearsOfExperience = profile.YearsOfExperience,
            Availability = profile.Availability,
            IsVerified = profile.IsVerified,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0,
            ReviewCount = reviews.Count,
            CompletedJobs = completedJobs,
            IsFavorite = isFav,
            IsGuest = false,
            Services = profile.Services,
            ServiceAreas = profile.ServiceAreas,
            PortfolioPhotos = profile.PortfolioPhotos.OrderByDescending(ph => ph.UploadedAt).ToList(),
            Reviews = reviews,
            Trades = trades,
            Cities = cities,
            QuickRequest = new CreateJobRequestVm
            {
                TradeId = profile.MainTradeId,
                CityId = profile.ServiceAreas.FirstOrDefault()?.CityId ?? (cities.FirstOrDefault()?.Id ?? 1),
                IsOpenRequest = false,
                DirectTradesmanProfileId = profile.Id
            }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleFavorite(int id, string? returnUrl = null)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var exists = await _db.Favorites.FindAsync(uid.Value, id);
        if (exists != null)
        {
            _db.Favorites.Remove(exists);
        }
        else if (await _db.TradesmanProfiles.AnyAsync(p => p.Id == id && p.UserId != uid.Value))
        {
            _db.Favorites.Add(new Favorite { CustomerId = uid.Value, TradesmanProfileId = id });
        }
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }
        return RedirectToAction(nameof(Tradesman), new { id });
    }

    // ---------- Customer Requests (FR-018..FR-024) ----------

    [HttpGet]
    public async Task<IActionResult> Requests(string sortDate = "latest", string status = "all")
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        var items = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Quotes).ThenInclude(q => q.TradesmanProfile)
            .Where(j => j.CustomerId == uid.Value)
            .ToListAsync();

        var cards = items.Select(j =>
        {
            var acceptedQuote = j.Quotes.FirstOrDefault(q => q.Status == QuoteStatus.Accepted);
            return new JobCardVm
            {
                Id = j.Id,
                Title = j.Title,
                CounterpartName = acceptedQuote?.TradesmanProfile?.DisplayName ?? (j.IsOpenRequest ? "Open Request" : "Direct Request"),
                TradeName = j.Trade?.Name ?? "",
                CityName = j.City?.Name ?? "",
                PreferredDate = j.PreferredDate,
                BudgetMin = j.BudgetMin,
                BudgetMax = j.BudgetMax,
                Status = j.Status,
                IsPendingGroup = JobLifecycleHelper.IsPendingGroup(j.Status),
                ThumbnailPath = j.Photos.FirstOrDefault()?.FilePath,
                IsOpenRequest = j.IsOpenRequest,
                MarkedDoneAt = j.MarkedDoneAt,
                CreatedAt = j.CreatedAt
            };
        }).AsEnumerable();

        if (status == "pending")
        {
            cards = cards.Where(c => c.IsPendingGroup);
        }
        else if (status == "completed")
        {
            cards = cards.Where(c => !c.IsPendingGroup);
        }

        cards = sortDate == "oldest"
            ? cards.OrderBy(c => c.CreatedAt)
            : cards.OrderByDescending(c => c.CreatedAt);

        var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
        var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();
        var tradesmenOptions = await _db.TradesmanProfiles
            .AsNoTracking()
            .Include(p => p.MainTrade)
            .Include(p => p.User)
            .Where(p => p.UserId != uid.Value && p.User != null && p.User.IsVerified && !p.User.IsSuspended && p.User.DeletedAt == null)
            .OrderBy(p => p.DisplayName)
            .Select(p => new TradesmanOptionVm
            {
                ProfileId = p.Id,
                DisplayName = p.DisplayName,
                MainTrade = p.MainTrade != null ? p.MainTrade.Name : ""
            })
            .ToListAsync();

        return View(new CustomerRequestsVm
        {
            SortDate = sortDate,
            StatusFilter = status,
            Requests = cards.ToList(),
            NewRequest = new CreateJobRequestVm
            {
                TradeId = trades.FirstOrDefault()?.Id ?? 1,
                CityId = cities.FirstOrDefault()?.Id ?? 1
            },
            Trades = trades,
            Cities = cities,
            TradesmenOptions = tradesmenOptions
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRequest(CreateJobRequestVm model, bool returnToTradesman = false)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        IActionResult RedirectOnError() =>
            returnToTradesman && model.DirectTradesmanProfileId.HasValue
                ? RedirectToAction(nameof(Tradesman), new { id = model.DirectTradesmanProfileId.Value })
                : RedirectToAction(nameof(Requests));

        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.Description))
        {
            TempData["Error"] = "Please enter a title and description for your request.";
            return RedirectOnError();
        }

        if ((model.BudgetMin.HasValue && model.BudgetMin.Value < 0) ||
            (model.BudgetMax.HasValue && model.BudgetMax.Value < 0))
        {
            TempData["Error"] = "Budget values cannot be negative.";
            return RedirectOnError();
        }

        if (model.BudgetMin.HasValue && model.BudgetMax.HasValue && model.BudgetMin.Value > model.BudgetMax.Value)
        {
            TempData["Error"] = "Minimum budget can't be higher than maximum budget.";
            return RedirectOnError();
        }

        if (!model.IsOpenRequest && !model.DirectTradesmanProfileId.HasValue)
        {
            TempData["Error"] = "Please select a tradesman for a direct request, or choose Open Request.";
            return RedirectOnError();
        }

        if (!model.IsOpenRequest && model.DirectTradesmanProfileId.HasValue &&
            await _db.TradesmanProfiles.AnyAsync(p => p.Id == model.DirectTradesmanProfileId.Value && p.UserId == uid.Value))
        {
            TempData["Error"] = "You cannot send a direct job request to your own tradesman profile.";
            return RedirectOnError();
        }

        var job = new JobRequest
        {
            CustomerId = uid.Value,
            Title = model.Title.Trim(),
            TradeId = model.TradeId,
            CityId = model.CityId,
            Description = model.Description.Trim(),
            PreferredDate = model.PreferredDate,
            BudgetMin = model.BudgetMin,
            BudgetMax = model.BudgetMax,
            IsOpenRequest = model.IsOpenRequest,
            Status = JobStatus.Open
        };

        _db.JobRequests.Add(job);
        await _db.SaveChangesAsync();

        if (model.Photos != null && model.Photos.Count > 0)
        {
            foreach (var file in model.Photos.Take(5))
            {
                var path = await JobLifecycleHelper.SaveImageAsync(file, _env, "jobs");
                if (path != null)
                {
                    _db.JobPhotos.Add(new JobPhoto
                    {
                        JobRequestId = job.Id,
                        FilePath = path
                    });
                }
            }
        }

        if (!model.IsOpenRequest && model.DirectTradesmanProfileId.HasValue)
        {
            var target = await _db.TradesmanProfiles.FirstOrDefaultAsync(p => p.Id == model.DirectTradesmanProfileId.Value);
            if (target != null)
            {
                _db.JobRequestRecipients.Add(new JobRequestRecipient
                {
                    JobRequestId = job.Id,
                    TradesmanProfileId = target.Id,
                    Response = RecipientResponse.Pending
                });
                _db.Notifications.Add(new Notification
                {
                    UserId = target.UserId,
                    JobRequestId = job.Id,
                    Message = $"New direct job request: \"{job.Title}\"."
                });
            }
        }
        else
        {
            var matchingTradesmen = await _db.TradesmanProfiles
                .Where(p => p.MainTradeId == job.TradeId || p.OtherTrades.Any(ot => ot.TradeId == job.TradeId))
                .Select(p => p.UserId)
                .Distinct()
                .ToListAsync();

            foreach (var tUserId in matchingTradesmen)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = tUserId,
                    JobRequestId = job.Id,
                    Message = $"New open job request matching your trade: \"{job.Title}\"."
                });
            }
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Your job request has been submitted.";
        return RedirectToAction(nameof(RequestDetails), new { id = job.Id });
    }

    [HttpGet]
    public async Task<IActionResult> RequestDetails(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        var req = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Quotes).ThenInclude(q => q.TradesmanProfile).ThenInclude(p => p!.User)
            .FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == uid.Value);

        if (req == null)
        {
            return NotFound();
        }

        var acceptedQuote = req.Quotes.FirstOrDefault(q => q.Status == QuoteStatus.Accepted);
        var review = await _db.Reviews.AsNoTracking().FirstOrDefaultAsync(r => r.JobRequestId == id);
        var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
        var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();

        var isPendingGroup = JobLifecycleHelper.IsPendingGroup(req.Status);

        return View(new CustomerRequestDetailVm
        {
            Id = req.Id,
            Title = req.Title,
            TradeName = req.Trade?.Name ?? "",
            TradeId = req.TradeId,
            CityName = req.City?.Name ?? "",
            CityId = req.CityId,
            Description = req.Description,
            PreferredDate = req.PreferredDate,
            BudgetMin = req.BudgetMin,
            BudgetMax = req.BudgetMax,
            IsOpenRequest = req.IsOpenRequest,
            Status = req.Status,
            IsPendingGroup = isPendingGroup,
            MarkedDoneAt = req.MarkedDoneAt,
            CompletedAt = req.CompletedAt,
            CancelReason = req.CancelReason,
            CreatedAt = req.CreatedAt,
            HiredTradesmanUserId = acceptedQuote?.TradesmanProfile?.UserId,
            HiredTradesmanProfileId = acceptedQuote?.TradesmanProfileId,
            HiredTradesmanName = acceptedQuote?.TradesmanProfile?.DisplayName,
            HiredTradesmanPhone = req.Status is JobStatus.Accepted or JobStatus.InProgress or JobStatus.Completed
                ? acceptedQuote?.TradesmanProfile?.User?.ContactNumber ?? acceptedQuote?.TradesmanProfile?.User?.MobileNumber
                : null,
            Photos = req.Photos,
            Quotes = req.Quotes.OrderByDescending(q => q.CreatedAt).ToList(),
            ExistingReview = review,
            CanEdit = req.Status == JobStatus.Open,
            CanCancel = req.Status is JobStatus.Open or JobStatus.Accepted,
            CanConfirmComplete = req.Status == JobStatus.InProgress && req.MarkedDoneAt != null,
            CanReview = req.Status == JobStatus.Completed && review == null && acceptedQuote != null,
            Trades = trades,
            Cities = cities
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditRequest(int id, string title, int tradeId, int cityId, string description, DateOnly preferredDate, decimal? budgetMin, decimal? budgetMax, List<IFormFile>? photos)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var req = await _db.JobRequests.Include(j => j.Photos).FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == uid.Value);
        if (req == null) return NotFound();

        if (req.Status != JobStatus.Open)
        {
            TempData["Error"] = "Only open requests can be edited.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description))
        {
            TempData["Error"] = "Title and description cannot be empty.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        if ((budgetMin.HasValue && budgetMin.Value < 0) ||
            (budgetMax.HasValue && budgetMax.Value < 0))
        {
            TempData["Error"] = "Budget values cannot be negative.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        if (budgetMin.HasValue && budgetMax.HasValue && budgetMin.Value > budgetMax.Value)
        {
            TempData["Error"] = "Minimum budget can't be higher than maximum budget.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        req.Title = title.Trim();
        req.TradeId = tradeId;
        req.CityId = cityId;
        req.Description = description.Trim();
        req.PreferredDate = preferredDate;
        req.BudgetMin = budgetMin;
        req.BudgetMax = budgetMax;
        req.UpdatedAt = DateTime.UtcNow;

        if (photos != null && photos.Count > 0)
        {
            var slotsLeft = Math.Max(0, 5 - req.Photos.Count);
            foreach (var file in photos.Take(slotsLeft))
            {
                var path = await JobLifecycleHelper.SaveImageAsync(file, _env, "jobs");
                if (path != null)
                {
                    _db.JobPhotos.Add(new JobPhoto { JobRequestId = req.Id, FilePath = path });
                }
            }
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Request updated.";
        return RedirectToAction(nameof(RequestDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRequest(int id, string? reason)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var req = await _db.JobRequests
            .Include(j => j.Quotes).ThenInclude(q => q.TradesmanProfile)
            .FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == uid.Value);
        if (req == null) return NotFound();

        if (req.Status is not (JobStatus.Open or JobStatus.Accepted))
        {
            TempData["Error"] = "This request can no longer be cancelled.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        if (req.Status == JobStatus.Accepted && string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "A cancellation reason is required once a tradesman has accepted.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        req.Status = JobStatus.Cancelled;
        req.CancelReason = string.IsNullOrWhiteSpace(reason) ? "Cancelled by customer." : reason.Trim();
        req.CancelledByUserId = uid.Value;
        req.ClosedAt = DateTime.UtcNow;
        req.UpdatedAt = DateTime.UtcNow;

        var accepted = req.Quotes.FirstOrDefault(q => q.Status == QuoteStatus.Accepted);
        if (accepted?.TradesmanProfile != null)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = accepted.TradesmanProfile.UserId,
                JobRequestId = req.Id,
                Message = $"Customer cancelled \"{req.Title}\": {req.CancelReason}"
            });
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Request cancelled.";
        return RedirectToAction(nameof(RequestDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmComplete(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var req = await _db.JobRequests
            .Include(j => j.Quotes).ThenInclude(q => q.TradesmanProfile)
            .FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == uid.Value);
        if (req == null) return NotFound();

        if (req.Status != JobStatus.InProgress || req.MarkedDoneAt == null)
        {
            TempData["Error"] = "The tradesman must mark the job done before you can confirm completion.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        var now = DateTime.UtcNow;
        req.Status = JobStatus.Completed;
        req.CompletedAt = now;
        req.ClosedAt = now;
        req.UpdatedAt = now;

        var accepted = req.Quotes.FirstOrDefault(q => q.Status == QuoteStatus.Accepted);
        if (accepted?.TradesmanProfile != null)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = accepted.TradesmanProfile.UserId,
                JobRequestId = req.Id,
                Message = $"Customer confirmed completion for \"{req.Title}\"."
            });
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Job marked as completed! You can now leave a rating and review.";
        return RedirectToAction(nameof(RequestDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaveReview(int id, int rating, string comment)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var req = await _db.JobRequests
            .Include(j => j.Quotes)
            .FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == uid.Value);
        if (req == null) return NotFound();

        if (req.Status != JobStatus.Completed)
        {
            TempData["Error"] = "You can only review completed jobs.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        if (await _db.Reviews.AnyAsync(r => r.JobRequestId == id))
        {
            TempData["Error"] = "You have already reviewed this job.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        var accepted = req.Quotes.FirstOrDefault(q => q.Status == QuoteStatus.Accepted);
        if (accepted == null)
        {
            TempData["Error"] = "No accepted tradesman found for this job.";
            return RedirectToAction(nameof(RequestDetails), new { id });
        }

        var clampedRating = Math.Clamp(rating, 1, 5);
        _db.Reviews.Add(new Review
        {
            JobRequestId = id,
            CustomerId = uid.Value,
            TradesmanProfileId = accepted.TradesmanProfileId,
            Rating = clampedRating,
            Comment = (comment ?? "").Trim()
        });
        await _db.SaveChangesAsync();

        TempData["Notice"] = "Thank you for leaving a review!";
        return RedirectToAction(nameof(RequestDetails), new { id });
    }

    // ---------- Customer Profile (FR-005, FR-006) ----------

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.TradesmanProfile).ThenInclude(p => p!.MainTrade)
            .FirstOrDefaultAsync(u => u.Id == uid.Value && u.DeletedAt == null);
        if (user == null) return NotFound();

        var allTrades = await _db.Trades.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();

        var jobs = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.City)
            .Where(j => j.CustomerId == uid.Value)
            .OrderByDescending(j => j.CreatedAt)
            .ToListAsync();

        var favProfiles = await _db.Favorites
            .AsNoTracking()
            .Where(f => f.CustomerId == uid.Value)
            .Include(f => f.TradesmanProfile).ThenInclude(p => p!.MainTrade)
            .Include(f => f.TradesmanProfile).ThenInclude(p => p!.User)
            .Select(f => f.TradesmanProfile!)
            .Where(p => p != null && p.User != null && p.User.DeletedAt == null)
            .ToListAsync();

        return View(new CustomerProfileVm
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            ContactNumber = user.ContactNumber ?? user.MobileNumber,
            PhotoPath = user.PhotoPath,
            PrimaryCity = jobs.FirstOrDefault()?.City?.Name ?? "Metro Manila",
            CreatedAt = user.CreatedAt,
            TotalRequests = jobs.Count,
            ActiveRequests = jobs.Count(j => JobLifecycleHelper.IsPendingGroup(j.Status)),
            CompletedRequests = jobs.Count(j => j.Status == JobStatus.Completed),
            HasTradesmanProfile = user.TradesmanProfile != null,
            TradesmanMainTrade = user.TradesmanProfile?.MainTrade?.Name,
            AllTrades = allTrades,
            FavoriteTradesmen = favProfiles.Select(p => new TradesmanCardVm
            {
                ProfileId = p.Id,
                UserId = p.UserId,
                DisplayName = p.DisplayName,
                PhotoPath = p.PhotoPath ?? p.User?.PhotoPath,
                MainTrade = p.MainTrade?.Name ?? "Tradesman",
                Availability = p.Availability,
                IsVerified = p.IsVerified,
                IsFavorite = true
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(CustomerProfileVm model)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == uid.Value && u.DeletedAt == null);
        if (user == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(model.FullName))
        {
            user.FullName = model.FullName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(model.ContactNumber))
        {
            user.ContactNumber = model.ContactNumber.Trim();
        }

        if (model.PhotoFile != null)
        {
            var path = await JobLifecycleHelper.SaveImageAsync(model.PhotoFile, _env, "avatars");
            if (path == null)
            {
                TempData["Error"] = "Profile photo must be JPG or PNG up to 5 MB.";
                return RedirectToAction(nameof(Profile));
            }
            user.PhotoPath = path;
        }

        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            if (model.NewPassword.Length < 8)
            {
                TempData["Error"] = "New password must be at least 8 characters.";
                return RedirectToAction(nameof(Profile));
            }
            if (string.IsNullOrWhiteSpace(model.CurrentPassword) ||
                _hasher.VerifyHashedPassword(user, user.PasswordHash, model.CurrentPassword) == PasswordVerificationResult.Failed)
            {
                TempData["Error"] = "Current password is incorrect.";
                return RedirectToAction(nameof(Profile));
            }
            user.PasswordHash = _hasher.HashPassword(user, model.NewPassword);
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Profile updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccount()
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == uid.Value);
        if (user != null)
        {
            user.DeletedAt = DateTime.UtcNow;
            user.Email = null;
            user.MobileNumber = null;
            user.ContactNumber = null;
            var pendingOtps = await _db.OtpCodes.Where(o => o.UserId == user.Id).ToListAsync();
            if (pendingOtps.Count > 0)
            {
                _db.OtpCodes.RemoveRange(pendingOtps);
            }
            await _db.SaveChangesAsync();
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login", "Account");
    }
}
