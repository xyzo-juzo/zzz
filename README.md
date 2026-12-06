# Трекер привычек — WPF + MVVM + EF Core (SQLite)

Десктопное приложение для ежедневных привычек: недельная сетка отметок,
автоматический подсчёт серии, прогресс за сегодня и хранение истории в базе данных.

![Главное окно приложения](docs/screenshots/main.png)

## Возможности

- Добавление привычки с названием и цветом (Enter в поле ввода тоже работает).
- Недельная полоска за последние 7 дней: отмечать и снимать отметку можно только за сегодня.
- Прошедшие дни отображаются для истории, но заблокированы от изменения.
- Текущая дата берётся из системных часов компьютера; после полуночи доступным становится новый день.
- Серия («🔥 N дней подряд») считается от сегодня; если сегодня ещё не отмечено — от вчера.
- Прогресс за сегодня и лучшая серия в шапке.
- Удаление привычки с подтверждением и каскадным удалением истории.
- Данные сохраняются в SQLite при каждом изменении.
- После полуночи недельная сетка и прогресс обновляются сами.

## Архитектура

Проект построен по паттерну **MVVM** и разделён на слои:

| Слой | Папка | Назначение |
| --- | --- | --- |
| Представление | `MainWindow.xaml`, `App.xaml` | Разметка, стили, шаблоны данных, привязки |
| ViewModel | `ViewModels/` | Состояние экрана, команды, вычисляемые свойства |
| Модели | `Models/` | Сущности предметной области (`Habit`, `HabitEntry`) |
| Сервисы | `Services/` | Репозиторий, диалоги, оформление окна |
| Данные | `Data/` | `DbContext` и фабрика контекстов EF Core |

Ключевые принципы:

- `MainWindow.xaml.cs` содержит только инициализацию окна и загрузку данных,
  бизнес-логики в code-behind нет.
- Все действия пользователя выполняются через `ICommand`
  (`AsyncRelayCommand`), а состояние отображается через привязки.
- ViewModel не знает о WPF-окнах: подтверждение удаления и сообщения об ошибках
  идут через интерфейс `IDialogService`.
- ViewModel зависит от `IHabitRepository`, а не от EF Core напрямую.

```
View (XAML)  ──binding──▶  ViewModel  ──▶  IHabitRepository  ──▶  EF Core  ──▶  SQLite
     ▲                         │
     └──── INotifyPropertyChanged / ICommand ────┘
```

## База данных

Используется **SQLite** через **Entity Framework Core 11**. Файл базы создаётся
при первом запуске:

```
%LOCALAPPDATA%\HabitTracker\habits.db
```

Схема:

- `Habits` — `Id` (PK), `Name`, `ColorHex`, `CreatedAt`;
- `HabitEntries` — `Id` (PK), `HabitId` (FK → `Habits.Id`, cascade delete), `Date`;
- уникальный индекс `(HabitId, Date)` не даёт поставить две отметки за один день.

Схема создаётся методом `Database.EnsureCreated()`. Для промышленной
эксплуатации в проекте можно перейти на миграции EF Core.

## Запуск

```powershell
dotnet run --project HabitTracker.csproj
```

Сборка: `dotnet build HabitTracker.csproj`

Требуется .NET 11 SDK с компонентом Windows Desktop.

## Структура проекта

| Файл / папка | Назначение |
| --- | --- |
| `App.xaml`, `App.xaml.cs` | Точка входа и корень композиции (БД, репозиторий, ViewModel, окно) |
| `MainWindow.xaml` | Стили, разметка, карточка привычки, пустое состояние |
| `MainWindow.xaml.cs` | Инициализация окна и загрузка данных при старте |
| `Models/Habit.cs` | Сущность привычки |
| `Models/HabitEntry.cs` | Отметка о выполнении за день |
| `Data/AppDbContext.cs` | Контекст EF Core и конфигурация модели |
| `Data/AppDbContextFactory.cs` | Фабрика короткоживущих контекстов |
| `Services/IHabitRepository.cs` | Контракт хранилища |
| `Services/HabitRepository.cs` | Реализация хранилища на EF Core |
| `Services/IDialogService.cs` | Контракт диалогов |
| `Services/DialogService.cs` | Реализация диалогов на `MessageBox` |
| `ViewModels/MainViewModel.cs` | Список привычек, добавление, удаление, сводка |
| `ViewModels/HabitViewModel.cs` | Недельная полоска, серия, сохранение отметок |
| `ViewModels/HabitDayViewModel.cs` | Один день недельной полоски |
| `ViewModels/ObservableObject.cs` | База для `INotifyPropertyChanged` |
| `ViewModels/AsyncRelayCommand.cs` | Асинхронные команды `ICommand` |
| `Converters/StringEqualsConverter.cs` | Привязка выбора цвета к строковому свойству |
| `docs/Отчёт.md` | Текст курсовой работы |
| `docs/Отчёт.html` | Версия отчёта для импорта в Google Docs |

## Сброс данных

Закройте приложение и удалите файл:

```powershell
Remove-Item "$env:LOCALAPPDATA\HabitTracker\habits.db"
```

При следующем запуске база будет создана заново.

## Документация

Полный текст курсовой работы с анализом, проектированием, листингами и
тестированием — в файле [`docs/Отчёт.md`](docs/Отчёт.md).
