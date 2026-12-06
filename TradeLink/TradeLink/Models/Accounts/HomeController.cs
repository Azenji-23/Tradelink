using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;

namespace TradeLink.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _db;

        public HomeController(AppDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(
            string? query,
            int? minRating,
            List<int>? selectedTradeIds,
            List<int>? selectedCityIds,
            decimal? minPrice,
            decimal? maxPrice,
            Availability? availability,
            bool verifiedOnly = false,
            string sort = "relevance")
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole(nameof(UserRole.Tradesman)))
                {
                    return RedirectToAction("Index", "Tradesman");
                }
                if (User.IsInRole(nameof(UserRole.Customer)))
                {
                    return RedirectToAction("Index", "Customer");
                }
            }

            selectedTradeIds ??= new List<int>();
            selectedCityIds ??= new List<int>();

            var trades = await _db.Trades.Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync();
            var cities = await _db.Cities.OrderBy(c => c.Name).ToListAsync();

            var profiles = await _db.TradesmanProfiles
                .AsNoTracking()
                .Include(p => p.User)
                .Include(p => p.MainTrade)
                .Include(p => p.OtherTrades).ThenInclude(ot => ot.Trade)
                .Include(p => p.ServiceAreas).ThenInclude(sa => sa.City)
                .Include(p => p.Services)
                .Include(p => p.PortfolioPhotos)
                .Where(p => p.User != null && p.User.IsVerified && !p.User.IsSuspended && p.User.DeletedAt == null)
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

                var minSvcPrice = p.Services.Where(s => s.StartingPrice.HasValue).Select(s => s.StartingPrice!.Value).DefaultIfEmpty().Min();
                decimal? startingPrice = p.Services.Any(s => s.StartingPrice.HasValue) ? minSvcPrice : null;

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

            var filtered = sort switch
            {
                "rating" => cards.OrderByDescending(x => x.Card.AverageRating).ThenByDescending(x => x.Card.ReviewCount),
                "completed" => cards.OrderByDescending(x => x.Card.CompletedJobs).ThenByDescending(x => x.Card.AverageRating),
                _ => cards.OrderByDescending(x => x.Card.IsVerified).ThenByDescending(x => x.Card.AverageRating)
            };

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
                Sort = sort,
                Trades = trades,
                Cities = cities,
                Tradesmen = filtered.Select(x => x.Card).ToList(),
                IsGuest = true
            });
        }

        public async Task<IActionResult> Tradesman(int id)
        {
            if (User.IsInRole(nameof(UserRole.Tradesman)))
            {
                return RedirectToAction("Index", "Tradesman");
            }
            if (User.IsInRole(nameof(UserRole.Customer)))
            {
                return RedirectToAction("Tradesman", "Customer", new { id });
            }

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

            return View("~/Views/Customer/Tradesman.cshtml", new TradesmanDetailVm
            {
                ProfileId = profile.Id,
                UserId = profile.UserId,
                DisplayName = profile.DisplayName,
                PhotoPath = profile.PhotoPath ?? profile.User?.PhotoPath,
                ContactNumber = null,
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
                IsGuest = true,
                Services = profile.Services,
                ServiceAreas = profile.ServiceAreas,
                PortfolioPhotos = profile.PortfolioPhotos.OrderByDescending(ph => ph.UploadedAt).ToList(),
                Reviews = reviews
            });
        }

        public IActionResult Privacy() => View();

        public IActionResult About() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
