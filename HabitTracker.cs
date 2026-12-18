// Habit Tracker — весь C#-код в одном файле (MVVM + EF Core + SQLite).
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
namespace HabitTracker;
/// <summary>Сущность привычки, хранимая в таблице Habits.</summary>
public sealed class Habit
{
    /// <summary>Первичный ключ привычки.</summary>
    public int Id { get; set; }
    /// <summary>Название привычки.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Цвет привычки в формате #RRGGBB.</summary>
    public string ColorHex { get; set; } = "#7C5CFF";
    /// <summary>Дата и время создания привычки (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Отметки выполнения привычки по дням.</summary>
    public List<HabitEntry> Entries { get; set; } = new();
}
/// <summary>Сущность отметки выполнения привычки за конкретный день.</summary>
public sealed class HabitEntry
{
    /// <summary>Первичный ключ отметки.</summary>
    public int Id { get; set; }
    /// <summary>Внешний ключ на привычку.</summary>
    public int HabitId { get; set; }
    /// <summary>Навигационное свойство привычки.</summary>
    public Habit? Habit { get; set; }
    /// <summary>Дата, за которую поставлена отметка.</summary>
    public DateOnly Date { get; set; }
}
/// <summary>Контекст EF Core для базы данных SQLite.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Таблица привычек.</summary>
    public DbSet<Habit> Habits => Set<Habit>();
    /// <summary>Таблица отметок выполнения.</summary>
    public DbSet<HabitEntry> Entries => Set<HabitEntry>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        var h = b.Entity<Habit>();
        h.ToTable("Habits"); h.HasKey(x => x.Id);
        h.Property(x => x.Name).HasMaxLength(60).IsRequired();
        h.Property(x => x.ColorHex).HasMaxLength(9).IsRequired();
        h.HasMany(x => x.Entries).WithOne(x => x.Habit).HasForeignKey(x => x.HabitId).OnDelete(DeleteBehavior.Cascade);
        var e = b.Entity<HabitEntry>();
        e.ToTable("HabitEntries"); e.HasKey(x => x.Id);
        e.HasIndex(x => new { x.HabitId, x.Date }).IsUnique();
        e.Property(x => x.Date).IsRequired();
    }
}
/// <summary>Фабрика короткоживущих контекстов EF Core.</summary>
public sealed class AppDbContextFactory(string databasePath) : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options = Build(databasePath);
    /// <summary>Создаёт новый контекст БД с настроенным подключением SQLite.</summary>
    public AppDbContext CreateDbContext() => new(_options);
    private static DbContextOptions<AppDbContext> Build(string path)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var connection = new SqliteConnectionStringBuilder { DataSource = full }.ToString();
        return new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
    }
}
/// <summary>Контракт хранилища привычек и отметок выполнения.</summary>
public interface IHabitRepository
{
    /// <summary>Возвращает все привычки вместе с их отметками.</summary>
    Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken ct = default);
    /// <summary>Добавляет новую привычку и возвращает сохранённую сущность.</summary>
    Task<Habit> AddHabitAsync(string name, string color, CancellationToken ct = default);
    /// <summary>Изменяет название и цвет привычки.</summary>
    Task UpdateHabitAsync(int id, string name, string color, CancellationToken ct = default);
    /// <summary>Удаляет привычку вместе с её отметками.</summary>
    Task DeleteHabitAsync(int id, CancellationToken ct = default);
    /// <summary>Ставит или снимает отметку выполнения привычки за день.</summary>
    Task SetEntryAsync(int id, DateOnly date, bool done, CancellationToken ct = default);
}
/// <summary>Реализация хранилища на EF Core и SQLite.</summary>
public sealed class HabitRepository(IDbContextFactory<AppDbContext> factory) : IHabitRepository
{
    /// <summary>Возвращает все привычки вместе с их отметками.</summary>
    public async Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Habits.AsNoTracking().Include(h => h.Entries).OrderByDescending(h => h.CreatedAt).ToListAsync(ct);
    }
    /// <summary>Добавляет новую привычку и возвращает сохранённую сущность.</summary>
    public async Task<Habit> AddHabitAsync(string name, string color, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var habit = new Habit { Name = name.Trim(), ColorHex = color, CreatedAt = DateTime.UtcNow };
        db.Habits.Add(habit); await db.SaveChangesAsync(ct); return habit;
    }
    /// <summary>Изменяет название и цвет привычки.</summary>
    public async Task UpdateHabitAsync(int id, string name, string color, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Habits.Where(h => h.Id == id).ExecuteUpdateAsync(s => s.SetProperty(h => h.Name, name.Trim()).SetProperty(h => h.ColorHex, color), ct);
    }
    /// <summary>Удаляет привычку вместе с её отметками.</summary>
    public async Task DeleteHabitAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Habits.Where(h => h.Id == id).ExecuteDeleteAsync(ct);
    }
    /// <summary>Ставит или снимает отметку выполнения привычки за день.</summary>
    public async Task SetEntryAsync(int id, DateOnly date, bool done, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var entry = await db.Entries.FirstOrDefaultAsync(e => e.HabitId == id && e.Date == date, ct);
        if (done == (entry is not null)) return;
        if (done) db.Entries.Add(new HabitEntry { HabitId = id, Date = date }); else db.Entries.Remove(entry!);
        await db.SaveChangesAsync(ct);
    }
}
/// <summary>Контракт диалогов, отделяющий ViewModel от WPF-окон.</summary>
public interface IDialogService
{
    /// <summary>Показывает запрос подтверждения и возвращает true при согласии.</summary>
    bool Confirm(string title, string message);
    /// <summary>Показывает пользователю сообщение об ошибке.</summary>
    void ShowError(string title, string message);
}
/// <summary>Реализация диалогов на стандартных MessageBox.</summary>
public sealed class DialogService : IDialogService
{
    /// <summary>Показывает запрос подтверждения и возвращает true при согласии.</summary>
    public bool Confirm(string title, string message)
    {
        var w = Owner();
        var r = w is null ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            : MessageBox.Show(w, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        return r == MessageBoxResult.Yes;
    }
    /// <summary>Показывает пользователю сообщение об ошибке.</summary>
    public void ShowError(string title, string message)
    {
        var w = Owner();
        if (w is null) MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        else MessageBox.Show(w, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
    private static Window? Owner() => Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;
}
/// <summary>Оформление системного заголовка окна Windows.</summary>
public static class WindowChrome
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    /// <summary>Включает тёмный заголовок окна в Windows 10/11.</summary>
    public static void ApplyDarkTitleBar(Window window)
    {
        try
        {
            var h = new WindowInteropHelper(window).Handle; var on = 1;
            if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4);
        }
        catch { }
    }
}
/// <summary>Ждёт наступления нового календарного дня и сообщает об этом ViewModel.</summary>
public interface IDayChangeNotifier : IDisposable
{
    /// <summary>Событие возникает после полуночи при смене системной даты.</summary>
    event Action? DayChanged;
}
/// <summary>Отслеживает смену системной даты с помощью DispatcherTimer.</summary>
public sealed class DayChangeNotifier : IDayChangeNotifier
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private DateTime _day = DateTime.Today;
    /// <summary>Создаёт таймер и начинает отслеживание даты.</summary>
    public DayChangeNotifier() { _timer.Tick += OnTick; _timer.Start(); }
    /// <summary>Событие возникает после полуночи при смене системной даты.</summary>
    public event Action? DayChanged;
    /// <summary>Останавливает таймер и освобождает его ресурсы.</summary>
    public void Dispose() { _timer.Stop(); _timer.Tick -= OnTick; }
    private void OnTick(object? sender, EventArgs e)
    {
        if (DateTime.Today == _day) return;
        _day = DateTime.Today;
        DayChanged?.Invoke();
    }
}
/// <summary>Базовый класс ViewModel с уведомлением об изменении свойств.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    /// <summary>Событие изменения свойства для обновления привязок WPF.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; OnPropertyChanged(name); return true;
    }
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new(name));
}
/// <summary>Асинхронная команда ICommand с защитой от повторного запуска.</summary>
public sealed class AsyncRelayCommand(Func<object?, Task> run, Func<object?, bool>? canRun = null, Action<Exception>? onError = null) : ICommand
{
    private bool _running;
    /// <summary>Событие изменения доступности команды.</summary>
    public event EventHandler? CanExecuteChanged;
    /// <summary>Проверяет, можно ли выполнить команду прямо сейчас.</summary>
    public bool CanExecute(object? p) => !_running && (canRun?.Invoke(p) ?? true);
    /// <summary>Выполняет команду, блокируя повторный запуск и передавая ошибки обработчику.</summary>
    public async void Execute(object? p)
    {
        if (!CanExecute(p)) return;
        _running = true; RaiseCanExecuteChanged();
        try { await run(p); } catch (Exception ex) { onError?.Invoke(ex); }
        finally { _running = false; RaiseCanExecuteChanged(); }
    }
    /// <summary>Уведомляет WPF о необходимости перепроверить CanExecute.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
/// <summary>ViewModel одного дня недельной полоски привычки.</summary>
public sealed class HabitDayViewModel : ObservableObject
{
    private static readonly string[] Weekdays = { "пн", "вт", "ср", "чт", "пт", "сб", "вс" };
    private bool _done;
    /// <summary>Создаёт день с датой, отметкой и командой переключения.</summary>
    public HabitDayViewModel(DateOnly date, bool done, Func<HabitDayViewModel, Task> toggle)
    {
        Date = date; _done = done;
        ToggleCommand = new(_ => toggle(this), _ => CanToggle);
    }
    /// <summary>Дата, которую представляет плитка.</summary>
    public DateOnly Date { get; }
    /// <summary>Короткое название дня недели (пн–вс).</summary>
    public string WeekdayLabel => Weekdays[((int)Date.DayOfWeek + 6) % 7];
    /// <summary>Число месяца для отображения в плитке.</summary>
    public string DayNumber => Date.Day.ToString(CultureInfo.InvariantCulture);
    /// <summary>Совпадает ли дата с системной датой компьютера.</summary>
    public bool IsToday => Date == DateOnly.FromDateTime(DateTime.Today);
    /// <summary>Разрешено ли менять отметку (только для сегодняшнего дня).</summary>
    public bool CanToggle => IsToday;
    /// <summary>Подсказка при наведении на плитку дня.</summary>
    public string ToggleHint => IsToday ? "Отметить выполнение за сегодня" : "Прошедший день изменить нельзя";
    /// <summary>Отмечен ли день как выполненный.</summary>
    public bool IsDone { get => _done; set => SetProperty(ref _done, value); }
    /// <summary>Команда переключения отметки дня.</summary>
    public AsyncRelayCommand ToggleCommand { get; }
}
/// <summary>ViewModel одной привычки: серия, дни и редактирование.</summary>
public sealed class HabitViewModel : ObservableObject
{
    private readonly Habit _habit;
    private readonly Func<int, DateOnly, bool, Task> _setEntry;
    private readonly Func<int, string, string, Task> _updateHabit;
    private readonly Action _onChanged;
    private readonly Action<Exception> _onError;
    private readonly HashSet<DateOnly> _completedDates;
    private bool _isEditing;
    private string _editName = "";
    private string _editColor = "";
    /// <summary>Создаёт ViewModel привычки и подписывает её на сохранение изменений.</summary>
    public HabitViewModel(Habit habit, Func<int, DateOnly, bool, Task> setEntry, Func<int, string, string, Task> updateHabit, Action changed, Action<Exception> error)
    {
        _habit = habit; _setEntry = setEntry; _updateHabit = updateHabit; _onChanged = changed; _onError = error;
        _completedDates = habit.Entries.Select(e => e.Date).ToHashSet();
        EditCommand = new(_ => { StartEdit(); return Task.CompletedTask; });
        SaveEditCommand = new(_ => SaveEditAsync(), _ => !string.IsNullOrWhiteSpace(EditName), _onError);
        CancelEditCommand = new(_ => { CancelEdit(); return Task.CompletedTask; });
        RefreshDays();
    }
    /// <summary>Идентификатор привычки в базе данных.</summary>
    public int Id => _habit.Id;
    /// <summary>Отображаемое название привычки.</summary>
    public string Name => _habit.Name;
    /// <summary>Цвет привычки в формате #RRGGBB.</summary>
    public string ColorHex => _habit.ColorHex;
    /// <summary>Коллекция семи дней недельной полоски.</summary>
    public ObservableCollection<HabitDayViewModel> Days { get; } = new();
    /// <summary>Отмечена ли привычка за сегодняшний день.</summary>
    public bool IsCompletedToday => _completedDates.Contains(Today);
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    /// <summary>Текущая серия дней подряд по правилу BR1.</summary>
    public int Streak
    {
        get
        {
            var d = Today; if (!_completedDates.Contains(d)) d = d.AddDays(-1);
            var n = 0; while (_completedDates.Contains(d)) { n++; d = d.AddDays(-1); }
            return n;
        }
    }
    /// <summary>Текст серии для интерфейса.</summary>
    public string StreakText => Streak == 0
        ? "Серия ещё не начата"
        : $"🔥 {Streak} {Words.Plural(Streak, "день", "дня", "дней")} подряд";
    /// <summary>Открыт ли режим редактирования названия и цвета.</summary>
    public bool IsEditing => _isEditing;
    /// <summary>Показывать ли обычный вид карточки (не редактирование).</summary>
    public bool IsNotEditing => !_isEditing;
    /// <summary>Название привычки, редактируемое в карточке.</summary>
    public string EditName { get => _editName; set { if (SetProperty(ref _editName, value)) SaveEditCommand.RaiseCanExecuteChanged(); } }
    /// <summary>Цвет привычки, выбираемый при редактировании.</summary>
    public string EditColor { get => _editColor; set => SetProperty(ref _editColor, value); }
    /// <summary>Команда перехода в режим редактирования.</summary>
    public AsyncRelayCommand EditCommand { get; }
    /// <summary>Команда сохранения изменённых названия и цвета.</summary>
    public AsyncRelayCommand SaveEditCommand { get; }
    /// <summary>Команда отмены редактирования.</summary>
    public AsyncRelayCommand CancelEditCommand { get; }
    /// <summary>Перестраивает полоску из семи дней, заканчивая сегодняшним.</summary>
    public void RefreshDays()
    {
        Days.Clear();
        for (var i = 6; i >= 0; i--) { var d = Today.AddDays(-i); Days.Add(new(d, _completedDates.Contains(d), ToggleDayAsync)); }
        Notify();
    }
    private void StartEdit()
    {
        EditName = _habit.Name; EditColor = _habit.ColorHex; SetEditing(true);
    }
    private void CancelEdit() => SetEditing(false);
    private void SetEditing(bool value)
    {
        _isEditing = value; OnPropertyChanged(nameof(IsEditing)); OnPropertyChanged(nameof(IsNotEditing));
    }
    private async Task SaveEditAsync()
    {
        var name = EditName.Trim(); if (name.Length == 0) return;
        try { await _updateHabit(_habit.Id, name, EditColor); }
        catch (Exception ex) { _onError(ex); return; }
        _habit.Name = name; _habit.ColorHex = EditColor;
        OnPropertyChanged(nameof(Name)); OnPropertyChanged(nameof(ColorHex));
        SetEditing(false);
    }
    private async Task ToggleDayAsync(HabitDayViewModel day)
    {
        if (day.Date != Today) return;
        var done = !day.IsDone; Apply(day, done);
        try { await _setEntry(_habit.Id, day.Date, done); }
        catch (Exception ex) { Apply(day, !done); _onError(ex); return; }
        _onChanged();
    }
    private void Apply(HabitDayViewModel day, bool done)
    {
        day.IsDone = done;
        if (done) _completedDates.Add(day.Date); else _completedDates.Remove(day.Date);
        Notify();
    }
    private void Notify()
    {
        OnPropertyChanged(nameof(Streak)); OnPropertyChanged(nameof(StreakText)); OnPropertyChanged(nameof(IsCompletedToday));
    }
}
internal static class Words
{
    /// <summary>Подбирает правильную форму слова по числу.</summary>
    public static string Plural(int n, string one, string few, string many) =>
        n % 100 is >= 11 and <= 14 ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
}
/// <summary>Главная ViewModel: список привычек, добавление, редактирование, удаление и сводка.</summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    /// <summary>Цвет привычки по умолчанию.</summary>
    public const string DefaultColor = "#7C5CFF";
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private readonly IHabitRepository _repository;
    private readonly IDialogService _dialogs;
    private readonly IDayChangeNotifier _dayNotifier;
    private bool _ready;
    private string _name = "", _color = DefaultColor, _date = "", _best = "—", _progress = "Нет привычек", _count = "0 привычек";
    private double _today;
    /// <summary>Создаёт главную ViewModel и инициализирует команды.</summary>
    public MainViewModel(IHabitRepository repo, IDialogService dialogs, IDayChangeNotifier dayNotifier)
    {
        _repository = repo; _dialogs = dialogs; _dayNotifier = dayNotifier;
        AddHabitCommand = new(_ => AddHabitAsync(), _ => _ready && !string.IsNullOrWhiteSpace(NewHabitName), ShowError);
        DeleteHabitCommand = new(p => DeleteHabitAsync((HabitViewModel)p!), p => p is HabitViewModel, ShowError);
        _dayNotifier.DayChanged += OnDayChanged;
        UpdateDateText(); RefreshSummary();
    }
    /// <summary>Коллекция привычек для отображения в списке.</summary>
    public ObservableCollection<HabitViewModel> Habits { get; } = new();
    /// <summary>Команда добавления новой привычки.</summary>
    public AsyncRelayCommand AddHabitCommand { get; }
    /// <summary>Команда удаления привычки.</summary>
    public AsyncRelayCommand DeleteHabitCommand { get; }
    /// <summary>Текст поля ввода новой привычки.</summary>
    public string NewHabitName { get => _name; set { if (SetProperty(ref _name, value)) AddHabitCommand.RaiseCanExecuteChanged(); } }
    /// <summary>Выбранный цвет новой привычки.</summary>
    public string SelectedColor { get => _color; set => SetProperty(ref _color, value); }
    /// <summary>Отформатированная текущая дата для заголовка окна.</summary>
    public string DateText { get => _date; private set => SetProperty(ref _date, value); }
    /// <summary>Текст лучшей серии среди привычек.</summary>
    public string BestStreakText { get => _best; private set => SetProperty(ref _best, value); }
    /// <summary>Текст прогресса выполнения привычек за сегодня.</summary>
    public string ProgressText { get => _progress; private set => SetProperty(ref _progress, value); }
    /// <summary>Текст количества привычек.</summary>
    public string CountText { get => _count; private set => SetProperty(ref _count, value); }
    /// <summary>Процент выполненных привычек за сегодня.</summary>
    public double TodayProgress { get => _today; private set => SetProperty(ref _today, value); }
    /// <summary>Признак того, что список привычек пуст.</summary>
    public bool IsEmpty => Habits.Count == 0;
    /// <summary>Загружает привычки из базы данных при старте приложения.</summary>
    public async Task InitializeAsync()
    {
        if (_ready) return;
        try
        {
            Habits.Clear();
            foreach (var h in await _repository.GetHabitsAsync()) Habits.Add(CreateHabitViewModel(h));
            RefreshSummary();
        }
        catch (Exception ex) { _dialogs.ShowError("Не удалось загрузить данные", ex.Message); }
        finally { _ready = true; AddHabitCommand.RaiseCanExecuteChanged(); }
    }
    /// <summary>Отписывается от источника смены даты и освобождает его ресурсы.</summary>
    public void Dispose()
    {
        _dayNotifier.DayChanged -= OnDayChanged;
        _dayNotifier.Dispose();
    }
    private void OnDayChanged()
    {
        foreach (var h in Habits) h.RefreshDays();
        UpdateDateText(); RefreshSummary();
    }
    private HabitViewModel CreateHabitViewModel(Habit h) => new(h, (id, date, done) => _repository.SetEntryAsync(id, date, done), (id, name, color) => _repository.UpdateHabitAsync(id, name, color), RefreshSummary, ShowError);
    private async Task AddHabitAsync()
    {
        var name = NewHabitName.Trim(); if (name.Length == 0) return;
        Habits.Insert(0, CreateHabitViewModel(await _repository.AddHabitAsync(name, SelectedColor)));
        NewHabitName = ""; RefreshSummary();
    }
    private async Task DeleteHabitAsync(HabitViewModel h)
    {
        if (!_dialogs.Confirm("Удаление привычки", $"Удалить привычку «{h.Name}»? Вся история отметок будет потеряна.")) return;
        await _repository.DeleteHabitAsync(h.Id); Habits.Remove(h); RefreshSummary();
    }
    private void RefreshSummary()
    {
        var total = Habits.Count; var done = Habits.Count(h => h.IsCompletedToday);
        TodayProgress = total == 0 ? 0 : done * 100.0 / total;
        ProgressText = total == 0 ? "Нет привычек" : $"{done} из {total} · {(int)Math.Round(done * 100.0 / total)}%";
        CountText = $"{total} {Words.Plural(total, "привычка", "привычки", "привычек")}";
        var best = total == 0 ? 0 : Habits.Max(h => h.Streak);
        BestStreakText = best == 0 ? "—" : $"{best} {Words.Plural(best, "день", "дня", "дней")}";
        OnPropertyChanged(nameof(IsEmpty));
    }
    private void UpdateDateText() => DateText = $"Сегодня · {DateTime.Now.ToString("dddd, d MMMM", Russian)}";
    private void ShowError(Exception ex) => _dialogs.ShowError("Ошибка базы данных", ex.Message);
}
/// <summary>Конвертер сравнения строк для привязки выбора цвета.</summary>
public sealed class StringEqualsConverter : IValueConverter
{
    /// <summary>Возвращает true, если значение совпадает с параметром.</summary>
    public object Convert(object? v, Type t, object? p, CultureInfo c) => string.Equals(v as string, p as string, StringComparison.OrdinalIgnoreCase);
    /// <summary>Возвращает цвет параметра при выборе радиокнопки.</summary>
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => v is true && p is string s ? s : Binding.DoNothing;
}
/// <summary>Точка входа приложения и корень композиции.</summary>
public partial class App : Application
{
    private MainViewModel? _vm;
    /// <summary>Создаёт БД, сервисы, ViewModel и показывает главное окно.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HabitTracker", "habits.db");
            var factory = new AppDbContextFactory(path);
            using (var db = factory.CreateDbContext()) db.Database.EnsureCreated();
            _vm = new(new HabitRepository(factory), new DialogService(), new DayChangeNotifier());
            MainWindow = new MainWindow(_vm); MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось запустить приложение:\n{ex.Message}", "Трекер привычек", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    /// <summary>Освобождает ресурсы ViewModel при выходе из приложения.</summary>
    protected override void OnExit(ExitEventArgs e) { _vm?.Dispose(); base.OnExit(e); }
}
/// <summary>Главное окно: только визуальная инициализация и привязка DataContext.</summary>
public partial class MainWindow : Window
{
    /// <summary>Создаёт окно, привязывает ViewModel и запускает загрузку данных.</summary>
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        SourceInitialized += (_, _) => WindowChrome.ApplyDarkTitleBar(this);
        Loaded += async (_, _) => { await vm.InitializeAsync(); NameBox.Focus(); };
    }
}
