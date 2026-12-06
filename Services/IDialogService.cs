namespace HabitTracker.Services;

/// <summary>
/// Диалоги вынесены за пределы ViewModel, чтобы она не зависела от WPF.
/// </summary>
public interface IDialogService
{
    bool Confirm(string title, string message);

    void ShowError(string title, string message);
}
