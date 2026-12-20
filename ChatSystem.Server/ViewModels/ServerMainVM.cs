using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using ChatSystem.Server.Core;

namespace ChatSystem.Server.ViewModels;

/// <summary>Muc trong thanh dieu huong ben trai.</summary>
public sealed class NavItem
{
    public string Title { get; init; } = "";
    public string Glyph { get; init; } = "";
    public ViewModelBase Page { get; init; } = null!;
}

/// <summary>ViewModel cua cua so chinh: bat/tat Server va dieu huong giua cac trang quan tri.</summary>
public sealed class ServerMainVM : ViewModelBase
{
    private readonly ServerLog _log = new();
    private ServerRuntime? _runtime;
    private bool _isRunning;
    private string _portText = "9000";
    private string _statusText = "Server đang dừng";
    private NavItem? _selectedPage;

    public ServerMainVM()
    {
        Dashboard = new DashboardVM();
        Sessions = new SessionsVM();
        Users = new UsersVM();
        Groups = new GroupsVM();
        Moderation = new ModerationVM();
        Broadcast = new BroadcastVM();
        Logs = new LogsVM(_log);

        Broadcast.Detach();   // hien thong bao "Bat Server de gui" luc dau

        Pages = new ObservableCollection<NavItem>
        {
            new() { Title = "Tổng quan",        Glyph = "\uE80F", Page = Dashboard },
            new() { Title = "Phiên kết nối",    Glyph = "\uE774", Page = Sessions },
            new() { Title = "Người dùng",       Glyph = "\uE716", Page = Users },
            new() { Title = "Nhóm chat",        Glyph = "\uE902", Page = Groups },
            new() { Title = "Kiểm duyệt",       Glyph = "\uE7C1", Page = Moderation },
            new() { Title = "Thông báo",        Glyph = "\uE7ED", Page = Broadcast },
            new() { Title = "Nhật ký hệ thống", Glyph = "\uE8A5", Page = Logs },
        };
        _selectedPage = Pages[0];

        StartCommand = new AsyncCommand(_ => StartAsync(), _ => !IsRunning);
        StopCommand = new AsyncCommand(_ => StopAsync(), _ => IsRunning);

        try { _portText = ServerConfig.Load().Port.ToString(); }
        catch { /* thieu appsettings.json: giu cong mac dinh, bao loi khi bam Start */ }
    }

    public DashboardVM Dashboard { get; }
    public SessionsVM Sessions { get; }
    public UsersVM Users { get; }
    public GroupsVM Groups { get; }
    public ModerationVM Moderation { get; }
    public BroadcastVM Broadcast { get; }
    public LogsVM Logs { get; }

    public ObservableCollection<NavItem> Pages { get; }
    public AsyncCommand StartCommand { get; }
    public AsyncCommand StopCommand { get; }

    public NavItem? SelectedPage { get => _selectedPage; set => SetProperty(ref _selectedPage, value); }
    public string PortText { get => _portText; set => SetProperty(ref _portText, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (!SetProperty(ref _isRunning, value)) return;
            OnPropertyChanged(nameof(IsNotRunning));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsNotRunning => !IsRunning;

    public async Task StartAsync()
    {
        if (IsRunning) return;

        if (!int.TryParse(PortText, out int port) || port < 1 || port > 65535)
        {
            StatusText = "Cổng không hợp lệ (1 - 65535).";
            return;
        }

        ServerRuntime? runtime = null;
        try
        {
            var config = ServerConfig.Load();
            config.Port = port;

            runtime = await ServerBootstrap.CreateRuntimeAsync(config, _log);
            runtime.LogService.Start();
            runtime.Host.Start(port);
            runtime.Media.Start(config.MediaPort);   // cong RIENG cho am thanh / hinh anh cuoc goi
        }
        catch (Exception ex)
        {
            _log.Error("Không thể khởi động Server: " + ex.Message);
            if (runtime != null)
            {
                try { await runtime.LogService.StopAsync(); } catch { }
            }
            StatusText = "Lỗi: " + ex.Message;
            return;
        }

        _runtime = runtime;
        IsRunning = true;
        StatusText = $"Đang chạy · cổng {port} · media {runtime.Config.MediaPort}";

        Dashboard.Attach(runtime);
        Sessions.Attach(runtime);
        Users.Attach(runtime);
        Groups.Attach(runtime);
        Moderation.Attach(runtime);
        Broadcast.Attach(runtime);
    }

    public async Task StopAsync()
    {
        var rt = _runtime;
        if (rt == null) return;

        Dashboard.Detach();
        Sessions.Detach();
        Users.Detach();
        Groups.Detach();
        Moderation.Detach();
        Broadcast.Detach();

        rt.Media.Stop();
        await rt.Host.StopAsync();
        try { await rt.Users.ResetAllOnlineAsync(); } catch { }   // tra moi nguoi ve Offline trong DB
        await rt.LogService.StopAsync();

        _runtime = null;
        IsRunning = false;
        StatusText = "Server đang dừng";
    }
}
