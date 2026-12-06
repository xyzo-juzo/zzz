using HabitTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Data;

/// <summary>
/// Контекст Entity Framework Core для базы данных SQLite.
/// </summary>
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Habit> Habits => Set<Habit>();

    public DbSet<HabitEntry> Entries => Set<HabitEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var habit = modelBuilder.Entity<Habit>();
        habit.ToTable("Habits");
        habit.HasKey(h => h.Id);
        habit.Property(h => h.Name).HasMaxLength(60).IsRequired();
        habit.Property(h => h.ColorHex).HasMaxLength(9).IsRequired();
        habit.HasMany(h => h.Entries)
            .WithOne(e => e.Habit)
            .HasForeignKey(e => e.HabitId)
            .OnDelete(DeleteBehavior.Cascade);

        var entry = modelBuilder.Entity<HabitEntry>();
        entry.ToTable("HabitEntries");
        entry.HasKey(e => e.Id);
        entry.HasIndex(e => new { e.HabitId, e.Date }).IsUnique();
        entry.Property(e => e.Date).IsRequired();
    }
}
