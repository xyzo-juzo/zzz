using System.Globalization;

namespace HabitTracker.ViewModels;

/// <summary>Один день в недельной полоске привычки.</summary>
public sealed class HabitDayViewModel : ObservableObject
{
    private static readonly string[] WeekdayNames = { "пн", "вт", "ср", "чт", "пт", "сб", "вс" };

    private bool _isDone;

    public HabitDayViewModel(DateOnly date, bool isDone, Func<HabitDayViewModel, Task> toggle)
    {
        Date = date;
        _isDone = isDone;
        ToggleCommand = new AsyncRelayCommand(() => toggle(this));
    }

    public DateOnly Date { get; }

    public string WeekdayLabel => WeekdayNames[((int)Date.DayOfWeek + 6) % 7];

    public string DayNumber => Date.Day.ToString(CultureInfo.InvariantCulture);

    public bool IsToday => Date == DateOnly.FromDateTime(DateTime.Today);

    public bool IsDone
    {
        get => _isDone;
        set => SetProperty(ref _isDone, value);
    }

    public AsyncRelayCommand ToggleCommand { get; }
}
