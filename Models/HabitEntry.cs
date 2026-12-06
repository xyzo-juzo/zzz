namespace HabitTracker.Models;

/// <summary>
/// Отметка о выполнении привычки за конкретный день.
/// </summary>
public sealed class HabitEntry
{
    public int Id { get; set; }

    public int HabitId { get; set; }

    public Habit? Habit { get; set; }

    public DateOnly Date { get; set; }
}
