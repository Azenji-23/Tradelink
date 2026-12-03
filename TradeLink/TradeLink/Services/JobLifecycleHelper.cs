using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;

namespace TradeLink.Services;

/// <summary>
/// Shared helpers for FSD appointment lifecycle rules, file uploads, and claim lookups.
/// </summary>
public static class JobLifecycleHelper
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png"
    };

    private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB per FR-020

    /// <summary>
    /// Applies automatic FSD Section 5 transitions:
    /// - Open requests older than 14 days with no accepted quote become Closed (FR-024).
    /// - InProgress requests marked done by tradesman 7+ days ago become Completed.
    /// </summary>
    public static async Task ApplyAutomaticTransitionsAsync(AppDbContext db)
    {
        var now = DateTime.UtcNow;
        var closeCutoff = now.AddDays(-14);
        var confirmCutoff = now.AddDays(-7);

        var staleOpen = await db.JobRequests
            .Include(j => j.Quotes)
            .Where(j => j.Status == JobStatus.Open
                        && j.CreatedAt <= closeCutoff
                        && !j.Quotes.Any(q => q.Status == QuoteStatus.Accepted))
            .ToListAsync();

        foreach (var req in staleOpen)
        {
            req.Status = JobStatus.Closed;
            req.ClosedAt = now;
            req.UpdatedAt = now;
            db.Notifications.Add(new Notification
            {
                UserId = req.CustomerId,
                JobRequestId = req.Id,
                Message = $"Your request \"{req.Title}\" was automatically closed after 14 days with no accepted quote."
            });
        }

        var unconfirmedDone = await db.JobRequests
            .Where(j => j.Status == JobStatus.InProgress
                        && j.MarkedDoneAt != null
                        && j.MarkedDoneAt <= confirmCutoff)
            .ToListAsync();

        foreach (var req in unconfirmedDone)
        {
            req.Status = JobStatus.Completed;
            req.CompletedAt = now;
            req.ClosedAt = now;
            req.UpdatedAt = now;
        }

        if (staleOpen.Count > 0 || unconfirmedDone.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Validates and saves an uploaded JPG/PNG image up to 5 MB under wwwroot/uploads/{subfolder}.
    /// Returns null if the file fails validation.
    /// </summary>
    public static async Task<string?> SaveImageAsync(IFormFile? file, IWebHostEnvironment env, string subfolder)
    {
        if (file == null || file.Length <= 0 || file.Length > MaxImageBytes)
        {
            return null;
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedImageExtensions.Contains(ext))
        {
            return null;
        }

        var webRoot = string.IsNullOrWhiteSpace(env.WebRootPath)
            ? Path.Combine(env.ContentRootPath, "wwwroot")
            : env.WebRootPath;

        var safeSub = subfolder.Trim('/', '\\');
        var folder = Path.Combine(webRoot, "uploads", safeSub);
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(folder, fileName);

        await using var stream = File.Create(fullPath);
        await file.CopyToAsync(stream);

        return $"/uploads/{safeSub}/{fileName}";
    }

    /// <summary>
    /// Reads the integer User.Id from the authenticated user's NameIdentifier claim.
    /// </summary>
    public static int? GetUserId(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : null;
    }

    /// <summary>
    /// Formats a job status enum for UI display.
    /// </summary>
    public static string FormatStatus(JobStatus status) => status switch
    {
        JobStatus.InProgress => "In Progress",
        _ => status.ToString()
    };

    /// <summary>
    /// Returns true if the job status belongs in the active/pending group on the Requests screen.
    /// </summary>
    public static bool IsPendingGroup(JobStatus status) =>
        status is JobStatus.Open or JobStatus.Accepted or JobStatus.InProgress;
}
