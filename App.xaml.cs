using System.IO;
using System.Windows;
using HabitTracker.Data;
using HabitTracker.Services;
using HabitTracker.ViewModels;

namespace HabitTracker;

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
