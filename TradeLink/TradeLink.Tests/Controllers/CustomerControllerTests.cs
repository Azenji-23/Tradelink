using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Controllers;
using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Controllers;

[TestFixture]
public class CustomerControllerTests
{
    private TestDbScope _db = null!;
    private FakeWebHostEnvironment _env = null!;
    private FakeAuthenticationService _auth = null!;
    private User _customer = null!;
    private CustomerController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _env = new FakeWebHostEnvironment();
        _customer = _db.SeedUser("Customer One", UserRole.Customer, email: "customer@test.com", password: "Password123!");
        _controller = new CustomerController(_db.Context, _env, _db.PasswordHasher);
        _auth = ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(_customer.Id, _customer.FullName, UserRole.Customer, _customer.Email));
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
        _env.Dispose();
        _db.Dispose();
    }

    [Test]
    public async Task Index_AppliesSearchTradeCityAvailabilityVerifiedAndFavoriteFilters()
    {
        // Arrange
        var (_, target) = _db.SeedTradesman(
            "Mario Plumber",
            mainTradeId: 1,
            email: "mario@test.com",
            profileVerified: true,
            availability: Availability.Available,
            cityIds: new[] { 3 });
        _db.SeedTradesman(
            "Luigi Electrician",
            mainTradeId: 2,
            email: "luigi@test.com",
            profileVerified: false,
            availability: Availability.Busy,
            cityIds: new[] { 6 });
        _db.Context.Favorites.Add(new Favorite { CustomerId = _customer.Id, TradesmanProfileId = target.Id });
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Index(
            query: "Mario",
            minRating: null,
            selectedTradeIds: new List<int> { 1 },
            selectedCityIds: new List<int> { 3 },
            minPrice: null,
            maxPrice: null,
            availability: Availability.Available,
            verifiedOnly: true,
            favoritesOnly: true);

        // Assert
        var view = result as ViewResult;
        var vm = view?.Model as CustomerHomeVm;
        Assert.That(vm, Is.Not.Null);
        Assert.That(vm!.Tradesmen.Select(t => t.ProfileId), Is.EqualTo(new[] { target.Id }));
    }

    [Test]
    public async Task Index_ExcludesOwnProfileAndUnverifiedOrSuspendedTradesmen()
    {
        // Arrange
        var ownProfile = new TradesmanProfile
        {
            UserId = _customer.Id,
            DisplayName = "Own Tradesman Profile",
            MainTradeId = 1
        };
        _db.Context.TradesmanProfiles.Add(ownProfile);
        await _db.Context.SaveChangesAsync();

        var (_, active) = _db.SeedTradesman("Active Pro", email: "active@test.com", isVerified: true, isSuspended: false);
        _db.SeedTradesman("Unverified Pro", email: "unver@test.com", isVerified: false);
        _db.SeedTradesman("Suspended Pro", email: "susp@test.com", isVerified: true, isSuspended: true);

        // Act
        var result = await _controller.Index(null, null, null, null, null, null, null);

        // Assert
        var vm = (result as ViewResult)?.Model as CustomerHomeVm;
        Assert.That(vm!.Tradesmen.Select(t => t.ProfileId), Is.EqualTo(new[] { active.Id }));
    }

    [Test]
    public async Task Tradesman_NonExistentId_ReturnsNotFound()
    {
        // Arrange
        const int missingId = 9999;

        // Act
        var result = await _controller.Tradesman(missingId);

        // Assert
        Assert.That(result, Is.InstanceOf<NotFoundResult>());
    }

    [Test]
    public async Task Tradesman_OwnProfile_RedirectsToCustomerProfileWithNotice()
    {
        // Arrange
        var ownProfile = new TradesmanProfile
        {
            UserId = _customer.Id,
            DisplayName = "My Side Hustle",
            MainTradeId = 1
        };
        _db.Context.TradesmanProfiles.Add(ownProfile);
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Tradesman(ownProfile.Id);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("Profile"));
            Assert.That(_controller.TempData["Notice"], Is.Not.Null);
        });
    }

    [Test]
    public async Task ToggleFavorite_AddsRemovesAndBlocksSelfFavorite()
    {
        // Arrange
        var (_, target) = _db.SeedTradesman("Fav Pro", email: "fav@test.com");
        var ownProfile = new TradesmanProfile { UserId = _customer.Id, DisplayName = "Self", MainTradeId = 1 };
        _db.Context.TradesmanProfiles.Add(ownProfile);
        await _db.Context.SaveChangesAsync();

        // Act - Add
        await _controller.ToggleFavorite(target.Id);
        var addedExists = await _db.Context.Favorites.AnyAsync(f => f.CustomerId == _customer.Id && f.TradesmanProfileId == target.Id);

        // Act - Remove
        await _controller.ToggleFavorite(target.Id);
        var afterRemoveExists = await _db.Context.Favorites.AnyAsync(f => f.CustomerId == _customer.Id && f.TradesmanProfileId == target.Id);

        // Act - Self favorite attempt
        await _controller.ToggleFavorite(ownProfile.Id);
        var selfFavExists = await _db.Context.Favorites.AnyAsync(f => f.CustomerId == _customer.Id && f.TradesmanProfileId == ownProfile.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(addedExists, Is.True);
            Assert.That(afterRemoveExists, Is.False);
            Assert.That(selfFavExists, Is.False);
        });
    }

    [Test]
    public async Task CreateRequest_ValidOpenRequest_CreatesJobAndNotifiesMatchingTradesmen()
    {
        // Arrange
        var (plumber, _) = _db.SeedTradesman("Plumber Pro", mainTradeId: 1, email: "p1@test.com");
        var (electrician, _) = _db.SeedTradesman("Electrician Pro", mainTradeId: 2, email: "e1@test.com");
        var model = new CreateJobRequestVm
        {
            Title = "Fix leaking faucet",
            TradeId = 1,
            CityId = 3,
            Description = "Kitchen faucet drips constantly.",
            PreferredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(3)),
            BudgetMin = 500m,
            BudgetMax = 1200m,
            IsOpenRequest = true
        };

        // Act
        var result = await _controller.CreateRequest(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        var job = await _db.Context.JobRequests.FirstOrDefaultAsync(j => j.Title == "Fix leaking faucet");
        var notifiedIds = await _db.Context.Notifications.Where(n => n.JobRequestId == job!.Id).Select(n => n.UserId).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("RequestDetails"));
            Assert.That(job, Is.Not.Null);
            Assert.That(notifiedIds, Does.Contain(plumber.Id));
            Assert.That(notifiedIds, Does.Not.Contain(electrician.Id));
        });
    }

    [Test]
    public async Task CreateRequest_ValidDirectRequest_CreatesRecipientAndNotifiesTargetTradesman()
    {
        // Arrange
        var (tradesman, profile) = _db.SeedTradesman("Direct Pro", mainTradeId: 1, email: "dir@test.com");
        var model = new CreateJobRequestVm
        {
            Title = "Replace water heater",
            TradeId = 1,
            CityId = 3,
            Description = "Install new heater unit.",
            PreferredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(4)),
            IsOpenRequest = false,
            DirectTradesmanProfileId = profile.Id
        };

        // Act
        var result = await _controller.CreateRequest(model);

        // Assert
        var job = await _db.Context.JobRequests.Include(j => j.Recipients).FirstOrDefaultAsync(j => j.Title == "Replace water heater");
        Assert.Multiple(() =>
        {
            Assert.That((result as RedirectToActionResult)?.ActionName, Is.EqualTo("RequestDetails"));
            Assert.That(job, Is.Not.Null);
            Assert.That(job!.Recipients.Any(r => r.TradesmanProfileId == profile.Id && r.Response == RecipientResponse.Pending), Is.True);
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == tradesman.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task CreateRequest_NegativeOrInvertedBudget_RejectsWithTempDataError()
    {
        // Arrange
        var negativeModel = new CreateJobRequestVm
        {
            Title = "Bad negative budget",
            TradeId = 1,
            CityId = 1,
            Description = "Test",
            BudgetMin = -100m,
            IsOpenRequest = true
        };
        var invertedModel = new CreateJobRequestVm
        {
            Title = "Bad inverted budget",
            TradeId = 1,
            CityId = 1,
            Description = "Test",
            BudgetMin = 2000m,
            BudgetMax = 500m,
            IsOpenRequest = true
        };

        // Act
        await _controller.CreateRequest(negativeModel);
        var negativeError = _controller.TempData["Error"]?.ToString();
        await _controller.CreateRequest(invertedModel);
        var invertedError = _controller.TempData["Error"]?.ToString();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(negativeError, Does.Contain("negative"));
            Assert.That(invertedError, Does.Contain("higher"));
            Assert.That(_db.Context.JobRequests, Is.Empty);
        });
    }

    [Test]
    public async Task CreateRequest_DirectRequestToOwnProfile_RejectsWithTempDataError()
    {
        // Arrange
        var ownProfile = new TradesmanProfile { UserId = _customer.Id, DisplayName = "Self Pro", MainTradeId = 1 };
        _db.Context.TradesmanProfiles.Add(ownProfile);
        await _db.Context.SaveChangesAsync();

        var model = new CreateJobRequestVm
        {
            Title = "Self hire attempt",
            TradeId = 1,
            CityId = 1,
            Description = "Hiring myself",
            IsOpenRequest = false,
            DirectTradesmanProfileId = ownProfile.Id
        };

        // Act
        await _controller.CreateRequest(model);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("own tradesman profile"));
            Assert.That(_db.Context.JobRequests, Is.Empty);
        });
    }

    [Test]
    public async Task EditRequest_OpenJob_UpdatesFields()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, title: "Old Title", status: JobStatus.Open);

        // Act
        var result = await _controller.EditRequest(
            job.Id, "New Title", 2, 5, "Updated desc",
            DateOnly.FromDateTime(DateTime.Today.AddDays(6)), 1000m, 2000m, null);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That((result as RedirectToActionResult)?.ActionName, Is.EqualTo("RequestDetails"));
            Assert.That(updated!.Title, Is.EqualTo("New Title"));
            Assert.That(updated.TradeId, Is.EqualTo(2));
            Assert.That(updated.CityId, Is.EqualTo(5));
            Assert.That(updated.BudgetMax, Is.EqualTo(2000m));
        });
    }

    [Test]
    public async Task EditRequest_AcceptedJob_RejectsEditWithError()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, title: "Locked Title", status: JobStatus.Accepted);

        // Act
        await _controller.EditRequest(
            job.Id, "Changed Title", 1, 1, "Changed",
            DateOnly.FromDateTime(DateTime.Today.AddDays(6)), 500m, 1000m, null);

        // Assert
        var unchanged = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(unchanged!.Title, Is.EqualTo("Locked Title"));
            Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("Only open"));
        });
    }

    [Test]
    public async Task CancelRequest_AcceptedJobWithoutReason_RejectsCancellation()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Accepted);

        // Act
        await _controller.CancelRequest(job.Id, reason: "   ");

        // Assert
        var unchanged = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(unchanged!.Status, Is.EqualTo(JobStatus.Accepted));
            Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("reason is required"));
        });
    }

    [Test]
    public async Task CancelRequest_AcceptedJobWithReason_CancelsAndNotifiesTradesman()
    {
        // Arrange
        var (tradesman, profile) = _db.SeedTradesman("Hired Pro", email: "hired@test.com");
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Accepted);
        _db.SeedAcceptedQuote(job.Id, profile.Id);

        // Act
        await _controller.CancelRequest(job.Id, reason: "Schedule conflict");

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Cancelled));
            Assert.That(updated.CancelReason, Is.EqualTo("Schedule conflict"));
            Assert.That(updated.ClosedAt, Is.Not.Null);
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == tradesman.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task ConfirmComplete_InProgressMarkedDone_CompletesJobAndNotifiesTradesman()
    {
        // Arrange
        var (tradesman, profile) = _db.SeedTradesman("Finisher Pro", email: "fin@test.com");
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.InProgress, markedDoneAt: DateTime.UtcNow);
        _db.SeedAcceptedQuote(job.Id, profile.Id);

        // Act
        await _controller.ConfirmComplete(job.Id);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(updated.CompletedAt, Is.Not.Null);
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == tradesman.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task ConfirmComplete_NotMarkedDone_RejectsWithError()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.InProgress, markedDoneAt: null);

        // Act
        await _controller.ConfirmComplete(job.Id);

        // Assert
        var unchanged = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(unchanged!.Status, Is.EqualTo(JobStatus.InProgress));
            Assert.That(_controller.TempData["Error"], Is.Not.Null);
        });
    }

    [Test]
    public async Task LeaveReview_CompletedJob_CreatesReviewAndClampsRatingToRange()
    {
        // Arrange
        var (_, profile) = _db.SeedTradesman("Reviewed Pro", email: "rev@test.com");
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Completed);
        _db.SeedAcceptedQuote(job.Id, profile.Id);

        // Act
        await _controller.LeaveReview(job.Id, rating: 10, comment: "  Great work!  ");

        // Assert
        var review = await _db.Context.Reviews.FirstOrDefaultAsync(r => r.JobRequestId == job.Id);
        Assert.That(review, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(review!.Rating, Is.EqualTo(5));
            Assert.That(review.Comment, Is.EqualTo("Great work!"));
            Assert.That(review.TradesmanProfileId, Is.EqualTo(profile.Id));
        });
    }

    [Test]
    public async Task LeaveReview_AlreadyReviewedOrNonCompletedJob_RejectsWithError()
    {
        // Arrange
        var (_, profile) = _db.SeedTradesman("Rev Pro 2", email: "rev2@test.com");
        var openJob = _db.SeedJobRequest(_customer.Id, status: JobStatus.Open);
        var doneJob = _db.SeedJobRequest(_customer.Id, status: JobStatus.Completed);
        _db.SeedAcceptedQuote(doneJob.Id, profile.Id);
        await _controller.LeaveReview(doneJob.Id, 5, "First review");

        // Act
        await _controller.LeaveReview(openJob.Id, 5, "Too early");
        var openError = _controller.TempData["Error"]?.ToString();
        await _controller.LeaveReview(doneJob.Id, 4, "Duplicate");
        var dupError = _controller.TempData["Error"]?.ToString();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(openError, Does.Contain("completed"));
            Assert.That(dupError, Does.Contain("already reviewed"));
            Assert.That(_db.Context.Reviews.Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task UpdateProfile_WrongCurrentPasswordOrShortNewPassword_RejectsPasswordUpdate()
    {
        // Arrange
        var shortPwdModel = new CustomerProfileVm { FullName = "Customer One", CurrentPassword = "Password123!", NewPassword = "short" };
        var wrongCurrentModel = new CustomerProfileVm { FullName = "Customer One", CurrentPassword = "WrongPassword!", NewPassword = "NewValidPassword1!" };

        // Act
        await _controller.UpdateProfile(shortPwdModel);
        var shortError = _controller.TempData["Error"]?.ToString();
        await _controller.UpdateProfile(wrongCurrentModel);
        var wrongError = _controller.TempData["Error"]?.ToString();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(shortError, Does.Contain("8 characters"));
            Assert.That(wrongError, Does.Contain("incorrect"));
        });
    }

    [Test]
    public async Task DeleteAccount_SoftDeletesUserClearsUniqueIdentifiersRemovesOtpsAndSignsOut()
    {
        // Arrange
        _db.Context.OtpCodes.Add(new OtpCode { UserId = _customer.Id, Code = "123456", ExpiresAt = DateTime.UtcNow.AddMinutes(5) });
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.DeleteAccount();

        // Assert
        var deletedUser = await _db.Context.Users.FindAsync(_customer.Id);
        Assert.Multiple(() =>
        {
            Assert.That((result as RedirectToActionResult)?.ActionName, Is.EqualTo("Login"));
            Assert.That(deletedUser!.DeletedAt, Is.Not.Null);
            Assert.That(deletedUser.Email, Is.Null);
            Assert.That(deletedUser.MobileNumber, Is.Null);
            Assert.That(deletedUser.ContactNumber, Is.Null);
            Assert.That(_db.Context.OtpCodes.Any(o => o.UserId == _customer.Id), Is.False);
            Assert.That(_auth.SignOutCalls, Has.Count.EqualTo(1));
        });
    }
}
