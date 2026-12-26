using LeadPilot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LeadPilot.Infrastructure.Persistence;

public class LeadPilotDbContext : DbContext
{
    public LeadPilotDbContext(DbContextOptions<LeadPilotDbContext> options) : base(options)
    {
    }

    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadStatusHistory> LeadStatusHistories => Set<LeadStatusHistory>();
    public DbSet<DiscoveryQueueItem> DiscoveryQueueItems => Set<DiscoveryQueueItem>();
    public DbSet<DiscoveryRun> DiscoveryRuns => Set<DiscoveryRun>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Lead>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.PersonName).HasMaxLength(200).IsRequired();
            b.Property(x => x.JobTitle).HasMaxLength(250).IsRequired();
            b.Property(x => x.CompanyName).HasMaxLength(250).IsRequired();
            b.Property(x => x.Country).HasMaxLength(120).IsRequired();
            b.Property(x => x.LinkedInProfileUrl).HasMaxLength(500).IsRequired();
            b.Property(x => x.LinkedInCompanyUrl).HasMaxLength(500).IsRequired();
            b.Property(x => x.LinkedInPostUrl).HasMaxLength(700).IsRequired();
            b.Property(x => x.ConnectionRequestDraft).HasMaxLength(350).IsRequired();
            b.Property(x => x.CanonicalProfileKey).HasMaxLength(300);
            b.Property(x => x.CanonicalCompanyKey).HasMaxLength(300);
            b.Property(x => x.CanonicalPostKey).HasMaxLength(600);
            b.Property(x => x.NormalizedCompanyNameKey).HasMaxLength(250);
            b.Property(x => x.DraftGenerator).HasMaxLength(80);

            b.HasIndex(x => x.CanonicalProfileKey);
            b.HasIndex(x => x.CanonicalPostKey);
            b.HasIndex(x => x.CanonicalCompanyKey);
            b.HasIndex(x => x.NormalizedCompanyNameKey);
            b.HasIndex(x => x.Status);
            b.HasIndex(x => x.LeadScore);
            b.HasIndex(x => x.Country);
            b.HasIndex(x => x.DiscoveredAtUtc);

            b.HasOne(x => x.DiscoveryRun)
                .WithMany(r => r.Leads)
                .HasForeignKey(x => x.DiscoveryRunId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LeadStatusHistory>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.LeadId, x.ChangedAtUtc });
            b.HasOne(x => x.Lead)
                .WithMany(l => l.StatusHistory)
                .HasForeignKey(x => x.LeadId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DiscoveryQueueItem>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.LinkedInUrl).HasMaxLength(700).IsRequired();
            b.Property(x => x.CanonicalUrl).HasMaxLength(700).IsRequired();
            b.HasIndex(x => x.CanonicalUrl);
            b.HasIndex(x => x.Status);
            b.HasIndex(x => x.EnqueuedAtUtc);
        });

        modelBuilder.Entity<DiscoveryRun>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.TriggerType).HasMaxLength(50).IsRequired();
            b.Property(x => x.ScheduledSlotIst).HasMaxLength(50).IsRequired();
            b.HasIndex(x => x.StartedAtUtc);
        });

        modelBuilder.Entity<AppSetting>(b =>
        {
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(120);
        });

        // SQLite does not natively support ORDER BY / range comparisons on DateTimeOffset.
        // Converting to binary (ticks + offset) enables accurate SQLite sorting & filtering everywhere.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            var converter = new DateTimeOffsetToBinaryConverter();
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var dtoProps = entityType.ClrType.GetProperties()
                    .Where(p => p.PropertyType == typeof(DateTimeOffset) || p.PropertyType == typeof(DateTimeOffset?));
                foreach (var prop in dtoProps)
                {
                    modelBuilder.Entity(entityType.Name)
                        .Property(prop.Name)
                        .HasConversion(converter);
                }
            }
        }
    }
}
