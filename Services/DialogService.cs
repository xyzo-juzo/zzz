using System.Windows;

namespace HabitTracker.Services;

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
