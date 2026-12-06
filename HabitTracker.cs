// Habit Tracker: all C# code in one file.
// Namespaces keep the MVVM layers separated:
// Models, Data, Services, ViewModels, Converters, HabitTracker.
using HabitTracker.Data;
using HabitTracker.Models;
using HabitTracker.Services;
using HabitTracker.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows;

namespace HabitTracker.Models
{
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
}

namespace HabitTracker.Models
{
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
}

namespace HabitTracker.Data
{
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
}

namespace HabitTracker.Data
{
    /// <summary>
    /// Создаёт короткоживущие контексты БД. Для WPF это удобнее одного
    /// долгоживущего DbContext: каждый запрос получает свой экземпляр.
    /// </summary>
    public sealed class AppDbContextFactory : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _options;

        public AppDbContextFactory(string databasePath)
        {
            var fullPath = Path.GetFullPath(databasePath);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = fullPath,
            }.ToString();

            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connectionString)
                .Options;
        }

        public AppDbContext CreateDbContext() => new(_options);
    }
}

namespace HabitTracker.Services
{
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
}

namespace HabitTracker.Services
{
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
}

namespace HabitTracker.Services
{
    /// <summary>
    /// Диалоги вынесены за пределы ViewModel, чтобы она не зависела от WPF.
    /// </summary>
    public interface IDialogService
    {
        bool Confirm(string title, string message);

        void ShowError(string title, string message);
    }
}

namespace HabitTracker.Services
{
    public sealed class DialogService : IDialogService
    {
        public bool Confirm(string title, string message)
        {
            var owner = TryGetOwner();
            var result = owner is null
                ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);

            return result == MessageBoxResult.Yes;
        }

        public void ShowError(string title, string message)
        {
            var owner = TryGetOwner();
            if (owner is null)
            {
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static Window? TryGetOwner() =>
            Application.Current?.MainWindow is { IsLoaded: true } window ? window : null;
    }
}

namespace HabitTracker.Services
{
    /// <summary>Тёмный заголовок окна в Windows 10/11.</summary>
    public static class WindowChrome
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void ApplyDarkTitleBar(Window window)
        {
            try
            {
                var handle = new WindowInteropHelper(window).Handle;
                var enabled = 1;

                // 20 — тёмный заголовок в Windows 11, 19 — в Windows 10.
                if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
                }
            }
            catch
            {
                // На старых версиях Windows останется стандартный светлый заголовок.
            }
        }
    }
}

namespace HabitTracker.ViewModels
{
    /// <summary>Базовый класс для ViewModel с уведомлением об изменении свойств.</summary>
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

namespace HabitTracker.ViewModels
{
    /// <summary>
    /// Асинхронная команда без параметра. Блокируется на время выполнения,
    /// а исключения передаются в обработчик, а не роняют приложение.
    /// </summary>
    public sealed class AsyncRelayCommand : ICommand
    {
        private readonly Func<Task> _execute;
        private readonly Func<bool>? _canExecute;
        private readonly Action<Exception>? _onError;
        private bool _isRunning;

        public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
            _onError = onError;
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
            {
                return;
            }

            _isRunning = true;
            RaiseCanExecuteChanged();

