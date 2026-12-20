using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using ChatSystem.Server.Core;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Models;

namespace ChatSystem.Server.ViewModels;

public sealed class UserRow : ViewModelBase
{
    private string _displayName = "";
    private bool _isOnline;
    private bool _isBanned;
    private string _lastSeenText = "";

    public UserRow(User u, bool online)
    {
        Id = u.Id;
        Username = u.Username;
        IsAdmin = u.Role == 1;
        Update(u, online);
    }

    public int Id { get; }
    public string Username { get; }
    public bool IsAdmin { get; }
    public string RoleText => IsAdmin ? "Admin" : "User";
    public bool CanBan => !IsAdmin;

    public string DisplayName { get => _displayName; private set => SetProperty(ref _displayName, value); }
    public string LastSeenText { get => _lastSeenText; private set => SetProperty(ref _lastSeenText, value); }

    public bool IsOnline
    {
        get => _isOnline;
        private set
        {
            if (!SetProperty(ref _isOnline, value)) return;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsBanned
    {
        get => _isBanned;
        private set
        {
            if (!SetProperty(ref _isBanned, value)) return;
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(BanButtonText));
        }
    }

    public string StatusText => IsBanned ? "Bị khóa" : IsOnline ? "Online" : "Offline";
    public string BanButtonText => IsBanned ? "Mở khóa" : "Khóa";

    public void Update(User u, bool online)
    {
        DisplayName = u.DisplayName;
        IsBanned = u.IsBanned != 0;
        IsOnline = online;
        LastSeenText = online ? "Đang online"
            : u.LastSeenAt is DateTime t
                ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm dd/MM/yyyy")
                : "-";
    }
}

public sealed class UsersVM : ViewModelBase
{
    private readonly DispatcherTimer _timer;
    private ServerRuntime? _rt;
    private string _searchText = "";
    private string _statusMessage = "";
    private bool _loading;

    public UsersVM()
    {
        View = new CollectionViewSource { Source = Rows }.View;
        View.Filter = FilterRow;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += async (_, _) => await LoadAsync();

        RefreshCommand = new AsyncCommand(_ => LoadAsync(), _ => _rt != null);
        ToggleBanCommand = new AsyncCommand(ToggleBanAsync, p => p is UserRow && _rt != null);
        ResetPasswordCommand = new AsyncCommand(ResetPasswordAsync, p => p is UserRow && _rt != null);
    }

    public ObservableCollection<UserRow> Rows { get; } = new();
    public ICollectionView View { get; }

    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand ToggleBanCommand { get; }
    public AsyncCommand ResetPasswordCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value)) return;
            View.Refresh();
        }
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public void Attach(ServerRuntime rt)
    {
        _rt = rt;
        _timer.Start();
        _ = LoadAsync();
    }

    public void Detach()
    {
        _timer.Stop();
        _rt = null;
        Rows.Clear();
        StatusMessage = "";
    }

    private bool FilterRow(object o)
    {
        if (o is not UserRow r) return false;
        string kw = SearchText.Trim();
        if (kw.Length == 0) return true;
        return r.Username.Contains(kw, StringComparison.OrdinalIgnoreCase)
            || r.DisplayName.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    private async Task LoadAsync()
    {
        var rt = _rt;
        if (rt == null || _loading) return;
        _loading = true;
        try
        {
            var users = await rt.Users.GetAllAsync();
            if (_rt == null) return;

            foreach (var u in users)
            {
                bool online = rt.Host.Sessions.IsOnline(u.Id);
                var row = Rows.FirstOrDefault(r => r.Id == u.Id);
                if (row == null) Rows.Add(new UserRow(u, online));
                else row.Update(u, online);
            }

            var ids = users.Select(u => u.Id).ToHashSet();
            foreach (var gone in Rows.Where(r => !ids.Contains(r.Id)).ToList()) Rows.Remove(gone);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không tải được danh sách người dùng: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task ToggleBanAsync(object? parameter)
    {
        if (parameter is not UserRow row || _rt == null) return;

        if (row.IsAdmin)
        {
            StatusMessage = "Không thể khóa tài khoản quản trị.";
            return;
        }

        bool ban = !row.IsBanned;
        if (ban)
        {
            var answer = MessageBox.Show(
                $"Khóa tài khoản \"{row.Username}\"?\nNếu đang online, người này sẽ bị ngắt kết nối ngay.",
                "Xác nhận khóa", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }

        await _rt.Admin.SetBannedAsync(row.Id, row.Username, ban);
        StatusMessage = ban ? $"Đã khóa tài khoản {row.Username}." : $"Đã mở khóa tài khoản {row.Username}.";
        await LoadAsync();
    }

    private async Task ResetPasswordAsync(object? parameter)
    {
        if (parameter is not UserRow row || _rt == null) return;

        var answer = MessageBox.Show(
            $"Đặt lại mật khẩu của \"{row.Username}\" về mặc định ({AdminService.DefaultPassword})?",
            "Xác nhận đặt lại mật khẩu", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        await _rt.Admin.ResetPasswordAsync(row.Id, row.Username);
        StatusMessage = $"Đã đặt lại mật khẩu của {row.Username} về {AdminService.DefaultPassword}.";
    }
}
