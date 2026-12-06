using HabitTracker.Models;

namespace HabitTracker.Services;

/// <summary>
/// Абстракция над хранилищем привычек. ViewModel зависит от интерфейса,
/// а не от EF Core, поэтому её можно тестировать с подставным хранилищем.
/// </summary>
public interface IHabitRepository
{
    Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken cancellationToken = default);

    Task<Habit> AddHabitAsync(string name, string colorHex, CancellationToken cancellationToken = default);

    Task DeleteHabitAsync(int habitId, CancellationToken cancellationToken = default);

    Task SetEntryAsync(int habitId, DateOnly date, bool isDone, CancellationToken cancellationToken = default);
}
