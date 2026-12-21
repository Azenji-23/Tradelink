using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;

namespace TradeLink.Tests.TestHelpers;

/// <summary>
/// Manages an isolated SQLite in-memory database per test so constraints,
/// unique indexes, composite keys, DeleteBehavior.Restrict, and SeedData match production.
/// </summary>
public sealed class TestDbScope : IDisposable
{
    public SqliteConnection Connection { get; }
    public AppDbContext Context { get; }
    public IPasswordHasher<User> PasswordHasher { get; } = new PasswordHasher<User>();

    public TestDbScope()
    {
        Connection = new SqliteConnection("Data Source=:memory:");
        Connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(Connection)
            .Options;

        Context = new AppDbContext(options);
        Context.Database.EnsureCreated();
    }

    public User SeedUser(
        string fullName,
        UserRole role,
        string? email = null,
        string? mobile = null,
        string password = "Password123!",
        bool isVerified = true,
        bool isSuspended = false,
        DateTime? deletedAt = null,
        string? contactNumber = null)
    {
        var user = new User
        {
            FullName = fullName,
            Role = role,
            Email = email,
            MobileNumber = mobile,
            ContactNumber = contactNumber ?? mobile,
            IsVerified = isVerified,
            IsSuspended = isSuspended,
            DeletedAt = deletedAt
        };
        user.PasswordHash = PasswordHasher.HashPassword(user, password);

        Context.Users.Add(user);
        Context.SaveChanges();
        return user;
    }

    public (User User, TradesmanProfile Profile) SeedTradesman(
        string fullName,
        int mainTradeId = 1,
        string? email = null,
        string? mobile = null,
        bool isVerified = true,
        bool profileVerified = false,
        bool isSuspended = false,
        Availability availability = Availability.Available,
        int[]? cityIds = null,
        int[]? otherTradeIds = null,
        string description = "Experienced tradesman",
        int yearsOfExperience = 5)
    {
        var user = SeedUser(
            fullName: fullName,
            role: UserRole.Tradesman,
            email: email,
            mobile: mobile,
            isVerified: isVerified,
            isSuspended: isSuspended);

        var profile = new TradesmanProfile
        {
            UserId = user.Id,
            DisplayName = fullName,
            MainTradeId = mainTradeId,
            Description = description,
            YearsOfExperience = yearsOfExperience,
            Availability = availability,
            IsVerified = profileVerified
        };

        Context.TradesmanProfiles.Add(profile);
        Context.SaveChanges();

        if (cityIds != null)
        {
            foreach (var cityId in cityIds.Distinct())
            {
                Context.ServiceAreas.Add(new ServiceArea
                {
                    TradesmanProfileId = profile.Id,
                    CityId = cityId,
                    TravelRadiusKm = 15
                });
            }
        }

        if (otherTradeIds != null)
        {
            foreach (var tradeId in otherTradeIds.Where(id => id != mainTradeId).Distinct())
            {
                Context.TradesmanTrades.Add(new TradesmanTrade
                {
                    TradesmanProfileId = profile.Id,
                    TradeId = tradeId
                });
            }
        }

        if (cityIds != null || otherTradeIds != null)
        {
            Context.SaveChanges();
        }

        return (user, profile);
    }

    public JobRequest SeedJobRequest(
        int customerId,
        string title = "Fix leaking pipe",
        int tradeId = 1,
        int cityId = 1,
        bool isOpenRequest = true,
        JobStatus status = JobStatus.Open,
        decimal? budgetMin = 500m,
        decimal? budgetMax = 1500m,
        DateTime? createdAt = null,
        DateTime? markedDoneAt = null,
        DateTime? closedAt = null,
        string description = "Pipe under kitchen sink is leaking.")
    {
        var job = new JobRequest
        {
            CustomerId = customerId,
            Title = title,
            TradeId = tradeId,
            CityId = cityId,
            Description = description,
            PreferredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(3)),
            BudgetMin = budgetMin,
            BudgetMax = budgetMax,
            IsOpenRequest = isOpenRequest,
            Status = status,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            UpdatedAt = createdAt ?? DateTime.UtcNow,
            MarkedDoneAt = markedDoneAt,
            ClosedAt = closedAt
        };

        Context.JobRequests.Add(job);
        Context.SaveChanges();
        return job;
    }

    public Quote SeedAcceptedQuote(
        int jobRequestId,
        int tradesmanProfileId,
        decimal priceMin = 1000m,
        decimal? priceMax = 1500m,
        string scopeOfWork = "Full repair and seal")
    {
        var quote = new Quote
        {
            JobRequestId = jobRequestId,
            TradesmanProfileId = tradesmanProfileId,
            PriceMin = priceMin,
            PriceMax = priceMax,
            ScopeOfWork = scopeOfWork,
            ProposedDateTime = DateTime.UtcNow.AddDays(2),
            ValidUntil = DateTime.UtcNow.AddDays(7),
            Status = QuoteStatus.Accepted
        };

        Context.Quotes.Add(quote);
        Context.SaveChanges();
        return quote;
    }

    public void Dispose()
    {
        Context.Dispose();
        Connection.Dispose();
    }
}
