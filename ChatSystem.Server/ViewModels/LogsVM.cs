using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using ChatSystem.Server.Core;

namespace ChatSystem.Server.ViewModels;

public sealed class LogRow
{
    public LogRow(LogEntry e)
    {
        Time = e.Time.ToString("HH:mm:ss");
        Level = e.Level;
        Message = e.Message;
    }

    public string Time { get; }
    public string Level { get; }
    public string Message { get; }
}

/// <summary>Nhat ky he thong truc tiep: nhan log tu ServerLog (ca khi Server dang dung).</summary>
public sealed class LogsVM : ViewModelBase
{
    private const int MaxRows = 2000;
    private const string AllLevels = "Tất cả";

    private string _selectedLevel = AllLevels;
    private bool _autoScroll = true;

    public LogsVM(ServerLog log)
    {
        View = new CollectionViewSource { Source = Rows }.View;
        View.Filter = o => o is LogRow r && (SelectedLevel == AllLevels || r.Level == SelectedLevel);

        ClearCommand = new RelayCommand(_ => Rows.Clear());

        // ServerLog phat tren thread bat ky -> chuyen len UI thread
        log.Logged += entry => Application.Current?.Dispatcher.InvokeAsync(() => Add(entry));
    }

    public ObservableCollection<LogRow> Rows { get; } = new();
    public ICollectionView View { get; }
    public string[] LevelOptions { get; } = { AllLevels, "INFO", "WARN", "ERROR", "SOCKET_EVENT" };
    public RelayCommand ClearCommand { get; }

    /// <summary>View lang nghe de cuon xuong dong moi nhat.</summary>
    public event Action? RowAdded;

    public string SelectedLevel
    {
        get => _selectedLevel;
        set
        {
            if (!SetProperty(ref _selectedLevel, value)) return;
            View.Refresh();
        }
    }

    public bool AutoScroll { get => _autoScroll; set => SetProperty(ref _autoScroll, value); }

    private void Add(LogEntry entry)
    {
        Rows.Add(new LogRow(entry));
        if (Rows.Count > MaxRows) Rows.RemoveAt(0);
        RowAdded?.Invoke();
    }
}
