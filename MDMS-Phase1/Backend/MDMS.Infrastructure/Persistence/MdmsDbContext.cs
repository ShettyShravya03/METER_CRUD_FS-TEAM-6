using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public sealed class MdmsDbContext(DbContextOptions<MdmsDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillDay> BillDays => Set<BillDay>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ZoneSettings> ZoneSettings => Set<ZoneSettings>();
    public DbSet<EnterpriseSettings> EnterpriseSettings => Set<EnterpriseSettings>();
    public DbSet<UserNotificationPreference> UserNotificationPreferences => Set<UserNotificationPreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<User>().HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<Meter>().HasIndex(x => x.SerialNumber).IsUnique();
        modelBuilder.Entity<Zone>().HasOne(x => x.Admin).WithMany().HasForeignKey(x => x.AdminId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<User>().HasOne(x => x.Zone).WithMany(x => x.Users).HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Meter>().HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Meter>().HasOne(x => x.Zone).WithMany(x => x.Meters).HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<MeterReading>().HasOne(x => x.Meter).WithMany(x => x.Readings).HasForeignKey(x => x.MeterId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Bill>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Bill>().HasOne(x => x.Meter).WithMany().HasForeignKey(x => x.MeterId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillDay>().HasOne(x => x.Bill).WithMany(x => x.Days).HasForeignKey(x => x.BillId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Alert>().HasOne(x => x.Zone).WithMany().HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Alert>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Alert>().HasOne(x => x.Meter).WithMany().HasForeignKey(x => x.MeterId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Notification>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AuditLog>().HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ZoneSettings>().HasOne(x => x.Zone).WithMany().HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserNotificationPreference>().HasKey(x => x.UserId);
        modelBuilder.Entity<UserNotificationPreference>().HasOne(x => x.User).WithOne().HasForeignKey<UserNotificationPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<EnterpriseSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<Bill>().Property(x => x.Amount).HasPrecision(12, 2);
        modelBuilder.Entity<BillDay>().Property(x => x.Cost).HasPrecision(12, 2);
        modelBuilder.Entity<BillDay>().Property(x => x.ConsumptionKwh).HasPrecision(12, 3);
        modelBuilder.Entity<MeterReading>().Property(x => x.Value).HasPrecision(12, 3);
    }
}
