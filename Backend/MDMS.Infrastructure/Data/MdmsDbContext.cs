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

    public DbSet<PaymentTransaction> PaymentTransactions
        => Set<PaymentTransaction>();

    public DbSet<BulkCommandRequest> BulkCommandRequests
        => Set<BulkCommandRequest>();

    public DbSet<MeterCommand> MeterCommands
        => Set<MeterCommand>();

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

        ConfigurePhase3(model);
    }

    // Phase 3: billing, payments, alerts and bulk meter commands.
    private static void ConfigurePhase3(ModelBuilder model)
    {
        // Bills: one bill per meter and billing period (period start is
        // stored in Month). Older seeded bills have a null MeterId, and
        // PostgreSQL treats NULLs as distinct, so they are unaffected.
        model.Entity<Bill>()
            .HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Bill>()
            .HasIndex(x => new { x.MeterId, x.Month })
            .IsUnique()
            .HasDatabaseName("IX_Bills_MeterId_Month");

        model.Entity<Bill>()
            .Property(x => x.OpeningReading).HasPrecision(18, 4);
        model.Entity<Bill>()
            .Property(x => x.ClosingReading).HasPrecision(18, 4);
        model.Entity<Bill>()
            .Property(x => x.Consumption).HasPrecision(18, 2);
        model.Entity<Bill>()
            .Property(x => x.TariffPerUnit).HasPrecision(18, 2);

        // Alerts: one alert per meter, period and type.
        model.Entity<Alert>()
            .HasIndex(x => new { x.MeterId, x.PeriodStart, x.Type })
            .IsUnique()
            .HasFilter("\"PeriodStart\" IS NOT NULL")
            .HasDatabaseName("IX_Alerts_Meter_Period_Type");

        // Payments.
        model.Entity<PaymentTransaction>()
            .HasOne<Bill>()
            .WithMany()
            .HasForeignKey(x => x.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<PaymentTransaction>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<PaymentTransaction>()
            .Property(x => x.Amount).HasPrecision(18, 2);

        model.Entity<PaymentTransaction>()
            .HasIndex(x => x.Reference)
            .IsUnique();

        // Database-level guard: a bill can have at most one successful payment.
        model.Entity<PaymentTransaction>()
            .HasIndex(x => x.BillId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Succeeded'")
            .HasDatabaseName("IX_PaymentTransactions_OneSuccessPerBill");

        // Bulk commands.
        model.Entity<BulkCommandRequest>()
            .Property(x => x.Id).ValueGeneratedNever();

        model.Entity<BulkCommandRequest>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<MeterCommand>()
            .Property(x => x.Id).ValueGeneratedNever();

        model.Entity<MeterCommand>()
            .HasOne<BulkCommandRequest>()
            .WithMany()
            .HasForeignKey(x => x.RequestId)
            .OnDelete(DeleteBehavior.Cascade);

        model.Entity<MeterCommand>()
            .HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.Restrict);

        // A meter appears at most once in a request.
        model.Entity<MeterCommand>()
            .HasIndex(x => new { x.RequestId, x.MeterId })
            .IsUnique();

        model.Entity<MeterCommand>()
            .HasIndex(x => x.Status);

        model.Entity<MeterCommand>()
            .Property(x => x.Version)
            .IsConcurrencyToken();
    }
}