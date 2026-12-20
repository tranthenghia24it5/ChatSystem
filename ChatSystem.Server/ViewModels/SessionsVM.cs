using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using ChatSystem.Server.Core;

namespace ChatSystem.Server.ViewModels;

/// <summary>Mot dong trong bang "Phien ket noi".</summary>
public sealed class SessionRow : ViewModelBase
{
    public SessionRow(ClientSession session) => Session = session;

    public ClientSession Session { get; }

    public string UserIdText => Session.UserId?.ToString() ?? "-";
    public string Username => Session.Username ?? "(chưa đăng nhập)";
    public string ClientIp => Session.ClientIp;
    public int ClientPort => Session.ClientPort;
    public string ConnectedText => Session.ConnectedAt.ToString("HH:mm:ss dd/MM");

    public string DurationText
    {
        get
        {
            var d = DateTime.Now - Session.ConnectedAt;
            return $"{(int)d.TotalHours:00}:{d.Minutes:00}:{d.Seconds:00}";
        }
    }

    public string StatusText => Session.Status switch
    {
        "Authenticated" => "Đã đăng nhập",
        "Connected" => "Chờ đăng nhập",
        _ => "Đã đóng"
    };

    /// <summary>Bao giao dien doc lai moi cot (Username, Status, Duration thay doi theo thoi gian).</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}

public sealed class SessionsVM : ViewModelBase
{
    private readonly DispatcherTimer _timer;
    private ServerRuntime? _rt;
    private string _summary = "Server đang dừng";

    public SessionsVM()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Sync();

        KickCommand = new AsyncCommand(KickAsync, p => p is SessionRow);
    }

    public ObservableCollection<SessionRow> Rows { get; } = new();
    public AsyncCommand KickCommand { get; }

    public string Summary { get => _summary; private set => SetProperty(ref _summary, value); }

    public void Attach(ServerRuntime rt)
    {
        _rt = rt;
        _timer.Start();
        Sync();
    }

    public void Detach()
    {
        _timer.Stop();
        _rt = null;
        Rows.Clear();
        Summary = "Server đang dừng";
    }

    /// <summary>Dong bo bang voi danh sach session hien tai cua Server.</summary>
    private void Sync()
    {
        var rt = _rt;
        if (rt == null) return;

        var live = rt.Host.Sessions.Snapshot().Where(s => !s.IsClosed).ToList();

        foreach (var gone in Rows.Where(r => !live.Contains(r.Session)).ToList())
            Rows.Remove(gone);

        foreach (var s in live.OrderBy(s => s.ConnectedAt))
        {
            var row = Rows.FirstOrDefault(r => ReferenceEquals(r.Session, s));
            if (row == null) Rows.Insert(0, new SessionRow(s));   // ket noi moi nhat o tren cung
            else row.Refresh();
        }

        int loggedIn = live.Count(s => s.IsAuthenticated);
        Summary = $"{live.Count} kết nối · {loggedIn} đã đăng nhập";
    }

    private async Task KickAsync(object? parameter)
    {
        if (parameter is not SessionRow row || _rt == null) return;
        await _rt.Admin.KickAsync(row.Session);
        Sync();
    }
}
