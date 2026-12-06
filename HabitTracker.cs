// Habit Tracker РІР‚вЂќ Р Р†Р ВµРЎРѓРЎРЉ C#-Р С”Р С•Р Т‘ Р Р† Р С•Р Т‘Р Р…Р С•Р С РЎвЂћР В°Р в„–Р В»Р Вµ (MVVM + EF Core + SQLite).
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
public sealed class Habit
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#7C5CFF";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<HabitEntry> Entries { get; set; } = new();
}
public sealed class HabitEntry
{
    public int Id { get; set; }
    public int HabitId { get; set; }
    public Habit? Habit { get; set; }
    public DateOnly Date { get; set; }
}
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Habit> Habits => Set<Habit>();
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
public sealed class AppDbContextFactory(string databasePath) : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options = Build(databasePath);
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
public interface IHabitRepository
{
    Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken ct = default);
    Task<Habit> AddHabitAsync(string name, string color, CancellationToken ct = default);
    Task DeleteHabitAsync(int id, CancellationToken ct = default);
    Task SetEntryAsync(int id, DateOnly date, bool done, CancellationToken ct = default);
}
public sealed class HabitRepository(IDbContextFactory<AppDbContext> factory) : IHabitRepository
{
    public async Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Habits.AsNoTracking().Include(h => h.Entries).OrderByDescending(h => h.CreatedAt).ToListAsync(ct);
    }
    public async Task<Habit> AddHabitAsync(string name, string color, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var habit = new Habit { Name = name.Trim(), ColorHex = color, CreatedAt = DateTime.UtcNow };
        db.Habits.Add(habit); await db.SaveChangesAsync(ct); return habit;
    }
    public async Task DeleteHabitAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Habits.Where(h => h.Id == id).ExecuteDeleteAsync(ct);
    }
    public async Task SetEntryAsync(int id, DateOnly date, bool done, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var entry = await db.Entries.FirstOrDefaultAsync(e => e.HabitId == id && e.Date == date, ct);
        if (done == (entry is not null)) return;
        if (done) db.Entries.Add(new HabitEntry { HabitId = id, Date = date }); else db.Entries.Remove(entry!);
        await db.SaveChangesAsync(ct);
    }
}
public interface IDialogService
{
    bool Confirm(string title, string message);
    void ShowError(string title, string message);
}
public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message)
    {
        var w = Owner();
        var r = w is null ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            : MessageBox.Show(w, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        return r == MessageBoxResult.Yes;
    }
    public void ShowError(string title, string message)
    {
        var w = Owner();
        if (w is null) MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        else MessageBox.Show(w, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
    private static Window? Owner() => Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;
}
public static class WindowChrome
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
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
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; OnPropertyChanged(name); return true;
    }
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new(name));
}
public sealed class AsyncRelayCommand(Func<object?, Task> run, Func<object?, bool>? canRun = null, Action<Exception>? onError = null) : ICommand
{
    private bool _running;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? p) => !_running && (canRun?.Invoke(p) ?? true);
    public async void Execute(object? p)
    {
        if (!CanExecute(p)) return;
        _running = true; RaiseCanExecuteChanged();
        try { await run(p); } catch (Exception ex) { onError?.Invoke(ex); }
        finally { _running = false; RaiseCanExecuteChanged(); }
    }
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
public sealed class HabitDayViewModel : ObservableObject
{
    private static readonly string[] Weekdays = { "Р С—Р Р…", "Р Р†РЎвЂљ", "РЎРѓРЎР‚", "РЎвЂЎРЎвЂљ", "Р С—РЎвЂљ", "РЎРѓР В±", "Р Р†РЎРѓ" };
    private bool _done;
    public HabitDayViewModel(DateOnly date, bool done, Func<HabitDayViewModel, Task> toggle)
    {
        Date = date; _done = done;
        ToggleCommand = new(_ => toggle(this), _ => CanToggle);
    }
    public DateOnly Date { get; }
    public string WeekdayLabel => Weekdays[((int)Date.DayOfWeek + 6) % 7];
    public string DayNumber => Date.Day.ToString(CultureInfo.InvariantCulture);
    public bool IsToday => Date == DateOnly.FromDateTime(DateTime.Today);
    public bool CanToggle => IsToday;
    public string ToggleHint => IsToday ? "Р С›РЎвЂљР СР ВµРЎвЂљР С‘РЎвЂљРЎРЉ Р Р†РЎвЂ№Р С—Р С•Р В»Р Р…Р ВµР Р…Р С‘Р Вµ Р В·Р В° РЎРѓР ВµР С–Р С•Р Т‘Р Р…РЎРЏ" : "Р СџРЎР‚Р С•РЎв‚¬Р ВµР Т‘РЎв‚¬Р С‘Р в„– Р Т‘Р ВµР Р…РЎРЉ Р С‘Р В·Р СР ВµР Р…Р С‘РЎвЂљРЎРЉ Р Р…Р ВµР В»РЎРЉР В·РЎРЏ";
    public bool IsDone { get => _done; set => SetProperty(ref _done, value); }
    public AsyncRelayCommand ToggleCommand { get; }
}
public sealed class HabitViewModel : ObservableObject
{
    private readonly Habit _habit;
    private readonly Func<int, DateOnly, bool, Task> _setEntry;
    private readonly Action _onChanged;
    private readonly Action<Exception> _onError;
    private readonly HashSet<DateOnly> _completedDates;
    public HabitViewModel(Habit habit, Func<int, DateOnly, bool, Task> setEntry, Action changed, Action<Exception> error)
    {
        _habit = habit; _setEntry = setEntry; _onChanged = changed; _onError = error;
        _completedDates = habit.Entries.Select(e => e.Date).ToHashSet();
        RefreshDays();
    }
    public int Id => _habit.Id;
    public string Name => _habit.Name;
    public string ColorHex => _habit.ColorHex;
    public ObservableCollection<HabitDayViewModel> Days { get; } = new();
    public bool IsCompletedToday => _completedDates.Contains(Today);
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    public int Streak
    {
        get
        {
            var d = Today; if (!_completedDates.Contains(d)) d = d.AddDays(-1);
            var n = 0; while (_completedDates.Contains(d)) { n++; d = d.AddDays(-1); }
            return n;
        }
    }
    public string StreakText => Streak == 0
        ? "Р РЋР ВµРЎР‚Р С‘РЎРЏ Р ВµРЎвЂ°РЎвЂ Р Р…Р Вµ Р Р…Р В°РЎвЂЎР В°РЎвЂљР В°"
        : $"СЂСџвЂќТђ {Streak} {Words.Plural(Streak, "Р Т‘Р ВµР Р…РЎРЉ", "Р Т‘Р Р…РЎРЏ", "Р Т‘Р Р…Р ВµР в„–")} Р С—Р С•Р Т‘РЎР‚РЎРЏР Т‘";
    public void RefreshDays()
    {
        Days.Clear();
        for (var i = 6; i >= 0; i--) { var d = Today.AddDays(-i); Days.Add(new(d, _completedDates.Contains(d), ToggleDayAsync)); }
        Notify();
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
    public static string Plural(int n, string one, string few, string many) =>
        n % 100 is >= 11 and <= 14 ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
}
public sealed class MainViewModel : ObservableObject, IDisposable
{
    public const string DefaultColor = "#7C5CFF";
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private readonly IHabitRepository _repository;
    private readonly IDialogService _dialogs;
    private readonly DispatcherTimer _timer;
    private DateTime _day = DateTime.Today;
    private bool _ready;
    private string _name = "", _color = DefaultColor, _date = "", _best = "РІР‚вЂќ", _progress = "Р СњР ВµРЎвЂљ Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР ВµР С”", _count = "0 Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР ВµР С”";
    private double _today;
    public MainViewModel(IHabitRepository repo, IDialogService dialogs)
    {
        _repository = repo; _dialogs = dialogs;
        AddHabitCommand = new(_ => AddHabitAsync(), _ => _ready && !string.IsNullOrWhiteSpace(NewHabitName), ShowError);
        DeleteHabitCommand = new(p => DeleteHabitAsync((HabitViewModel)p!), p => p is HabitViewModel, ShowError);
        UpdateDateText(); RefreshSummary();
        _timer = new() { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += OnTick; _timer.Start();
    }
    public ObservableCollection<HabitViewModel> Habits { get; } = new();
    public AsyncRelayCommand AddHabitCommand { get; }
    public AsyncRelayCommand DeleteHabitCommand { get; }
    public string NewHabitName { get => _name; set { if (SetProperty(ref _name, value)) AddHabitCommand.RaiseCanExecuteChanged(); } }
    public string SelectedColor { get => _color; set => SetProperty(ref _color, value); }
    public string DateText { get => _date; private set => SetProperty(ref _date, value); }
    public string BestStreakText { get => _best; private set => SetProperty(ref _best, value); }
    public string ProgressText { get => _progress; private set => SetProperty(ref _progress, value); }
    public string CountText { get => _count; private set => SetProperty(ref _count, value); }
    public double TodayProgress { get => _today; private set => SetProperty(ref _today, value); }
    public bool IsEmpty => Habits.Count == 0;
    public async Task InitializeAsync()
    {
        if (_ready) return;
        try
        {
            Habits.Clear();
            foreach (var h in await _repository.GetHabitsAsync()) Habits.Add(CreateHabitViewModel(h));
            RefreshSummary();
        }
        catch (Exception ex) { _dialogs.ShowError("Р СњР Вµ РЎС“Р Т‘Р В°Р В»Р С•РЎРѓРЎРЉ Р В·Р В°Р С–РЎР‚РЎС“Р В·Р С‘РЎвЂљРЎРЉ Р Т‘Р В°Р Р…Р Р…РЎвЂ№Р Вµ", ex.Message); }
        finally { _ready = true; AddHabitCommand.RaiseCanExecuteChanged(); }
    }
    public void Dispose() { _timer.Stop(); _timer.Tick -= OnTick; }
    private HabitViewModel CreateHabitViewModel(Habit h) => new(h, (id, date, done) => _repository.SetEntryAsync(id, date, done), RefreshSummary, ShowError);
    private async Task AddHabitAsync()
    {
        var name = NewHabitName.Trim(); if (name.Length == 0) return;
        Habits.Insert(0, CreateHabitViewModel(await _repository.AddHabitAsync(name, SelectedColor)));
        NewHabitName = ""; RefreshSummary();
    }
    private async Task DeleteHabitAsync(HabitViewModel h)
    {
        if (!_dialogs.Confirm("Р Р€Р Т‘Р В°Р В»Р ВµР Р…Р С‘Р Вµ Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР С”Р С‘", $"Р Р€Р Т‘Р В°Р В»Р С‘РЎвЂљРЎРЉ Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР С”РЎС“ Р’В«{h.Name}Р’В»? Р вЂ™РЎРѓРЎРЏ Р С‘РЎРѓРЎвЂљР С•РЎР‚Р С‘РЎРЏ Р С•РЎвЂљР СР ВµРЎвЂљР С•Р С” Р В±РЎС“Р Т‘Р ВµРЎвЂљ Р С—Р С•РЎвЂљР ВµРЎР‚РЎРЏР Р…Р В°.")) return;
        await _repository.DeleteHabitAsync(h.Id); Habits.Remove(h); RefreshSummary();
    }
    private void RefreshSummary()
    {
        var total = Habits.Count; var done = Habits.Count(h => h.IsCompletedToday);
        TodayProgress = total == 0 ? 0 : done * 100.0 / total;
        ProgressText = total == 0 ? "Р СњР ВµРЎвЂљ Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР ВµР С”" : $"{done} Р С‘Р В· {total} Р’В· {(int)Math.Round(done * 100.0 / total)}%";
        CountText = $"{total} {Words.Plural(total, "Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР С”Р В°", "Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР С”Р С‘", "Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР ВµР С”")}";
        var best = total == 0 ? 0 : Habits.Max(h => h.Streak);
        BestStreakText = best == 0 ? "РІР‚вЂќ" : $"{best} {Words.Plural(best, "Р Т‘Р ВµР Р…РЎРЉ", "Р Т‘Р Р…РЎРЏ", "Р Т‘Р Р…Р ВµР в„–")}";
        OnPropertyChanged(nameof(IsEmpty));
    }
    private void UpdateDateText() => DateText = $"Р РЋР ВµР С–Р С•Р Т‘Р Р…РЎРЏ Р’В· {DateTime.Now.ToString("dddd, d MMMM", Russian)}";
    private void OnTick(object? sender, EventArgs e)
    {
        if (DateTime.Today == _day) return;
        _day = DateTime.Today;
        foreach (var h in Habits) h.RefreshDays();
        UpdateDateText(); RefreshSummary();
    }
    private void ShowError(Exception ex) => _dialogs.ShowError("Р С›РЎв‚¬Р С‘Р В±Р С”Р В° Р В±Р В°Р В·РЎвЂ№ Р Т‘Р В°Р Р…Р Р…РЎвЂ№РЎвЂ¦", ex.Message);
}
public sealed class StringEqualsConverter : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => string.Equals(v as string, p as string, StringComparison.OrdinalIgnoreCase);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => v is true && p is string s ? s : Binding.DoNothing;
}
public partial class App : Application
{
    private MainViewModel? _vm;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HabitTracker", "habits.db");
            var factory = new AppDbContextFactory(path);
            using (var db = factory.CreateDbContext()) db.Database.EnsureCreated();
            _vm = new(new HabitRepository(factory), new DialogService());
            MainWindow = new MainWindow(_vm); MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Р СњР Вµ РЎС“Р Т‘Р В°Р В»Р С•РЎРѓРЎРЉ Р В·Р В°Р С—РЎС“РЎРѓРЎвЂљР С‘РЎвЂљРЎРЉ Р С—РЎР‚Р С‘Р В»Р С•Р В¶Р ВµР Р…Р С‘Р Вµ:\n{ex.Message}", "Р СћРЎР‚Р ВµР С”Р ВµРЎР‚ Р С—РЎР‚Р С‘Р Р†РЎвЂ№РЎвЂЎР ВµР С”", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e) { _vm?.Dispose(); base.OnExit(e); }
}
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        SourceInitialized += (_, _) => WindowChrome.ApplyDarkTitleBar(this);
        Loaded += async (_, _) => { await vm.InitializeAsync(); NameBox.Focus(); };
    }
}
