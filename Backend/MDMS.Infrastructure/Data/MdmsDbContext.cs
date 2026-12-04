using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MDMS.Domain.Entities;

namespace MDMS.Infrastructure.Data;

public class MdmsDbContext: IdentityDbContext<ApplicationUser>
{
    // Initialize the context with the configured EF Core options.
    public MdmsDbContext(
        DbContextOptions<MdmsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Zone> Zones => Set<Zone>();
    public new DbSet<User> Users => Set<User>();
    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<Reading> Readings => Set<Reading>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillDay> BillDays => Set<BillDay>();
    public DbSet<Alert> Alerts => Set<Alert>();

    public DbSet<Notification> Notifications
        => Set<Notification>();

    public DbSet<AuditLog> AuditLogs
        => Set<AuditLog>();

    public DbSet<ZoneSetting> ZoneSettings
        => Set<ZoneSetting>();

    public DbSet<EnterpriseSetting> EnterpriseSettings
        => Set<EnterpriseSetting>();

    public DbSet<UserNotificationPreference>
        UserNotificationPreferences
        => Set<UserNotificationPreference>();

    // Configure the database tables, column types, indexes, and relationships.
    protected override void OnModelCreating(
        ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<ApplicationUser>()
            .HasOne(x => x.Profile)
            .WithOne()
            .HasForeignKey<ApplicationUser>(
                x => x.ProfileId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<Reading>()
            .HasIndex(x => new
            {
                x.MeterId,
                x.Date
            });
        model.Entity<User>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Meter>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Meter>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Reading>()
            .HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId);

        model.Entity<Bill>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId);

        model.Entity<BillDay>()
            .HasOne<Bill>()
            .WithMany()
            .HasForeignKey(x => x.BillId);

        model.Entity<Alert>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Alert>()
            .HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Notification>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId);

        model.Entity<ZoneSetting>()
            .HasOne<Zone>()
            .WithOne()
            .HasForeignKey<ZoneSetting>(
                x => x.ZoneId);

        model.Entity<UserNotificationPreference>()
            .HasOne<User>()
            .WithOne()
            .HasForeignKey<UserNotificationPreference>(
                x => x.UserId);

        model.Entity<User>()
            .HasIndex(x => x.Email)
            .IsUnique();

        model.Entity<Meter>()
            .HasIndex(x => x.MeterNumber)
            .IsUnique();

        model.Entity<Bill>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        model.Entity<BillDay>()
            .Property(x => x.Cost)
            .HasPrecision(18, 2);

        model.Entity<Reading>()
            .ToTable("MeterReadings");
    }
}