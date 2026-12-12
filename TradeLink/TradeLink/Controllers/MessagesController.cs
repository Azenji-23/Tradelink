using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Controllers;

[Authorize(Roles = "Customer,Tradesman")]
public class MessagesController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public MessagesController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? conversationId, string? q)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var isCustomer = User.IsInRole(nameof(UserRole.Customer));
        var cutoff = DateTime.UtcNow.AddMonths(-12); // FR-029: 12-month history retention

        var conversations = await _db.Conversations
            .Include(c => c.Customer)
            .Include(c => c.TradesmanUser).ThenInclude(u => u!.TradesmanProfile)
            .Include(c => c.JobRequest).ThenInclude(j => j!.Trade)
            .Include(c => c.JobRequest).ThenInclude(j => j!.City)
            .Include(c => c.Messages).ThenInclude(m => m.Attachments)
            .Where(c => (isCustomer ? c.CustomerId == uid.Value : c.TradesmanUserId == uid.Value)
                        && (c.JobRequest == null || c.JobRequest.ClosedAt == null || c.JobRequest.ClosedAt >= cutoff))
            .ToListAsync();

        var contactItems = conversations.Select(c =>
        {
            var counterpart = c.CustomerId == uid.Value ? c.TradesmanUser : c.Customer;
            var counterpartPhoto = c.CustomerId == uid.Value
                ? counterpart?.TradesmanProfile?.PhotoPath ?? counterpart?.PhotoPath
                : counterpart?.PhotoPath;
            var latest = c.Messages.OrderByDescending(m => m.SentAt).FirstOrDefault();
            var unread = c.Messages.Count(m => m.ReadAt == null && m.SenderId != uid.Value);

            return new ConversationItemVm
            {
                ConversationId = c.Id,
                CounterpartUserId = counterpart?.Id ?? 0,
                CounterpartName = counterpart?.TradesmanProfile?.DisplayName ?? counterpart?.FullName ?? "User",
                CounterpartPhoto = counterpartPhoto,
                CounterpartRole = c.CustomerId == uid.Value ? "Tradesman" : "Customer",
                LastMessagePreview = latest != null ? latest.Body : "No messages yet",
                LastMessageAt = latest?.SentAt ?? c.CreatedAt,
                UnreadCount = unread,
                JobTitle = c.JobRequest?.Title ?? "General Inquiry"
            };
        })
        .OrderByDescending(x => x.LastMessageAt)
        .ToList();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            contactItems = contactItems
                .Where(c => c.CounterpartName.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || (c.JobTitle?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        var selectedId = conversationId ?? contactItems.FirstOrDefault()?.ConversationId;
        var activeConv = selectedId.HasValue ? conversations.FirstOrDefault(c => c.Id == selectedId.Value) : null;

        var messageItems = new List<MessageItemVm>();
        ConversationItemVm? activeContact = null;
        string? activePhone = null;
        RequestInfoVm? requestInfo = null;

        if (activeConv != null)
        {
            var now = DateTime.UtcNow;
            var changed = false;
            foreach (var msg in activeConv.Messages.Where(m => m.ReadAt == null && m.SenderId != uid.Value))
            {
                msg.ReadAt = now;
                changed = true;
            }
            if (changed)
            {
                await _db.SaveChangesAsync();
            }

            activeContact = contactItems.FirstOrDefault(c => c.ConversationId == activeConv.Id);
            if (activeContact != null)
            {
                activeContact.UnreadCount = 0;
            }

            var counterpartUser = activeConv.CustomerId == uid.Value ? activeConv.TradesmanUser : activeConv.Customer;
            activePhone = counterpartUser?.ContactNumber ?? counterpartUser?.MobileNumber;

            messageItems = activeConv.Messages
                .OrderBy(m => m.SentAt)
                .Select(m => new MessageItemVm
                {
                    Id = m.Id,
                    SenderId = m.SenderId,
                    IsMine = m.SenderId == uid.Value,
                    Body = m.Body,
                    SentAt = m.SentAt,
                    AttachmentPaths = m.Attachments.Select(a => a.FilePath).ToList()
                })
                .ToList();

            if (activeConv.JobRequest != null)
            {
                var jr = activeConv.JobRequest;
                var budget = jr.BudgetMin.HasValue || jr.BudgetMax.HasValue
                    ? $"₱{jr.BudgetMin?.ToString("N0") ?? "0"} – ₱{jr.BudgetMax?.ToString("N0") ?? "Open"}"
                    : "Negotiable";

                requestInfo = new RequestInfoVm
                {
                    JobRequestId = jr.Id,
                    Title = jr.Title,
                    TradeName = jr.Trade?.Name ?? "",
                    CityName = jr.City?.Name ?? "",
                    PreferredDate = jr.PreferredDate,
                    Status = JobLifecycleHelper.FormatStatus(jr.Status),
                    BudgetText = budget,
                    Description = jr.Description,
                    DetailUrl = isCustomer
                        ? Url.Action("RequestDetails", "Customer", new { id = jr.Id }) ?? "#"
                        : (jr.Status == JobStatus.Open
                            ? Url.Action("LeadDetails", "Tradesman", new { id = jr.Id }) ?? "#"
                            : Url.Action("JobDetails", "Tradesman", new { id = jr.Id }) ?? "#")
                };
            }
        }

        return View(new MessagesIndexVm
        {
            SearchQuery = q,
            ActiveConversationId = activeConv?.Id,
            Contacts = contactItems,
            ActiveContact = activeContact,
            ActiveContactPhone = activePhone,
            Messages = messageItems,
            RequestInfo = requestInfo
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int conversationId, string? body, IFormFile? attachment)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        var isCustomer = User.IsInRole(nameof(UserRole.Customer));
        var conv = await _db.Conversations
            .FirstOrDefaultAsync(c => c.Id == conversationId
                                      && (isCustomer ? c.CustomerId == uid.Value : c.TradesmanUserId == uid.Value));

        if (conv == null) return Forbid();

        var trimmed = (body ?? "").Trim();
        string? photoPath = null;
        if (attachment != null && attachment.Length > 0)
        {
            photoPath = await JobLifecycleHelper.SaveImageAsync(attachment, _env, "messages");
            if (photoPath == null)
            {
                TempData["Error"] = "Attachment must be JPG or PNG up to 5 MB.";
                return RedirectToAction(nameof(Index), new { conversationId });
            }
        }

        if (string.IsNullOrEmpty(trimmed) && photoPath == null)
        {
            return RedirectToAction(nameof(Index), new { conversationId });
        }

        var message = new Message
        {
            ConversationId = conv.Id,
            SenderId = uid.Value,
            Body = string.IsNullOrEmpty(trimmed) ? "[Photo attachment]" : trimmed
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();

        if (photoPath != null)
        {
            _db.MessageAttachments.Add(new MessageAttachment
            {
                MessageId = message.Id,
                FilePath = photoPath
            });
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index), new { conversationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartConversation(int targetUserId, int? jobRequestId = null)
    {
        var uid = JobLifecycleHelper.GetUserId(User);
        if (uid == null) return Challenge();

        if (targetUserId == uid.Value) return Forbid();

        var target = await _db.Users
            .Include(u => u.TradesmanProfile)
            .FirstOrDefaultAsync(u => u.Id == targetUserId && u.DeletedAt == null && !u.IsSuspended);
        if (target == null) return NotFound();

        int customerId;
        int tradesmanUserId;
        if (User.IsInRole(nameof(UserRole.Customer)) && target.TradesmanProfile != null)
        {
            customerId = uid.Value;
            tradesmanUserId = target.Id;
        }
        else if (User.IsInRole(nameof(UserRole.Tradesman)) && target.Role != UserRole.Admin)
        {
            customerId = target.Id;
            tradesmanUserId = uid.Value;
        }
        else
        {
            return Forbid();
        }

        var existing = await _db.Conversations.FirstOrDefaultAsync(c =>
            c.CustomerId == customerId &&
            c.TradesmanUserId == tradesmanUserId &&
            c.JobRequestId == jobRequestId);

        if (existing == null)
        {
            existing = new Conversation
            {
                CustomerId = customerId,
                TradesmanUserId = tradesmanUserId,
                JobRequestId = jobRequestId
            };
            _db.Conversations.Add(existing);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index), new { conversationId = existing.Id });
    }
}
