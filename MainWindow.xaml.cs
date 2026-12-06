using System.Windows;
using HabitTracker.Services;
using HabitTracker.ViewModels;

namespace HabitTracker;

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
