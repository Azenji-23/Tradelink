using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Controllers;
using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Controllers;

[TestFixture]
public class MessagesControllerTests
{
    private TestDbScope _db = null!;
    private FakeWebHostEnvironment _env = null!;
    private User _customer = null!;
    private User _tradesman = null!;
    private MessagesController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _env = new FakeWebHostEnvironment();
        _customer = _db.SeedUser("Msg Customer", UserRole.Customer, email: "mc@test.com");
        (_tradesman, _) = _db.SeedTradesman("Msg Tradesman", email: "mt@test.com");

        _controller = new MessagesController(_db.Context, _env);
        ControllerTestHelper.ConfigureController(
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
    public async Task Index_MarksCounterpartUnreadMessagesAsRead_AndExcludesJobsClosedOver12MonthsAgo()
    {
        // Arrange
        var activeJob = _db.SeedJobRequest(_customer.Id, title: "Active Job", status: JobStatus.InProgress);
        var oldJob = _db.SeedJobRequest(_customer.Id, title: "Old Job", status: JobStatus.Closed, closedAt: DateTime.UtcNow.AddMonths(-13));

        var activeConv = new Conversation { CustomerId = _customer.Id, TradesmanUserId = _tradesman.Id, JobRequestId = activeJob.Id };
        var oldConv = new Conversation { CustomerId = _customer.Id, TradesmanUserId = _tradesman.Id, JobRequestId = oldJob.Id };
        _db.Context.Conversations.AddRange(activeConv, oldConv);
        await _db.Context.SaveChangesAsync();

        var unreadMsg = new Message { ConversationId = activeConv.Id, SenderId = _tradesman.Id, Body = "Hello!", ReadAt = null };
        _db.Context.Messages.Add(unreadMsg);
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Index(activeConv.Id, null);

        // Assert
        var vm = (result as ViewResult)?.Model as MessagesIndexVm;
        var reloadedMsg = await _db.Context.Messages.FindAsync(unreadMsg.Id);
        Assert.Multiple(() =>
        {
            Assert.That(vm!.Contacts.Select(c => c.ConversationId), Is.EqualTo(new[] { activeConv.Id }));
            Assert.That(reloadedMsg!.ReadAt, Is.Not.Null);
            Assert.That(vm.ActiveContact!.UnreadCount, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Send_ValidMessage_PersistsMessageAndRedirects()
    {
        // Arrange
        var conv = new Conversation { CustomerId = _customer.Id, TradesmanUserId = _tradesman.Id };
        _db.Context.Conversations.Add(conv);
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Send(conv.Id, "  Can you come tomorrow?  ", null);

        // Assert
        var redirect = result as RedirectToActionResult;
        var msg = await _db.Context.Messages.FirstOrDefaultAsync(m => m.ConversationId == conv.Id);
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("Index"));
            Assert.That(msg, Is.Not.Null);
            Assert.That(msg!.Body, Is.EqualTo("Can you come tomorrow?"));
            Assert.That(msg.SenderId, Is.EqualTo(_customer.Id));
        });
    }

    [Test]
    public async Task Send_NonParticipant_ReturnsForbid()
    {
        // Arrange
        var outsider = _db.SeedUser("Outsider", UserRole.Customer, email: "outsider@test.com");
        var conv = new Conversation { CustomerId = outsider.Id, TradesmanUserId = _tradesman.Id };
        _db.Context.Conversations.Add(conv);
        await _db.Context.SaveChangesAsync();

        // Act
        var result = await _controller.Send(conv.Id, "Sneaking in", null);

        // Assert
        Assert.That(result, Is.InstanceOf<ForbidResult>());
    }

    [Test]
    public async Task Send_EmptyBodyAndNoAttachment_DoesNotPersistMessage()
    {
        // Arrange
        var conv = new Conversation { CustomerId = _customer.Id, TradesmanUserId = _tradesman.Id };
        _db.Context.Conversations.Add(conv);
        await _db.Context.SaveChangesAsync();

        // Act
        await _controller.Send(conv.Id, "   ", null);

        // Assert
        Assert.That(_db.Context.Messages, Is.Empty);
    }

    [Test]
    public async Task Send_InvalidAttachmentExtension_SetsErrorAndDoesNotPersistMessage()
    {
        // Arrange
        var conv = new Conversation { CustomerId = _customer.Id, TradesmanUserId = _tradesman.Id };
        _db.Context.Conversations.Add(conv);
        await _db.Context.SaveChangesAsync();
        var badFile = ControllerTestHelper.CreateFormFile("script.exe", 128, "application/octet-stream");

        // Act
        await _controller.Send(conv.Id, "See attached", badFile);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_controller.TempData["Error"]?.ToString(), Does.Contain("JPG or PNG"));
            Assert.That(_db.Context.Messages, Is.Empty);
        });
    }

    [Test]
    public async Task StartConversation_CustomerToTradesman_CreatesAndReusesExistingConversation()
    {
        // Arrange
        var firstCall = await _controller.StartConversation(_tradesman.Id);
        var firstId = (int)(firstCall as RedirectToActionResult)!.RouteValues!["conversationId"]!;

        // Act
        var secondCall = await _controller.StartConversation(_tradesman.Id);
        var secondId = (int)(secondCall as RedirectToActionResult)!.RouteValues!["conversationId"]!;

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(secondId, Is.EqualTo(firstId));
            Assert.That(_db.Context.Conversations.Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task StartConversation_SelfTarget_ReturnsForbid()
    {
        // Arrange & Act
        var result = await _controller.StartConversation(_customer.Id);

        // Assert
        Assert.That(result, Is.InstanceOf<ForbidResult>());
    }
}
