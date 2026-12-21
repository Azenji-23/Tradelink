using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Controllers;
using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Controllers;

[TestFixture]
public class TradesmanControllerTests
{
    private TestDbScope _db = null!;
    private FakeWebHostEnvironment _env = null!;
    private User _tradesmanUser = null!;
    private TradesmanProfile _profile = null!;
    private User _customer = null!;
    private TradesmanController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _env = new FakeWebHostEnvironment();
        (_tradesmanUser, _profile) = _db.SeedTradesman("Pedro Plumber", mainTradeId: 1, email: "pedro@test.com", cityIds: new[] { 3 });
        _customer = _db.SeedUser("Carla Customer", UserRole.Customer, email: "carla@test.com");

        _controller = new TradesmanController(_db.Context, _env, _db.PasswordHasher);
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(_tradesmanUser.Id, _tradesmanUser.FullName, UserRole.Tradesman, _tradesmanUser.Email));
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
        _env.Dispose();
        _db.Dispose();
    }

    [Test]
    public async Task Index_ReturnsMatchingOpenLeadsAndDirectInvites_ExcludesDeclinedAndOwnRequests()
    {
        // Arrange
        var matchingOpen = _db.SeedJobRequest(_customer.Id, title: "Matching Open", tradeId: 1, cityId: 3, isOpenRequest: true);
        var directInvite = _db.SeedJobRequest(_customer.Id, title: "Direct Invite", tradeId: 2, cityId: 6, isOpenRequest: false);
        _db.Context.JobRequestRecipients.Add(new JobRequestRecipient { JobRequestId = directInvite.Id, TradesmanProfileId = _profile.Id });

        var declined = _db.SeedJobRequest(_customer.Id, title: "Declined Open", tradeId: 1, cityId: 3, isOpenRequest: true);
        _db.Context.JobRequestRecipients.Add(new JobRequestRecipient { JobRequestId = declined.Id, TradesmanProfileId = _profile.Id, Response = RecipientResponse.Declined });

        _db.SeedJobRequest(_customer.Id, title: "Wrong Trade Open", tradeId: 5, cityId: 3, isOpenRequest: true);
        _db.SeedJobRequest(_tradesmanUser.Id, title: "Own Request", tradeId: 1, cityId: 3, isOpenRequest: true);
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Index(null, null, null, null, null);

        // Assert
        var vm = (result as ViewResult)?.Model as TradesmanHomeVm;
        Assert.That(vm!.OpenLeads.Select(l => l.Id), Is.EquivalentTo(new[] { matchingOpen.Id, directInvite.Id }));
    }

    [Test]
    public async Task AcceptRequest_ValidQuote_UpdatesJobStatusRejectsPendingQuotesCreatesConversationAndNotifiesCustomer()
    {
        // Arrange
        var (_, otherProfile) = _db.SeedTradesman("Other Pro", email: "other@test.com");
        var job = _db.SeedJobRequest(_customer.Id, title: "Pipe burst", tradeId: 1, cityId: 3, isOpenRequest: true);
        var pendingQuote = new Quote
        {
            JobRequestId = job.Id,
            TradesmanProfileId = otherProfile.Id,
            PriceMin = 900m,
            ScopeOfWork = "Temp fix",
            ProposedDateTime = DateTime.UtcNow.AddDays(1),
            ValidUntil = DateTime.UtcNow.AddDays(5),
            Status = QuoteStatus.Pending
        };
        _db.Context.Quotes.Add(pendingQuote);
        await _db.Context.SaveChangesAsync();

        var form = new AcceptQuoteVm
        {
            PriceMin = 1000m,
            PriceMax = 1500m,
            ScopeOfWork = "Full replacement of burst pipe",
            ProposedDateTime = DateTime.UtcNow.AddDays(1),
            ValidDays = 7
        };

        // Act
        var result = await _controller.AcceptRequest(job.Id, form);

        // Assert
        var updatedJob = await _db.Context.JobRequests.FindAsync(job.Id);
        var oldQuote = await _db.Context.Quotes.FindAsync(pendingQuote.Id);
        var acceptedQuote = await _db.Context.Quotes.FirstOrDefaultAsync(q => q.JobRequestId == job.Id && q.TradesmanProfileId == _profile.Id);
        Assert.Multiple(() =>
        {
            Assert.That((result as RedirectToActionResult)?.ActionName, Is.EqualTo("JobDetails"));
            Assert.That(updatedJob!.Status, Is.EqualTo(JobStatus.Accepted));
            Assert.That(oldQuote!.Status, Is.EqualTo(QuoteStatus.Rejected));
            Assert.That(acceptedQuote!.Status, Is.EqualTo(QuoteStatus.Accepted));
            Assert.That(_db.Context.Conversations.Any(c => c.JobRequestId == job.Id && c.TradesmanUserId == _tradesmanUser.Id), Is.True);
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == _customer.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task AcceptRequest_OwnRequestOrUninvitedDirectRequest_ReturnsForbid()
    {
        // Arrange
        var ownJob = _db.SeedJobRequest(_tradesmanUser.Id, isOpenRequest: true);
        var uninvitedDirect = _db.SeedJobRequest(_customer.Id, isOpenRequest: false);
        var form = new AcceptQuoteVm { PriceMin = 500m, ScopeOfWork = "Scope", ProposedDateTime = DateTime.UtcNow.AddDays(1) };

        // Act
        var ownResult = await _controller.AcceptRequest(ownJob.Id, form);
        var uninvitedResult = await _controller.AcceptRequest(uninvitedDirect.Id, form);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(ownResult, Is.InstanceOf<ForbidResult>());
            Assert.That(uninvitedResult, Is.InstanceOf<ForbidResult>());
        });
    }

    [Test]
    public async Task AcceptRequest_InvalidPriceOrEmptyScope_RedirectsToLeadDetailsWithError()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, isOpenRequest: true);
        var badForm = new AcceptQuoteVm { PriceMin = 1000m, PriceMax = 500m, ScopeOfWork = "Fix", ProposedDateTime = DateTime.UtcNow.AddDays(1) };
        var emptyScopeForm = new AcceptQuoteVm { PriceMin = 500m, ScopeOfWork = "   ", ProposedDateTime = DateTime.UtcNow.AddDays(1) };

        // Act
        var invertedResult = await _controller.AcceptRequest(job.Id, badForm);
        var invertedError = _controller.TempData["Error"]?.ToString();
        var emptyResult = await _controller.AcceptRequest(job.Id, emptyScopeForm);
        var emptyError = _controller.TempData["Error"]?.ToString();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That((invertedResult as RedirectToActionResult)?.ActionName, Is.EqualTo("LeadDetails"));
            Assert.That(invertedError, Does.Contain("lower"));
            Assert.That((emptyResult as RedirectToActionResult)?.ActionName, Is.EqualTo("LeadDetails"));
            Assert.That(emptyError, Does.Contain("scope of work"));
        });
    }

    [Test]
    public async Task DeclineRequest_DirectRequestOnlyRecipient_DeclinesAndClosesJob()
    {
        // Arrange
        var directJob = _db.SeedJobRequest(_customer.Id, isOpenRequest: false, status: JobStatus.Open);
        _db.Context.JobRequestRecipients.Add(new JobRequestRecipient
        {
            JobRequestId = directJob.Id,
            TradesmanProfileId = _profile.Id,
            Response = RecipientResponse.Pending
        });
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.DeclineRequest(directJob.Id);

        // Assert
        var updatedJob = await _db.Context.JobRequests.FindAsync(directJob.Id);
        var recipient = await _db.Context.JobRequestRecipients.FindAsync(directJob.Id, _profile.Id);
        Assert.Multiple(() =>
        {
            Assert.That((result as RedirectToActionResult)?.ActionName, Is.EqualTo("Index"));
            Assert.That(recipient!.Response, Is.EqualTo(RecipientResponse.Declined));
            Assert.That(updatedJob!.Status, Is.EqualTo(JobStatus.Declined));
            Assert.That(updatedJob.ClosedAt, Is.Not.Null);
        });
    }

    [Test]
    public async Task StartWork_AcceptedJob_TransitionsToInProgressAndNotifiesCustomer()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Accepted);
        _db.SeedAcceptedQuote(job.Id, _profile.Id);

        // Act
        await _controller.StartWork(job.Id);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.InProgress));
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == _customer.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task StartWork_NonAcceptedJob_RejectsWithError()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.InProgress);
        _db.SeedAcceptedQuote(job.Id, _profile.Id);

        // Act
        await _controller.StartWork(job.Id);

        // Assert
        Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("Accepted"));
    }

    [Test]
    public async Task MarkCompleted_InProgressJob_SetsMarkedDoneAtAndNotifiesCustomer()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.InProgress);
        _db.SeedAcceptedQuote(job.Id, _profile.Id);

        // Act
        await _controller.MarkCompleted(job.Id);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.MarkedDoneAt, Is.Not.Null);
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == _customer.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task CancelJob_AcceptedJobWithReason_CancelsAndNotifiesCustomer()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Accepted);
        _db.SeedAcceptedQuote(job.Id, _profile.Id);

        // Act
        await _controller.CancelJob(job.Id, "Emergency");

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Cancelled));
            Assert.That(updated.CancelReason, Is.EqualTo("Emergency"));
            Assert.That(updated.CancelledByUserId, Is.EqualTo(_tradesmanUser.Id));
            Assert.That(_db.Context.Notifications.Any(n => n.UserId == _customer.Id && n.JobRequestId == job.Id), Is.True);
        });
    }

    [Test]
    public async Task CancelJob_BlankReasonOrInProgressJob_RejectsCancellation()
    {
        // Arrange
        var acceptedJob = _db.SeedJobRequest(_customer.Id, status: JobStatus.Accepted);
        _db.SeedAcceptedQuote(acceptedJob.Id, _profile.Id);
        var inProgressJob = _db.SeedJobRequest(_customer.Id, status: JobStatus.InProgress);
        _db.SeedAcceptedQuote(inProgressJob.Id, _profile.Id);

        // Act
        await _controller.CancelJob(acceptedJob.Id, "   ");
        var blankError = _controller.TempData["Error"]?.ToString();
        await _controller.CancelJob(inProgressJob.Id, "Changed my mind");
        var inProgressError = _controller.TempData["Error"]?.ToString();

        // Assert
        var updatedAccepted = await _db.Context.JobRequests.FindAsync(acceptedJob.Id);
        var updatedInProgress = await _db.Context.JobRequests.FindAsync(inProgressJob.Id);
        Assert.Multiple(() =>
        {
            Assert.That(blankError, Does.Contain("reason"));
            Assert.That(inProgressError, Does.Contain("Accepted"));
            Assert.That(updatedAccepted!.Status, Is.EqualTo(JobStatus.Accepted));
            Assert.That(updatedInProgress!.Status, Is.EqualTo(JobStatus.InProgress));
        });
    }

    [Test]
    public async Task AddService_ValidAndBlankName_PersistsOrRejects()
    {
        // Arrange & Act
        await _controller.AddService("   ", "desc", 500m, RateType.PerProject);
        var blankError = _controller.TempData["Error"]?.ToString();
        await _controller.AddService("Leak Repair", "Kitchen sink leak", 800m, RateType.PerProject);

        // Assert
        var services = await _db.Context.Services.Where(s => s.TradesmanProfileId == _profile.Id).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(blankError, Does.Contain("required"));
            Assert.That(services, Has.Count.EqualTo(1));
            Assert.That(services[0].Name, Is.EqualTo("Leak Repair"));
        });
    }

    [Test]
    public async Task DeleteService_OwnedService_RemovesService()
    {
        // Arrange
        var service = new Service { TradesmanProfileId = _profile.Id, Name = "Pipe Unclog", Description = "Test" };
        _db.Context.Services.Add(service);
        await _db.Context.SaveChangesAsync();

        // Act
        await _controller.DeleteService(service.Id);

        // Assert
        Assert.That(await _db.Context.Services.FindAsync(service.Id), Is.Null);
    }

    [Test]
    public async Task UpdateServiceAreas_ReplacesExistingServiceAreasWithDistinctCities()
    {
        // Arrange & Act
        await _controller.UpdateServiceAreas(new List<int> { 1, 2, 2, 14 });

        // Assert
        var cityIds = await _db.Context.ServiceAreas
            .Where(sa => sa.TradesmanProfileId == _profile.Id)
            .Select(sa => sa.CityId)
            .ToListAsync();
        Assert.That(cityIds, Is.EquivalentTo(new[] { 1, 2, 14 }));
    }

    [Test]
    public async Task UploadPortfolioPhoto_At20PhotoLimit_RejectsWithError()
    {
        // Arrange
        for (var i = 0; i < 20; i++)
        {
            _db.Context.PortfolioPhotos.Add(new PortfolioPhoto
            {
                TradesmanProfileId = _profile.Id,
                FilePath = $"/uploads/portfolio/{i}.jpg"
            });
        }
        await _db.Context.SaveChangesAsync();

        var file = ControllerTestHelper.CreateFormFile("extra.jpg", 128);

        // Act
        await _controller.UploadPortfolioPhoto(file, "One too many");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("20"));
            Assert.That(_db.Context.PortfolioPhotos.Count(p => p.TradesmanProfileId == _profile.Id), Is.EqualTo(20));
        });
    }

    [Test]
    public async Task ReplyReview_OwnedReview_SavesTradesmanReply()
    {
        // Arrange
        var job = _db.SeedJobRequest(_customer.Id, status: JobStatus.Completed);
        var review = new Review
        {
            JobRequestId = job.Id,
            CustomerId = _customer.Id,
            TradesmanProfileId = _profile.Id,
            Rating = 5,
            Comment = "Excellent!"
        };
        _db.Context.Reviews.Add(review);
        await _db.Context.SaveChangesAsync();

        // Act
        await _controller.ReplyReview(review.Id, job.Id, "  Thank you very much!  ");

        // Assert
        var updated = await _db.Context.Reviews.FindAsync(review.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.TradesmanReply, Is.EqualTo("Thank you very much!"));
            Assert.That(updated.RepliedAt, Is.Not.Null);
        });
    }
}
