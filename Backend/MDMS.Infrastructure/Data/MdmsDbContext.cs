
using Microsoft.EntityFrameworkCore;
using MDMS.Domain.Entities;

namespace MDMS.Infrastructure.Data;

public class MdmsDbContext : DbContext
{
    public MdmsDbContext(DbContextOptions<MdmsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillDay> BillDays => Set<BillDay>();
    public DbSet<Reading> Readings => Set<Reading>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<PasswordResetToken> PasswordResetTokens
        => Set<PasswordResetToken>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);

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

        model.Entity<Bill>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId);

        model.Entity<BillDay>()
            .HasOne<Bill>()
            .WithMany()
            .HasForeignKey(x => x.BillId);

        model.Entity<Reading>()
            .HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId);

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
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Setting>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        model.Entity<Meter>()
            .HasIndex(x => x.MeterNumber)
            .IsUnique();

        model.Entity<Bill>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        model.Entity<BillDay>()
            .Property(x => x.Cost)
            .HasPrecision(18, 2);

        model.Entity<PasswordResetToken>()
            .Property(t => t.TokenHash)
            .HasMaxLength(64)
            .IsRequired();

        model.Entity<PasswordResetToken>()
            .HasIndex(t => t.TokenHash)
            .IsUnique();

        model.Entity<PasswordResetToken>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId);
    }
}
