using System.Collections.ObjectModel;
using HabitTracker.Models;

namespace HabitTracker.ViewModels;

/// <summary>
/// ViewModel одной привычки: недельная полоска, серия и сохранение отметок.
/// </summary>
public sealed class HabitViewModel : ObservableObject
{
    private readonly Habit _habit;
    private readonly Func<int, DateOnly, bool, Task> _setEntry;
    private readonly Action _onChanged;
    private readonly Action<Exception> _onError;
    private readonly HashSet<DateOnly> _completedDates;

    public HabitViewModel(
        Habit habit,
        Func<int, DateOnly, bool, Task> setEntry,
        Action onChanged,
        Action<Exception> onError)
    {
        _habit = habit;
        _setEntry = setEntry;
        _onChanged = onChanged;
        _onError = onError;
        _completedDates = habit.Entries.Select(e => e.Date).ToHashSet();

        RefreshDays();
    }

    public int Id => _habit.Id;

    public string Name => _habit.Name;

    public string ColorHex => _habit.ColorHex;

    public ObservableCollection<HabitDayViewModel> Days { get; } = new();

    public bool IsCompletedToday => _completedDates.Contains(DateOnly.FromDateTime(DateTime.Today));

    /// <summary>Сколько дней подряд привычка выполнялась (считая сегодня или вчера).</summary>
    public int Streak
    {
        get
        {
            var day = DateOnly.FromDateTime(DateTime.Today);
            if (!_completedDates.Contains(day))
            {
                day = day.AddDays(-1);
            }

            var count = 0;
            while (_completedDates.Contains(day))
            {
                count++;
                day = day.AddDays(-1);
            }

            return count;
        }
    }

    public string StreakText
    {
        get
        {
            var streak = Streak;
            if (streak == 0)
            {
                return "Серия ещё не начата";
            }

            var form = streak % 100 is >= 11 and <= 14
                ? "дней"
                : (streak % 10) switch
                {
                    1 => "день",
                    2 or 3 or 4 => "дня",
                    _ => "дней",
                };

            return $"🔥 {streak} {form} подряд";
        }
    }

    /// <summary>Перестраивает полоску из последних 7 дней, заканчивая сегодняшним.</summary>
    public void RefreshDays()
    {
        Days.Clear();

        var today = DateOnly.FromDateTime(DateTime.Today);
        for (var i = 6; i >= 0; i--)
        {
            var date = today.AddDays(-i);
            Days.Add(new HabitDayViewModel(date, _completedDates.Contains(date), ToggleDayAsync));
        }

        OnPropertyChanged(nameof(Streak));
        OnPropertyChanged(nameof(StreakText));
        OnPropertyChanged(nameof(IsCompletedToday));
    }

    private async Task ToggleDayAsync(HabitDayViewModel day)
    {
        // Даже если команду вызовут в обход интерфейса, прошедшие дни
        // изменить нельзя: день должен совпадать с системной датой.
        if (day.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            return;
        }

        var newValue = !day.IsDone;
        Apply(day, newValue);

        try
        {
            await _setEntry(_habit.Id, day.Date, newValue);
        }
        catch (Exception ex)
        {
            // Если база недоступна, возвращаем интерфейс в согласованное состояние.
            Apply(day, !newValue);
            _onError(ex);
            return;
        }

        _onChanged();
    }

    private void Apply(HabitDayViewModel day, bool isDone)
    {
        day.IsDone = isDone;

        if (isDone)
        {
            _completedDates.Add(day.Date);
        }
        else
        {
            _completedDates.Remove(day.Date);
        }

        OnPropertyChanged(nameof(Streak));
        OnPropertyChanged(nameof(StreakText));
        OnPropertyChanged(nameof(IsCompletedToday));
    }
}
