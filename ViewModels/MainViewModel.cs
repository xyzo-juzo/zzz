using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using HabitTracker.Models;
using HabitTracker.Services;

namespace HabitTracker.ViewModels;

/// <summary>
/// Главная ViewModel: список привычек, добавление, удаление и сводка за сегодня.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    public const string DefaultColor = "#7C5CFF";

    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly IHabitRepository _repository;
    private readonly IDialogService _dialogs;
    private readonly DispatcherTimer _dateWatcher;

    private DateTime _currentDay = DateTime.Today;
    private string _newHabitName = string.Empty;
    private string _selectedColor = DefaultColor;
    private string _dateText = string.Empty;
    private string _bestStreakText = "—";
    private string _progressText = "Нет привычек";
    private string _countText = "0 привычек";
    private double _todayProgress;
    private bool _isInitialized;

    public MainViewModel(IHabitRepository repository, IDialogService dialogs)
    {
        _repository = repository;
        _dialogs = dialogs;

        AddHabitCommand = new AsyncRelayCommand(
            AddHabitAsync,
            () => _isInitialized && !string.IsNullOrWhiteSpace(NewHabitName),
            ShowError);

        DeleteHabitCommand = new AsyncRelayCommand<HabitViewModel>(
            DeleteHabitAsync,
            null,
            ShowError);

        UpdateDateText();
        RefreshSummary();

        _dateWatcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _dateWatcher.Tick += OnDateWatcherTick;
        _dateWatcher.Start();
    }

    public ObservableCollection<HabitViewModel> Habits { get; } = new();

    public AsyncRelayCommand AddHabitCommand { get; }

    public AsyncRelayCommand<HabitViewModel> DeleteHabitCommand { get; }

    public string NewHabitName
    {
        get => _newHabitName;
        set
        {
            if (SetProperty(ref _newHabitName, value))
            {
                AddHabitCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SelectedColor
    {
        get => _selectedColor;
        set => SetProperty(ref _selectedColor, value);
    }

    public string DateText
    {
        get => _dateText;
        private set => SetProperty(ref _dateText, value);
    }

    public string BestStreakText
    {
        get => _bestStreakText;
        private set => SetProperty(ref _bestStreakText, value);
    }

    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    public string CountText
    {
        get => _countText;
        private set => SetProperty(ref _countText, value);
    }

    public double TodayProgress
    {
        get => _todayProgress;
        private set => SetProperty(ref _todayProgress, value);
    }

    public bool IsEmpty => Habits.Count == 0;

    public async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        try
        {
            var habits = await _repository.GetHabitsAsync();

            Habits.Clear();
            foreach (var habit in habits)
            {
                Habits.Add(CreateHabitViewModel(habit));
            }

            RefreshSummary();
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Не удалось загрузить данные", ex.Message);
        }
        finally
        {
            _isInitialized = true;
            AddHabitCommand.RaiseCanExecuteChanged();
        }
    }

    public void Dispose()
    {
        _dateWatcher.Stop();
        _dateWatcher.Tick -= OnDateWatcherTick;
    }

    private HabitViewModel CreateHabitViewModel(Habit habit) =>
        new(
            habit,
            (habitId, date, isDone) => _repository.SetEntryAsync(habitId, date, isDone),
            RefreshSummary,
            ShowError);

    private async Task AddHabitAsync()
    {
        var name = NewHabitName.Trim();
        if (name.Length == 0)
        {
            return;
        }

        var habit = await _repository.AddHabitAsync(name, SelectedColor);

        Habits.Insert(0, CreateHabitViewModel(habit));
        NewHabitName = string.Empty;
        RefreshSummary();
    }

    private async Task DeleteHabitAsync(HabitViewModel habit)
    {
        var confirmed = _dialogs.Confirm(
            "Удаление привычки",
            $"Удалить привычку «{habit.Name}»? Вся история отметок будет потеряна.");

        if (!confirmed)
        {
            return;
        }

        await _repository.DeleteHabitAsync(habit.Id);

        Habits.Remove(habit);
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        var total = Habits.Count;
        var done = Habits.Count(h => h.IsCompletedToday);

        TodayProgress = total == 0 ? 0 : done * 100.0 / total;
        ProgressText = total == 0
            ? "Нет привычек"
            : $"{done} из {total} · {(int)Math.Round(done * 100.0 / total)}%";

        CountText = $"{total} {HabitWord(total)}";

        var bestStreak = total == 0 ? 0 : Habits.Max(h => h.Streak);
        BestStreakText = bestStreak == 0 ? "—" : $"{bestStreak} {DayWord(bestStreak)}";

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void UpdateDateText()
    {
        var formatted = DateTime.Now.ToString("dddd, d MMMM", Russian);
        DateText = $"Сегодня · {formatted}";
    }

    /// <summary>Если приложение открыто через полночь — перестраиваем недельные полоски.</summary>
    private void OnDateWatcherTick(object? sender, EventArgs e)
    {
        if (DateTime.Today == _currentDay)
        {
            return;
        }

        _currentDay = DateTime.Today;

        foreach (var habit in Habits)
        {
            habit.RefreshDays();
        }

        UpdateDateText();
        RefreshSummary();
    }

    private void ShowError(Exception exception) =>
        _dialogs.ShowError("Ошибка базы данных", exception.Message);

    private static string HabitWord(int count) =>
        count % 100 is >= 11 and <= 14
            ? "привычек"
            : (count % 10) switch
            {
                1 => "привычка",
                2 or 3 or 4 => "привычки",
                _ => "привычек",
            };

    private static string DayWord(int count) =>
        count % 100 is >= 11 and <= 14
            ? "дней"
            : (count % 10) switch
            {
                1 => "день",
                2 or 3 or 4 => "дня",
                _ => "дней",
            };
}
