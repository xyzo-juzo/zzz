namespace HabitTracker.Models;

/// <summary>
/// Сущность привычки. Хранится в таблице Habits базы данных SQLite.
/// </summary>
public sealed class Habit
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#7C5CFF";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Отметки о выполнении привычки по дням.</summary>
    public List<HabitEntry> Entries { get; set; } = new();
}
