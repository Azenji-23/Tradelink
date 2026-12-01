using Microsoft.EntityFrameworkCore;
using TradeLink.Models;

namespace TradeLink.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    // Accounts
    public DbSet<User> Users { get; set; }
    public DbSet<OtpCode> OtpCodes { get; set; }

    // Lookups
    public DbSet<City> Cities { get; set; }
    public DbSet<Trade> Trades { get; set; }

    // Tradesmen
    public DbSet<TradesmanProfile> TradesmanProfiles { get; set; }
    public DbSet<TradesmanTrade> TradesmanTrades { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<ServiceArea> ServiceAreas { get; set; }
    public DbSet<PortfolioPhoto> PortfolioPhotos { get; set; }
    public DbSet<Favorite> Favorites { get; set; }

    // Jobs
    public DbSet<JobRequest> JobRequests { get; set; }
    public DbSet<JobPhoto> JobPhotos { get; set; }
    public DbSet<JobRequestRecipient> JobRequestRecipients { get; set; }
    public DbSet<Quote> Quotes { get; set; }

    // Messaging
    public DbSet<Conversation> Conversations { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<MessageAttachment> MessageAttachments { get; set; }

    // Trust and moderation
    public DbSet<Review> Reviews { get; set; }
    public DbSet<Report> Reports { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }
    public DbSet<Notification> Notifications { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. tables with no Id, the key is made of two columns together
        modelBuilder.Entity<TradesmanTrade>()
            .HasKey(x => new { x.TradesmanProfileId, x.TradeId });

        modelBuilder.Entity<Favorite>()
            .HasKey(x => new { x.CustomerId, x.TradesmanProfileId });

        modelBuilder.Entity<JobRequestRecipient>()
            .HasKey(x => new { x.JobRequestId, x.TradesmanProfileId });

        // 2. unique values
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.MobileNumber)
            .IsUnique();

        // one review per job
        modelBuilder.Entity<Review>()
            .HasIndex(r => r.JobRequestId)
            .IsUnique();

        // the same two people can't have two conversations about the same job
        modelBuilder.Entity<Conversation>()
            .HasIndex(c => new { c.JobRequestId, c.CustomerId, c.TradesmanUserId })
            .IsUnique();

        // 3. rating must be 1 to 5
        modelBuilder.Entity<Review>()
            .ToTable(t => t.HasCheckConstraint("CK_Reviews_Rating", "Rating >= 1 AND Rating <= 5"));

        // 4. starting data (trades and cities)
        SeedData.Apply(modelBuilder);

        // 5. no automatic cascade deletes
        // users are soft deleted (DeletedAt), so a real delete should be blocked
        // instead of wiping jobs, messages and reviews that point to them
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
