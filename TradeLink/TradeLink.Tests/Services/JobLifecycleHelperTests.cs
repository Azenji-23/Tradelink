using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TradeLink.Models;
using TradeLink.Services;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Services;

[TestFixture]
public class JobLifecycleHelperTests
{
    private TestDbScope _db = null!;
    private FakeWebHostEnvironment _env = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _env = new FakeWebHostEnvironment();
    }

    [TearDown]
    public void TearDown()
    {
        _env.Dispose();
        _db.Dispose();
    }

    [TestCase(JobStatus.Open, "Open")]
    [TestCase(JobStatus.Accepted, "Accepted")]
    [TestCase(JobStatus.InProgress, "In Progress")]
    [TestCase(JobStatus.Completed, "Completed")]
    [TestCase(JobStatus.Declined, "Declined")]
    [TestCase(JobStatus.Cancelled, "Cancelled")]
    [TestCase(JobStatus.Closed, "Closed")]
    public void FormatStatus_ReturnsExpectedDisplayText(JobStatus status, string expected)
    {
        // Arrange
        var input = status;

        // Act
        var result = JobLifecycleHelper.FormatStatus(input);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase(JobStatus.Open, true)]
    [TestCase(JobStatus.Accepted, true)]
    [TestCase(JobStatus.InProgress, true)]
    [TestCase(JobStatus.Completed, false)]
    [TestCase(JobStatus.Declined, false)]
    [TestCase(JobStatus.Cancelled, false)]
    [TestCase(JobStatus.Closed, false)]
    public void IsPendingGroup_ReturnsTrueOnlyForActiveStatuses(JobStatus status, bool expected)
    {
        // Arrange
        var input = status;

        // Act
        var result = JobLifecycleHelper.IsPendingGroup(input);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void GetUserId_ValidClaim_ReturnsParsedInteger()
    {
        // Arrange
        var principal = ControllerTestHelper.CreatePrincipal(42, "Maria Santos", UserRole.Customer);

        // Act
        var userId = JobLifecycleHelper.GetUserId(principal);

        // Assert
        Assert.That(userId, Is.EqualTo(42));
    }

    [Test]
    public void GetUserId_MissingOrInvalidClaim_ReturnsNull()
    {
        // Arrange
        var anonymous = ControllerTestHelper.CreateAnonymousPrincipal();
        var invalidClaimPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, "not-a-number") },
            "TestAuth"));

        // Act
        var anonymousResult = JobLifecycleHelper.GetUserId(anonymous);
        var invalidResult = JobLifecycleHelper.GetUserId(invalidClaimPrincipal);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(anonymousResult, Is.Null);
            Assert.That(invalidResult, Is.Null);
        });
    }

    [TestCase("photo.jpg")]
    [TestCase("photo.PNG")]
    public async Task SaveImageAsync_ValidJpgAndPng_SavesFileAndReturnsRelativeUploadPath(string fileName)
    {
        // Arrange
        IFormFile file = ControllerTestHelper.CreateFormFile(fileName, 1024);

        // Act
        var relativePath = await JobLifecycleHelper.SaveImageAsync(file, _env, "jobs");

        // Assert
        Assert.That(relativePath, Is.Not.Null);
        Assert.That(relativePath, Does.StartWith("/uploads/jobs/"));
        Assert.That(relativePath, Does.EndWith(Path.GetExtension(fileName).ToLowerInvariant()));

        var diskPath = Path.Combine(_env.WebRootPath, relativePath!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.That(File.Exists(diskPath), Is.True);
    }

    [Test]
    public async Task SaveImageAsync_InvalidInputs_ReturnsNull()
    {
        // Arrange
        var emptyFile = ControllerTestHelper.CreateFormFile("empty.jpg", 0);
        var oversizedFile = ControllerTestHelper.CreateFormFile("huge.jpg", (5 * 1024 * 1024) + 1);
        var gifFile = ControllerTestHelper.CreateFormFile("anim.gif", 100, "image/gif");
        var exeFile = ControllerTestHelper.CreateFormFile("malware.exe", 100, "application/octet-stream");
        var pdfFile = ControllerTestHelper.CreateFormFile("doc.pdf", 100, "application/pdf");

        // Act
        var nullResult = await JobLifecycleHelper.SaveImageAsync(null, _env, "jobs");
        var emptyResult = await JobLifecycleHelper.SaveImageAsync(emptyFile, _env, "jobs");
        var oversizedResult = await JobLifecycleHelper.SaveImageAsync(oversizedFile, _env, "jobs");
        var gifResult = await JobLifecycleHelper.SaveImageAsync(gifFile, _env, "jobs");
        var exeResult = await JobLifecycleHelper.SaveImageAsync(exeFile, _env, "jobs");
        var pdfResult = await JobLifecycleHelper.SaveImageAsync(pdfFile, _env, "jobs");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(nullResult, Is.Null);
            Assert.That(emptyResult, Is.Null);
            Assert.That(oversizedResult, Is.Null);
            Assert.That(gifResult, Is.Null);
            Assert.That(exeResult, Is.Null);
            Assert.That(pdfResult, Is.Null);
        });
    }

    [Test]
    public async Task ApplyAutomaticTransitionsAsync_OpenRequestOlderThan14DaysWithNoAcceptedQuote_ClosesAndNotifiesCustomer()
    {
        // Arrange
        var customer = _db.SeedUser("Ana Reyes", UserRole.Customer, email: "ana@test.com");
        var staleJob = _db.SeedJobRequest(
            customer.Id,
            title: "Old plumbing job",
            status: JobStatus.Open,
            createdAt: DateTime.UtcNow.AddDays(-15));

        // Act
        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db.Context);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(staleJob.Id);
        var notifications = _db.Context.Notifications.Where(n => n.JobRequestId == staleJob.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Closed));
            Assert.That(updated.ClosedAt, Is.Not.Null);
            Assert.That(notifications, Has.Count.EqualTo(1));
            Assert.That(notifications[0].UserId, Is.EqualTo(customer.Id));
            Assert.That(notifications[0].Message, Does.Contain("automatically closed"));
        });
    }

    [Test]
    public async Task ApplyAutomaticTransitionsAsync_OpenRequestWithin14Days_RemainsOpen()
    {
        // Arrange
        var customer = _db.SeedUser("Ben Cruz", UserRole.Customer, email: "ben@test.com");
        var recentJob = _db.SeedJobRequest(
            customer.Id,
            status: JobStatus.Open,
            createdAt: DateTime.UtcNow.AddDays(-10));

        // Act
        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db.Context);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(recentJob.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Open));
            Assert.That(updated.ClosedAt, Is.Null);
            Assert.That(_db.Context.Notifications, Is.Empty);
        });
    }

    [Test]
    public async Task ApplyAutomaticTransitionsAsync_OpenRequestOlderThan14DaysWithAcceptedQuote_RemainsOpen()
    {
        // Arrange
        var customer = _db.SeedUser("Cara Diaz", UserRole.Customer, email: "cara@test.com");
        var (_, profile) = _db.SeedTradesman("Dave Fix", email: "dave@test.com");
        var job = _db.SeedJobRequest(
            customer.Id,
            status: JobStatus.Open,
            createdAt: DateTime.UtcNow.AddDays(-20));
        _db.SeedAcceptedQuote(job.Id, profile.Id);

        // Act
        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db.Context);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.That(updated!.Status, Is.EqualTo(JobStatus.Open));
    }

    [Test]
    public async Task ApplyAutomaticTransitionsAsync_InProgressMarkedDone7DaysAgo_AutoCompletes()
    {
        // Arrange
        var customer = _db.SeedUser("Elena Lim", UserRole.Customer, email: "elena@test.com");
        var job = _db.SeedJobRequest(
            customer.Id,
            status: JobStatus.InProgress,
            markedDoneAt: DateTime.UtcNow.AddDays(-8));

        // Act
        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db.Context);

        // Assert
        var updated = await _db.Context.JobRequests.FindAsync(job.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(updated.CompletedAt, Is.Not.Null);
            Assert.That(updated.ClosedAt, Is.Not.Null);
        });
    }

    [Test]
    public async Task ApplyAutomaticTransitionsAsync_InProgressMarkedDoneRecentlyOrUnmarked_RemainsInProgress()
    {
        // Arrange
        var customer = _db.SeedUser("Faye Tan", UserRole.Customer, email: "faye@test.com");
        var recentDoneJob = _db.SeedJobRequest(
            customer.Id,
            title: "Recent done",
            status: JobStatus.InProgress,
            markedDoneAt: DateTime.UtcNow.AddDays(-3));
        var unmarkedJob = _db.SeedJobRequest(
            customer.Id,
            title: "Still working",
            status: JobStatus.InProgress,
            markedDoneAt: null);

        // Act
        await JobLifecycleHelper.ApplyAutomaticTransitionsAsync(_db.Context);

        // Assert
        var recentUpdated = await _db.Context.JobRequests.FindAsync(recentDoneJob.Id);
        var unmarkedUpdated = await _db.Context.JobRequests.FindAsync(unmarkedJob.Id);
        Assert.Multiple(() =>
        {
            Assert.That(recentUpdated!.Status, Is.EqualTo(JobStatus.InProgress));
            Assert.That(unmarkedUpdated!.Status, Is.EqualTo(JobStatus.InProgress));
        });
    }
}
