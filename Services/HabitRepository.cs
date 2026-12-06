using HabitTracker.Data;
using HabitTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Services;

/// <summary>
/// Реализация хранилища на Entity Framework Core + SQLite.
/// </summary>
public sealed class HabitRepository : IHabitRepository
{
    private readonly IDbContextFactory<AppDbContext> _contextFactory;

    public HabitRepository(IDbContextFactory<AppDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.Habits
            .AsNoTracking()
            .Include(h => h.Entries)
            .OrderByDescending(h => h.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Habit> AddHabitAsync(string name, string colorHex, CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var habit = new Habit
        {
            Name = name.Trim(),
            ColorHex = colorHex,
            CreatedAt = DateTime.UtcNow,
        };

        db.Habits.Add(habit);
        await db.SaveChangesAsync(cancellationToken);

        return habit;
    }

    public async Task DeleteHabitAsync(int habitId, CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);

        // Отметки удаляются каскадно на уровне внешнего ключа.
        await db.Habits
            .Where(h => h.Id == habitId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task SetEntryAsync(int habitId, DateOnly date, bool isDone, CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entry = await db.Entries
            .FirstOrDefaultAsync(e => e.HabitId == habitId && e.Date == date, cancellationToken);

        if (isDone && entry is null)
        {
            db.Entries.Add(new HabitEntry { HabitId = habitId, Date = date });
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (!isDone && entry is not null)
        {
            db.Entries.Remove(entry);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
