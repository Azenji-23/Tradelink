using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Components;

public class NavUserVm
{
    public string FullName { get; set; } = "";
    public string? PhotoPath { get; set; }
    public string Role { get; set; } = "";
    public int UnreadCount { get; set; }
}

public class NavUserViewComponent : ViewComponent
{
    private readonly AppDbContext _db;

    public NavUserViewComponent(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var uid = JobLifecycleHelper.GetUserId(HttpContext.User);
        if (uid == null)
        {
            return View(new NavUserVm());
        }

        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.TradesmanProfile)
            .FirstOrDefaultAsync(u => u.Id == uid.Value);

        if (user == null)
        {
            return View(new NavUserVm());
        }

        var isTradesmanMode = HttpContext.User.IsInRole(nameof(UserRole.Tradesman));

        var unread = await _db.Messages
            .AsNoTracking()
            .CountAsync(m => m.ReadAt == null
                             && m.SenderId != uid.Value
                             && m.Conversation != null
                             && (isTradesmanMode
                                 ? m.Conversation.TradesmanUserId == uid.Value
                                 : m.Conversation.CustomerId == uid.Value));

        var photo = isTradesmanMode
            ? user.TradesmanProfile?.PhotoPath ?? user.PhotoPath
            : user.PhotoPath;

        return View(new NavUserVm
        {
            FullName = isTradesmanMode ? (user.TradesmanProfile?.DisplayName ?? user.FullName) : user.FullName,
            PhotoPath = photo,
            Role = isTradesmanMode ? nameof(UserRole.Tradesman) : nameof(UserRole.Customer),
            UnreadCount = unread
        });
    }
}
