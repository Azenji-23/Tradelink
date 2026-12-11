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

[Authorize(Roles = nameof(UserRole.Tradesman))]
public class TradesmanController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IPasswordHasher<User> _hasher;

    public TradesmanController(AppDbContext db, IWebHostEnvironment env, IPasswordHasher<User> hasher)
    {
        _db = db;
        _env = env;
        _hasher = hasher;
    }

    private async Task<TradesmanProfile> GetOrEnsureProfileAsync(int userId)
    {
        var profile = await _db.TradesmanProfiles
            .Include(p => p.User)
            .Include(p => p.MainTrade)
            .Include(p => p.OtherTrades).ThenInclude(ot => ot.Trade)
            .Include(p => p.ServiceAreas).ThenInclude(sa => sa.City)
            .Include(p => p.Services)
            .Include(p => p.PortfolioPhotos)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile != null) return profile;

        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        var defaultTrade = await _db.Trades.OrderBy(t => t.Id).FirstAsync();
        profile = new TradesmanProfile
        {
            UserId = userId,
            DisplayName = user.FullName,
            MainTradeId = defaultTrade.Id,
            Availability = Availability.Available
        };
        _db.TradesmanProfiles.Add(profile);
        await _db.SaveChangesAsync();
        return await GetOrEnsureProfileAsync(userId);
    }

    // ---------- Tradesman Home / Customer Job Leads (FR-022) ----------

    [HttpGet]
    public async Task<IActionResult> Index(
        string? query,
        List<int>? selectedCityIds,
        List<int>? selectedTradeIds,
        decimal? minPrice,
        decimal? maxPrice,
        string sortDate = "latest")
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        selectedCityIds ??= new List<int>();
        selectedTradeIds ??= new List<int>();

        var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();
        var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();

        var myTradeIds = new HashSet<int> { profile.MainTradeId };
        foreach (var ot in profile.OtherTrades) myTradeIds.Add(ot.TradeId);
        var myCityIds = profile.ServiceAreas.Select(sa => sa.CityId).ToHashSet();

        var openRequests = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer)
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Recipients)
            .Where(j => j.Status == JobStatus.Open
                        && j.CustomerId != uid.Value
                        && j.Customer != null
                        && j.Customer.DeletedAt == null)
            .ToListAsync();

        // Filter to direct invites to this tradesman OR open requests matching their trade/area (excluding declined leads)
        var leads = openRequests.Where(j =>
        {
            var hasDeclined = j.Recipients.Any(r => r.TradesmanProfileId == profile.Id && r.Response == RecipientResponse.Declined);
            if (hasDeclined) return false;

            var isDirectRecipient = j.Recipients.Any(r => r.TradesmanProfileId == profile.Id && r.Response != RecipientResponse.Declined);
            if (!j.IsOpenRequest && !isDirectRecipient) return false;

            if (selectedTradeIds.Count > 0)
            {
                if (!selectedTradeIds.Contains(j.TradeId)) return false;
            }
            else if (!isDirectRecipient && !myTradeIds.Contains(j.TradeId))
            {
                return false;
            }

            if (selectedCityIds.Count > 0)
            {
                if (!selectedCityIds.Contains(j.CityId)) return false;
            }
            else if (!isDirectRecipient && myCityIds.Count > 0 && !myCityIds.Contains(j.CityId))
            {
                return false;
            }

            return true;
        }).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            leads = leads.Where(j =>
                j.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                j.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (j.City?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (j.Trade?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (j.Customer?.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (minPrice.HasValue)
        {
            leads = leads.Where(j => (j.BudgetMax ?? j.BudgetMin ?? 0m) >= minPrice.Value);
        }

        if (maxPrice.HasValue)
        {
            leads = leads.Where(j => (j.BudgetMin ?? j.BudgetMax ?? 0m) <= maxPrice.Value);
        }

        leads = sortDate == "oldest"
            ? leads.OrderBy(j => j.CreatedAt)
            : leads.OrderByDescending(j => j.CreatedAt);

        var leadCards = leads.Select(j => new JobCardVm
        {
            Id = j.Id,
            Title = j.Title,
            CounterpartName = j.Customer?.FullName ?? "Customer",
            TradeName = j.Trade?.Name ?? "",
            CityName = j.City?.Name ?? "",
            PreferredDate = j.PreferredDate,
            BudgetMin = j.BudgetMin,
            BudgetMax = j.BudgetMax,
            Status = j.Status,
            IsPendingGroup = true,
            ThumbnailPath = j.Photos.FirstOrDefault()?.FilePath,
            IsOpenRequest = j.IsOpenRequest,
            CreatedAt = j.CreatedAt
        }).ToList();

        var assignedStatuses = await _db.Quotes
            .AsNoTracking()
            .Where(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted && q.JobRequest != null)
            .Select(q => q.JobRequest!.Status)
            .ToListAsync();

        var reviews = await _db.Reviews
            .AsNoTracking()
            .Where(r => r.TradesmanProfileId == profile.Id)
            .Select(r => r.Rating)
            .ToListAsync();

        var unread = await _db.Messages
            .AsNoTracking()
            .CountAsync(m => m.ReadAt == null && m.SenderId != uid.Value && m.Conversation != null && m.Conversation.TradesmanUserId == uid.Value);

        return View(new TradesmanHomeVm
        {
            Query = query,
            SelectedCityIds = selectedCityIds,
            SelectedTradeIds = selectedTradeIds,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            SortDate = sortDate,
            Cities = cities,
            Trades = trades,
            OpenLeads = leadCards,
            MatchingLeadsCount = leadCards.Count,
            ActiveJobsCount = assignedStatuses.Count(s => s is JobStatus.Accepted or JobStatus.InProgress),
            CompletedJobsCount = assignedStatuses.Count(s => s == JobStatus.Completed),
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(), 1) : 0,
            ReviewCount = reviews.Count,
            UnreadMessagesCount = unread
        });
    }

    [HttpGet]
    public async Task<IActionResult> LeadDetails(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);

        var req = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer)
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Recipients)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (req == null) return NotFound();

        if (req.CustomerId == uid.Value) return Forbid();

        if (!req.IsOpenRequest && !req.Recipients.Any(r => r.TradesmanProfileId == profile.Id))
        {
            return Forbid();
        }

        var recipient = req.Recipients.FirstOrDefault(r => r.TradesmanProfileId == profile.Id);

        return View(new TradesmanLeadDetailVm
        {
            Id = req.Id,
            CustomerId = req.CustomerId,
            CustomerName = req.Customer?.FullName ?? "Customer",
            CustomerContact = req.Status is JobStatus.Accepted or JobStatus.InProgress or JobStatus.Completed
                ? req.Customer?.ContactNumber ?? req.Customer?.MobileNumber
                : null,
            CustomerPhoto = req.Customer?.PhotoPath,
            Title = req.Title,
            TradeName = req.Trade?.Name ?? "",
            CityName = req.City?.Name ?? "",
            PreferredDate = req.PreferredDate,
            BudgetMin = req.BudgetMin,
            BudgetMax = req.BudgetMax,
            Description = req.Description,
            IsOpenRequest = req.IsOpenRequest,
            Status = req.Status,
            AlreadyResponded = recipient?.Response == RecipientResponse.Declined || req.Status != JobStatus.Open,
            Photos = req.Photos,
            QuoteForm = new AcceptQuoteVm
            {
                PriceMin = req.BudgetMin ?? 1000m,
                PriceMax = req.BudgetMax,
                ProposedDateTime = req.PreferredDate.ToDateTime(new TimeOnly(9, 0)),
                ValidDays = 7
            }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptRequest(int id, AcceptQuoteVm quote)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);

        var req = await _db.JobRequests
            .Include(j => j.Recipients)
            .Include(j => j.Quotes)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (req == null) return NotFound();

        if (req.CustomerId == uid.Value) return Forbid();

        if (req.Status != JobStatus.Open)
        {
            TempData["Error"] = "This request is no longer open.";
            return RedirectToAction(nameof(Index));
        }

        if (!req.IsOpenRequest && !req.Recipients.Any(r => r.TradesmanProfileId == profile.Id))
        {
            return Forbid();
        }

        if (quote.PriceMin <= 0 || string.IsNullOrWhiteSpace(quote.ScopeOfWork))
        {
            TempData["Error"] = "Please provide a price and scope of work to accept this job.";
            return RedirectToAction(nameof(LeadDetails), new { id });
        }

        if (quote.PriceMax.HasValue && quote.PriceMax.Value < quote.PriceMin)
        {
            TempData["Error"] = "Maximum price can't be lower than minimum price.";
            return RedirectToAction(nameof(LeadDetails), new { id });
        }

        foreach (var existingQuote in req.Quotes.Where(q => q.Status == QuoteStatus.Pending))
        {
            existingQuote.Status = QuoteStatus.Rejected;
        }

        _db.Quotes.Add(new Quote
        {
            JobRequestId = req.Id,
            TradesmanProfileId = profile.Id,
            PriceMin = quote.PriceMin,
            PriceMax = quote.PriceMax,
            ScopeOfWork = quote.ScopeOfWork.Trim(),
            ProposedDateTime = quote.ProposedDateTime,
            ValidUntil = DateTime.UtcNow.AddDays(Math.Clamp(quote.ValidDays, 1, 60)),
            Status = QuoteStatus.Accepted
        });

        var recipient = req.Recipients.FirstOrDefault(r => r.TradesmanProfileId == profile.Id);
        if (recipient == null)
        {
            _db.JobRequestRecipients.Add(new JobRequestRecipient
            {
                JobRequestId = req.Id,
                TradesmanProfileId = profile.Id,
                Response = RecipientResponse.Accepted,
                RespondedAt = DateTime.UtcNow
            });
        }
        else
        {
            recipient.Response = RecipientResponse.Accepted;
            recipient.RespondedAt = DateTime.UtcNow;
        }

        req.Status = JobStatus.Accepted;
        req.UpdatedAt = DateTime.UtcNow;

        _db.Notifications.Add(new Notification
        {
            UserId = req.CustomerId,
            JobRequestId = req.Id,
            Message = $"{profile.DisplayName} accepted your request \"{req.Title}\"."
        });

        var hasConversation = await _db.Conversations.AnyAsync(c =>
            c.JobRequestId == req.Id && c.CustomerId == req.CustomerId && c.TradesmanUserId == uid.Value);

        if (!hasConversation)
        {
            _db.Conversations.Add(new Conversation
            {
                JobRequestId = req.Id,
                CustomerId = req.CustomerId,
                TradesmanUserId = uid.Value
            });
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Request accepted! Contact details are now unlocked and a conversation is ready.";
        return RedirectToAction(nameof(JobDetails), new { id = req.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineRequest(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);

        var req = await _db.JobRequests
            .Include(j => j.Recipients)
            .FirstOrDefaultAsync(j => j.Id == id);
        if (req == null) return NotFound();

        if (req.CustomerId == uid.Value) return Forbid();

        if (req.Status != JobStatus.Open)
        {
            TempData["Error"] = "This request is no longer open.";
            return RedirectToAction(nameof(Index));
        }

        if (!req.IsOpenRequest && !req.Recipients.Any(r => r.TradesmanProfileId == profile.Id))
        {
            return Forbid();
        }

        var recipient = req.Recipients.FirstOrDefault(r => r.TradesmanProfileId == profile.Id);
        if (recipient == null)
        {
            recipient = new JobRequestRecipient
            {
                JobRequestId = req.Id,
                TradesmanProfileId = profile.Id,
                Response = RecipientResponse.Declined,
                RespondedAt = DateTime.UtcNow
            };
            _db.JobRequestRecipients.Add(recipient);
        }
        else
        {
            recipient.Response = RecipientResponse.Declined;
            recipient.RespondedAt = DateTime.UtcNow;
        }

        if (!req.IsOpenRequest && req.Status == JobStatus.Open &&
            req.Recipients.All(r => r.TradesmanProfileId == profile.Id || r.Response == RecipientResponse.Declined))
        {
            req.Status = JobStatus.Declined;
            req.ClosedAt = DateTime.UtcNow;
            req.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Request declined.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Tradesman Assigned Requests & Lifecycle (Section 5) ----------

    [HttpGet]
    public async Task<IActionResult> Requests(string sortDate = "latest", string status = "all")
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        var profile = await GetOrEnsureProfileAsync(uid.Value);

        var items = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer)
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Quotes)
            .Include(j => j.Recipients)
            .Where(j => j.Quotes.Any(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted)
                        || (!j.IsOpenRequest && j.Recipients.Any(r => r.TradesmanProfileId == profile.Id)))
            .ToListAsync();

        var cards = items.Select(j => new JobCardVm
        {
            Id = j.Id,
            Title = j.Title,
            CounterpartName = j.Customer?.FullName ?? "Customer",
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

        return View(new TradesmanRequestsVm
        {
            SortDate = sortDate,
            StatusFilter = status,
            Jobs = cards.ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> JobDetails(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db);

        var profile = await GetOrEnsureProfileAsync(uid.Value);

        var req = await _db.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer)
            .Include(j => j.Trade)
            .Include(j => j.City)
            .Include(j => j.Photos)
            .Include(j => j.Quotes)
            .Include(j => j.Recipients)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (req == null) return NotFound();

        var acceptedQuote = req.Quotes.FirstOrDefault(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted);
        var recipient = req.Recipients.FirstOrDefault(r => r.TradesmanProfileId == profile.Id);
        var isDirectRecipient = !req.IsOpenRequest && recipient != null;

        if (acceptedQuote == null && !isDirectRecipient)
        {
            return Forbid();
        }

        var review = await _db.Reviews.AsNoTracking().FirstOrDefaultAsync(r => r.JobRequestId == id && r.TradesmanProfileId == profile.Id);

        return View(new TradesmanJobDetailVm
        {
            Id = req.Id,
            CustomerId = req.CustomerId,
            CustomerName = req.Customer?.FullName ?? "Customer",
            CustomerContact = acceptedQuote != null ? (req.Customer?.ContactNumber ?? req.Customer?.MobileNumber) : null,
            CustomerEmail = acceptedQuote != null ? req.Customer?.Email : null,
            Title = req.Title,
            TradeName = req.Trade?.Name ?? "",
            HiredTradesmanName = acceptedQuote != null ? profile.DisplayName : "Pending Acceptance",
            CityName = req.City?.Name ?? "",
            PreferredDate = req.PreferredDate,
            BudgetMin = req.BudgetMin,
            BudgetMax = req.BudgetMax,
            Description = req.Description,
            Status = req.Status,
            IsPendingGroup = JobLifecycleHelper.IsPendingGroup(req.Status),
            MarkedDoneAt = req.MarkedDoneAt,
            CompletedAt = req.CompletedAt,
            CancelReason = req.CancelReason,
            Photos = req.Photos,
            AcceptedQuote = acceptedQuote,
            Review = review,
            CanAcceptDirect = req.Status == JobStatus.Open && isDirectRecipient && recipient!.Response == RecipientResponse.Pending,
            CanStartWork = req.Status == JobStatus.Accepted && acceptedQuote != null,
            CanMarkCompleted = req.Status == JobStatus.InProgress && req.MarkedDoneAt == null && acceptedQuote != null,
            AwaitingCustomerConfirm = req.Status == JobStatus.InProgress && req.MarkedDoneAt != null,
            CanCancel = req.Status == JobStatus.Accepted && acceptedQuote != null
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartWork(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var req = await _db.JobRequests.Include(j => j.Quotes).FirstOrDefaultAsync(j => j.Id == id);
        if (req == null) return NotFound();

        if (!req.Quotes.Any(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted))
        {
            return Forbid();
        }

        if (req.Status != JobStatus.Accepted)
        {
            TempData["Error"] = "Work can only be started on an Accepted job.";
            return RedirectToAction(nameof(JobDetails), new { id });
        }

        req.Status = JobStatus.InProgress;
        req.UpdatedAt = DateTime.UtcNow;

        _db.Notifications.Add(new Notification
        {
            UserId = req.CustomerId,
            JobRequestId = req.Id,
            Message = $"{profile.DisplayName} started work on \"{req.Title}\"."
        });

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Job status updated to In Progress.";
        return RedirectToAction(nameof(JobDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkCompleted(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var req = await _db.JobRequests.Include(j => j.Quotes).FirstOrDefaultAsync(j => j.Id == id);
        if (req == null) return NotFound();

        if (!req.Quotes.Any(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted))
        {
            return Forbid();
        }

        if (req.Status != JobStatus.InProgress)
        {
            TempData["Error"] = "Only In Progress jobs can be marked done.";
            return RedirectToAction(nameof(JobDetails), new { id });
        }

        req.MarkedDoneAt = DateTime.UtcNow;
        req.UpdatedAt = DateTime.UtcNow;

        _db.Notifications.Add(new Notification
        {
            UserId = req.CustomerId,
            JobRequestId = req.Id,
            Message = $"{profile.DisplayName} marked \"{req.Title}\" done. Please confirm completion."
        });

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Marked done! Waiting for customer confirmation (auto-confirms after 7 days).";
        return RedirectToAction(nameof(JobDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelJob(int id, string reason)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var req = await _db.JobRequests.Include(j => j.Quotes).FirstOrDefaultAsync(j => j.Id == id);
        if (req == null) return NotFound();

        if (!req.Quotes.Any(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted))
        {
            return Forbid();
        }

        if (req.Status != JobStatus.Accepted)
        {
            TempData["Error"] = "Only Accepted jobs before work starts can be cancelled by the tradesman.";
            return RedirectToAction(nameof(JobDetails), new { id });
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "A cancellation reason is required.";
            return RedirectToAction(nameof(JobDetails), new { id });
        }

        req.Status = JobStatus.Cancelled;
        req.CancelReason = reason.Trim();
        req.CancelledByUserId = uid.Value;
        req.ClosedAt = DateTime.UtcNow;
        req.UpdatedAt = DateTime.UtcNow;

        _db.Notifications.Add(new Notification
        {
            UserId = req.CustomerId,
            JobRequestId = req.Id,
            Message = $"{profile.DisplayName} cancelled \"{req.Title}\": {req.CancelReason}"
        });

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Job cancelled.";
        return RedirectToAction(nameof(JobDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReplyReview(int reviewId, int jobId, string reply)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.TradesmanProfileId == profile.Id);
        if (review == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(reply))
        {
            review.TradesmanReply = reply.Trim();
            review.RepliedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Notice"] = "Reply posted.";
        }

        return RedirectToAction(nameof(JobDetails), new { id = jobId });
    }

    // ---------- Tradesman Profile & Service Management (FR-007..FR-012) ----------

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var allTrades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
        var allCities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();

        var reviews = await _db.Reviews
            .AsNoTracking()
            .Include(r => r.Customer)
            .Where(r => r.TradesmanProfileId == profile.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var completedJobs = await _db.Quotes
            .AsNoTracking()
            .CountAsync(q => q.TradesmanProfileId == profile.Id && q.Status == QuoteStatus.Accepted && q.JobRequest != null && q.JobRequest.Status == JobStatus.Completed);

        var secondaryNames = profile.OtherTrades
            .Where(ot => ot.Trade != null)
            .Select(ot => ot.Trade!.Name)
            .ToList();

        return View(new TradesmanProfileVm
        {
            ProfileId = profile.Id,
            UserId = profile.UserId,
            DisplayName = profile.DisplayName,
            Email = profile.User?.Email,
            ContactNumber = profile.User?.ContactNumber ?? profile.User?.MobileNumber,
            PhotoPath = profile.PhotoPath ?? profile.User?.PhotoPath,
            MainTradeId = profile.MainTradeId,
            MainTradeName = profile.MainTrade?.Name ?? "Tradesman",
            OtherTradeIds = profile.OtherTrades.Select(ot => ot.TradeId).ToList(),
            SecondaryTradesText = secondaryNames.Count > 0 ? string.Join(", ", secondaryNames) : "None",
            YearsOfExperience = profile.YearsOfExperience,
            Description = profile.Description,
            Availability = profile.Availability,
            IsVerified = profile.IsVerified,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0,
            ReviewCount = reviews.Count,
            CompletedJobs = completedJobs,
            Services = profile.Services.ToList(),
            ServiceAreas = profile.ServiceAreas.ToList(),
            PortfolioPhotos = profile.PortfolioPhotos.OrderByDescending(p => p.UploadedAt).ToList(),
            Reviews = reviews,
            AllTrades = allTrades,
            AllCities = allCities,
            SelectedCityIds = profile.ServiceAreas.Select(sa => sa.CityId).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(TradesmanProfileVm model)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var user = profile.User!;

        if (!string.IsNullOrWhiteSpace(model.DisplayName))
        {
            profile.DisplayName = model.DisplayName.Trim();
            user.FullName = model.DisplayName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(model.ContactNumber))
        {
            user.ContactNumber = model.ContactNumber.Trim();
        }

        if (model.MainTradeId > 0)
        {
            profile.MainTradeId = model.MainTradeId;
        }

        profile.YearsOfExperience = Math.Clamp(model.YearsOfExperience, 0, 70);
        profile.Description = (model.Description ?? "").Trim();
        profile.Availability = model.Availability;

        var existingOthers = await _db.TradesmanTrades.Where(ot => ot.TradesmanProfileId == profile.Id).ToListAsync();
        _db.TradesmanTrades.RemoveRange(existingOthers);
        foreach (var tid in (model.OtherTradeIds ?? new List<int>()).Where(id => id != profile.MainTradeId).Distinct())
        {
            _db.TradesmanTrades.Add(new TradesmanTrade { TradesmanProfileId = profile.Id, TradeId = tid });
        }

        if (model.PhotoFile != null)
        {
            var path = await JobLifecycleHelper.SaveImageAsync(model.PhotoFile, _env, "avatars");
            if (path == null)
            {
                TempData["Error"] = "Photo must be JPG or PNG up to 5 MB.";
                return RedirectToAction(nameof(Profile));
            }
            profile.PhotoPath = path;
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
        TempData["Notice"] = "Tradesman profile updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddService(string name, string description, decimal? startingPrice, RateType? rateType)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Service name is required.";
            return RedirectToAction(nameof(Profile));
        }

        _db.Services.Add(new Service
        {
            TradesmanProfileId = profile.Id,
            Name = name.Trim(),
            Description = (description ?? "").Trim(),
            StartingPrice = startingPrice,
            RateType = rateType
        });
        await _db.SaveChangesAsync();
        TempData["Notice"] = "Service added.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteService(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var svc = await _db.Services.FirstOrDefaultAsync(s => s.Id == id && s.TradesmanProfileId == profile.Id);
        if (svc != null)
        {
            _db.Services.Remove(svc);
            await _db.SaveChangesAsync();
            TempData["Notice"] = "Service removed.";
        }
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateServiceAreas(List<int>? cityIds)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var existing = await _db.ServiceAreas.Where(sa => sa.TradesmanProfileId == profile.Id).ToListAsync();
        _db.ServiceAreas.RemoveRange(existing);

        foreach (var cityId in (cityIds ?? new List<int>()).Distinct())
        {
            _db.ServiceAreas.Add(new ServiceArea
            {
                TradesmanProfileId = profile.Id,
                CityId = cityId,
                TravelRadiusKm = 15
            });
        }

        await _db.SaveChangesAsync();
        TempData["Notice"] = "Service areas updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadPortfolioPhoto(IFormFile? photo, string? caption)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        if (profile.PortfolioPhotos.Count >= 20)
        {
            TempData["Error"] = "Maximum of 20 portfolio photos reached.";
            return RedirectToAction(nameof(Profile));
        }

        var path = await JobLifecycleHelper.SaveImageAsync(photo, _env, "portfolio");
        if (path == null)
        {
            TempData["Error"] = "Please upload a valid JPG or PNG file up to 5 MB.";
            return RedirectToAction(nameof(Profile));
        }

        _db.PortfolioPhotos.Add(new PortfolioPhoto
        {
            TradesmanProfileId = profile.Id,
            FilePath = path,
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim()
        });
        await _db.SaveChangesAsync();
        TempData["Notice"] = "Portfolio photo uploaded.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePortfolioPhoto(int id)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var profile = await GetOrEnsureProfileAsync(uid.Value);
        var photo = await _db.PortfolioPhotos.FirstOrDefaultAsync(p => p.Id == id && p.TradesmanProfileId == profile.Id);
        if (photo != null)
        {
            _db.PortfolioPhotos.Remove(photo);
            await _db.SaveChangesAsync();
            TempData["Notice"] = "Portfolio photo deleted.";
        }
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