            try
            {
                await _execute();
            }
            catch (Exception ex)
            {
                _onError?.Invoke(ex);
            }
            finally
            {
                _isRunning = false;
                RaiseCanExecuteChanged();
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Асинхронная команда с параметром.</summary>
    public sealed class AsyncRelayCommand<T> : ICommand
        where T : class
    {
        private readonly Func<T, Task> _execute;
        private readonly Func<T, bool>? _canExecute;
        private readonly Action<Exception>? _onError;
        private bool _isRunning;

        public AsyncRelayCommand(Func<T, Task> execute, Func<T, bool>? canExecute = null, Action<Exception>? onError = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
            _onError = onError;
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) =>
            parameter is T value && !_isRunning && (_canExecute?.Invoke(value) ?? true);

        public async void Execute(object? parameter)
        {
            if (parameter is not T value || !CanExecute(parameter))
            {
                return;
            }

            _isRunning = true;
            RaiseCanExecuteChanged();

            try
            {
                await _execute(value);
            }
            catch (Exception ex)
            {
                _onError?.Invoke(ex);
            }
            finally
            {
                _isRunning = false;
                RaiseCanExecuteChanged();
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}

namespace HabitTracker.ViewModels
{
    /// <summary>Один день в недельной полоске привычки.</summary>
    public sealed class HabitDayViewModel : ObservableObject
    {
        private static readonly string[] WeekdayNames = { "пн", "вт", "ср", "чт", "пт", "сб", "вс" };

        private bool _isDone;

        public HabitDayViewModel(DateOnly date, bool isDone, Func<HabitDayViewModel, Task> toggle)
        {
            Date = date;
            _isDone = isDone;
            ToggleCommand = new AsyncRelayCommand(() => toggle(this), () => CanToggle);
        }

        public DateOnly Date { get; }

        public string WeekdayLabel => WeekdayNames[((int)Date.DayOfWeek + 6) % 7];

        public string DayNumber => Date.Day.ToString(CultureInfo.InvariantCulture);

        /// <summary>Дата сверяется с системными часами компьютера.</summary>
        public bool IsToday => Date == DateOnly.FromDateTime(DateTime.Today);

        /// <summary>Отмечать и снимать отметку разрешено только за сегодня.</summary>
        public bool CanToggle => IsToday;

        public string ToggleHint => IsToday
            ? "Отметить выполнение за сегодня"
            : "Прошедший день изменить нельзя";

        public bool IsDone
        {
            get => _isDone;
            set => SetProperty(ref _isDone, value);
        }

        public AsyncRelayCommand ToggleCommand { get; }
    }
}

namespace HabitTracker.ViewModels
{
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
}

namespace HabitTracker.ViewModels
{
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
}

namespace HabitTracker.Converters
{
    /// <summary>
    /// Сравнивает строку со значением параметра. Используется для привязки
    /// группы радиокнопок выбора цвета к одному строковому свойству ViewModel.
    /// </summary>
    public sealed class StringEqualsConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            string.Equals(value as string, parameter as string, StringComparison.OrdinalIgnoreCase);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is true && parameter is string color ? color : Binding.DoNothing;
    }
}

namespace HabitTracker
{
    /// <summary>
    /// Точка входа и корень композиции: здесь создаются база данных,
    /// репозиторий, ViewModel и главное окно.
    /// </summary>
    public partial class App : Application
    {
        private MainViewModel? _mainViewModel;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                var dataDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HabitTracker");

                var databasePath = Path.Combine(dataDirectory, "habits.db");
                var contextFactory = new AppDbContextFactory(databasePath);

                // Для учебного проекта достаточно EnsureCreated: база и схема
                // создаются при первом запуске. В промышленном коде используют миграции.
                using (var db = contextFactory.CreateDbContext())
                {
                    db.Database.EnsureCreated();
                }

                var repository = new HabitRepository(contextFactory);
                var dialogs = new DialogService();
                _mainViewModel = new MainViewModel(repository, dialogs);

                var window = new MainWindow(_mainViewModel);
                MainWindow = window;
                window.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Не удалось запустить приложение:\n{ex.Message}",
                    "Трекер привычек",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown(1);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _mainViewModel?.Dispose();
            base.OnExit(e);
        }
    }
}

namespace HabitTracker
{
    /// <summary>
    /// Окно отвечает только за представление: привязку DataContext,
    /// оформление и загрузку данных при старте.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;

            SourceInitialized += (_, _) => WindowChrome.ApplyDarkTitleBar(this);
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;

            await _viewModel.InitializeAsync();
            NameBox.Focus();
        }
    }
}
