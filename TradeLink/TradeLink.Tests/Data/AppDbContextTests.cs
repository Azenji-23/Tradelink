using Microsoft.EntityFrameworkCore;
using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Data;

[TestFixture]
public class AppDbContextTests
{
    private TestDbScope _db = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    [Test]
    public async Task DatabaseInitialization_SeedsSixTradesAndSeventeenNcrCities()
    {
        // Arrange & Act
        var trades = await _db.Context.Trades.OrderBy(t => t.Id).ToListAsync();
        var cities = await _db.Context.Cities.OrderBy(c => c.Name).ToListAsync();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(trades, Has.Count.EqualTo(6));
            Assert.That(trades.Select(t => t.Name), Is.EqualTo(new[]
            {
                "Plumber", "Electrician", "Carpenter", "Painter", "Mason", "Welder"
            }));
            Assert.That(cities, Has.Count.EqualTo(17));
            Assert.That(cities.Select(c => c.Name), Does.Contain("Quezon City"));
            Assert.That(cities.Select(c => c.Name), Does.Contain("Pateros"));
        });
    }

    [Test]
    public async Task JobRequestCrud_CreateReadUpdateDelete_PersistsChangesAsync()
    {
        // Arrange
        var customer = _db.SeedUser("Liza Gomez", UserRole.Customer, email: "liza@test.com");

        // Act - Create
        var created = new JobRequest
        {
            CustomerId = customer.Id,
            Title = "Install ceiling fan",
            TradeId = 2,
            CityId = 3,
            Description = "Bedroom ceiling fan installation.",
            PreferredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(5)),
            BudgetMin = 800m,
            BudgetMax = 1500m,
            IsOpenRequest = true,
            Status = JobStatus.Open
        };
        _db.Context.JobRequests.Add(created);
        await _db.Context.SaveChangesAsync();

        // Act - Read
        var read = await _db.Context.JobRequests.FirstOrDefaultAsync(j => j.Id == created.Id);
        Assert.That(read, Is.Not.Null);
        Assert.That(read!.Title, Is.EqualTo("Install ceiling fan"));

        // Act - Update
        read.Title = "Install two ceiling fans";
        read.BudgetMax = 2500m;
        await _db.Context.SaveChangesAsync();

        var updated = await _db.Context.JobRequests.AsNoTracking().FirstAsync(j => j.Id == created.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated.Title, Is.EqualTo("Install two ceiling fans"));
            Assert.That(updated.BudgetMax, Is.EqualTo(2500m));
        });

        // Act - Delete
        _db.Context.JobRequests.Remove(read);
        await _db.Context.SaveChangesAsync();

        // Assert
        var deleted = await _db.Context.JobRequests.FindAsync(created.Id);
        Assert.That(deleted, Is.Null);
    }

    [Test]
    public void UniqueIndex_DuplicateUserEmail_ThrowsDbUpdateException()
    {
        // Arrange
        _db.SeedUser("First User", UserRole.Customer, email: "duplicate@test.com");
        _db.Context.Users.Add(new User
        {
            FullName = "Second User",
            Role = UserRole.Customer,
            Email = "duplicate@test.com",
            PasswordHash = "hash"
        });

        // Act & Assert
        Assert.ThrowsAsync<DbUpdateException>(async () => await _db.Context.SaveChangesAsync());
    }

    [Test]
    public void UniqueIndex_DuplicateReviewForSameJob_ThrowsDbUpdateException()
    {
        // Arrange
        var customer = _db.SeedUser("Rico Vega", UserRole.Customer, email: "rico@test.com");
        var (_, profile) = _db.SeedTradesman("Sam Fix", email: "sam@test.com");
        var job = _db.SeedJobRequest(customer.Id, status: JobStatus.Completed);

        _db.Context.Reviews.Add(new Review
        {
            JobRequestId = job.Id,
            CustomerId = customer.Id,
            TradesmanProfileId = profile.Id,
            Rating = 5,
            Comment = "First review"
        });
        _db.Context.SaveChanges();

        _db.Context.Reviews.Add(new Review
        {
            JobRequestId = job.Id,
            CustomerId = customer.Id,
            TradesmanProfileId = profile.Id,
            Rating = 4,
            Comment = "Duplicate review"
        });

        // Act & Assert
        Assert.ThrowsAsync<DbUpdateException>(async () => await _db.Context.SaveChangesAsync());
    }

    [TestCase(0)]
    [TestCase(6)]
    public void CheckConstraint_ReviewRatingOutOfRange_ThrowsDbUpdateException(int invalidRating)
    {
        // Arrange
        var customer = _db.SeedUser("Tina Ong", UserRole.Customer, email: "tina@test.com");
        var (_, profile) = _db.SeedTradesman("Uly Fix", email: "uly@test.com");
        var job = _db.SeedJobRequest(customer.Id, status: JobStatus.Completed);

        _db.Context.Reviews.Add(new Review
        {
            JobRequestId = job.Id,
            CustomerId = customer.Id,
            TradesmanProfileId = profile.Id,
            Rating = invalidRating,
            Comment = "Invalid rating"
        });

        // Act & Assert
        Assert.ThrowsAsync<DbUpdateException>(async () => await _db.Context.SaveChangesAsync());
    }

    [Test]
    public async Task DeleteBehaviorRestrict_HardDeletingUserWithJobRequest_ThrowsDbUpdateException()
    {
        // Arrange
        var customer = _db.SeedUser("Victor Dy", UserRole.Customer, email: "victor@test.com");
        _db.SeedJobRequest(customer.Id);
        _db.Context.ChangeTracker.Clear();

        var detachedCustomer = await _db.Context.Users.FindAsync(customer.Id);
        _db.Context.Users.Remove(detachedCustomer!);

        // Act & Assert
        Assert.ThrowsAsync<DbUpdateException>(async () => await _db.Context.SaveChangesAsync());
    }
}
