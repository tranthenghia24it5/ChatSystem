using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Server.ViewModels;

/// <summary>Mot thanh vien trong bang chi tiet nhom.</summary>
public sealed class GroupMemberRow
{
    public GroupMemberRow(GroupMemberDto m)
    {
        DisplayName = m.DisplayName;
        Username = m.Username;
        RoleText = m.IsOwner ? "Trưởng nhóm" : m.IsAdmin ? "Quản trị viên" : "Thành viên";
        IsPrivileged = m.IsAdmin;
    }

    public string DisplayName { get; }
    public string Username { get; }
    public string RoleText { get; }
    public bool IsPrivileged { get; }
}

public sealed class GroupRow : ViewModelBase
{
    private string _name = "";
    private int _memberCount;
    private int _messageCount;
    private bool _isDisbanded;
    private bool _requireApproval;

    public GroupRow(AdminGroupRow r)
    {
        Id = r.Id;
        OwnerName = string.IsNullOrEmpty(r.OwnerName) ? "#" + r.OwnerId : r.OwnerName!;
        CreatedText = r.CreatedAt is DateTime t
            ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm dd/MM/yyyy") : "-";
        Update(r);
    }

    public int Id { get; }
    public string OwnerName { get; }
    public string CreatedText { get; }

    public string Name { get => _name; private set => SetProperty(ref _name, value); }
    public int MemberCount { get => _memberCount; private set => SetProperty(ref _memberCount, value); }
    public int MessageCount { get => _messageCount; private set => SetProperty(ref _messageCount, value); }

    public bool RequireApproval { get => _requireApproval; private set { if (SetProperty(ref _requireApproval, value)) OnPropertyChanged(nameof(ApprovalText)); } }
    public string ApprovalText => RequireApproval ? "Bật" : "Tắt";

    public bool IsDisbanded
    {
        get => _isDisbanded;
        private set
        {
            if (!SetProperty(ref _isDisbanded, value)) return;
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(CanDisband));
        }
    }

    public string StatusText => IsDisbanded ? "Đã giải tán" : "Hoạt động";
    public bool CanDisband => !IsDisbanded;

    public void Update(AdminGroupRow r)
    {
        Name = r.Name;
        MemberCount = r.MemberCount;
        MessageCount = r.MessageCount;
        RequireApproval = r.RequireApproval != 0;
        IsDisbanded = r.IsDisbanded != 0;
    }
}

/// <summary>Trang quan ly nhom chat: danh sach, thanh vien cua nhom dang chon, giai tan nhom.</summary>
public sealed class GroupsVM : ViewModelBase
{
    private readonly DispatcherTimer _timer;
    private ServerRuntime? _rt;
    private string _searchText = "";
    private string _statusMessage = "";
    private bool _loading;
    private GroupRow? _selected;
    private string _membersTitle = "Chọn một nhóm để xem thành viên";

    public GroupsVM()
    {
        View = new CollectionViewSource { Source = Rows }.View;
        View.Filter = FilterRow;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += async (_, _) => await LoadAsync();

        RefreshCommand = new AsyncCommand(_ => LoadAsync(), _ => _rt != null);
        DisbandCommand = new AsyncCommand(DisbandAsync, p => p is GroupRow { CanDisband: true } && _rt != null);
    }

    public ObservableCollection<GroupRow> Rows { get; } = new();
    public ObservableCollection<GroupMemberRow> Members { get; } = new();
    public ICollectionView View { get; }

    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand DisbandCommand { get; }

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
    public string MembersTitle { get => _membersTitle; private set => SetProperty(ref _membersTitle, value); }

    public GroupRow? SelectedGroup
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value)) return;
            _ = LoadMembersAsync();
        }
    }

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
        Members.Clear();
        MembersTitle = "Chọn một nhóm để xem thành viên";
        StatusMessage = "";
    }

    private bool FilterRow(object o)
    {
        if (o is not GroupRow r) return false;
        string kw = SearchText.Trim();
        return kw.Length == 0
            || r.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
            || r.OwnerName.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    private async Task LoadAsync()
    {
        var rt = _rt;
        if (rt == null || _loading) return;
        _loading = true;
        try
        {
            var groups = await rt.Groups.GetAllForAdminAsync();
            if (_rt == null) return;

            foreach (var g in groups)
            {
                var row = Rows.FirstOrDefault(r => r.Id == g.Id);
                if (row == null) Rows.Add(new GroupRow(g));
                else row.Update(g);
            }

            var ids = groups.Select(g => g.Id).ToHashSet();
            foreach (var gone in Rows.Where(r => !ids.Contains(r.Id)).ToList()) Rows.Remove(gone);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không tải được danh sách nhóm: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadMembersAsync()
    {
        var rt = _rt;
        var group = SelectedGroup;
        Members.Clear();
        if (rt == null || group == null) { MembersTitle = "Chọn một nhóm để xem thành viên"; return; }

        MembersTitle = $"Thành viên của \"{group.Name}\"";
        try
        {
            var members = await rt.Groups.GetMembersAsync(group.Id);
            if (!ReferenceEquals(group, SelectedGroup)) return;       // da chon nhom khac
            foreach (var m in members) Members.Add(new GroupMemberRow(m));
        }
        catch (Exception ex)
        {
            StatusMessage = "Không tải được thành viên: " + ex.Message;
        }
    }

    private async Task DisbandAsync(object? parameter)
    {
        if (parameter is not GroupRow row || _rt == null) return;

        var answer = MessageBox.Show(
            $"Giải tán nhóm \"{row.Name}\" ({row.MemberCount} thành viên)?\n\n" +
            "Mọi thành viên sẽ không thể nhắn tin trong nhóm nữa và nhóm biến mất khỏi danh sách của họ. " +
            "Thao tác này không hoàn tác được.",
            "Xác nhận giải tán nhóm", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            await _rt.Admin.DisbandGroupAsync(row.Id, row.Name);
            StatusMessage = $"Đã giải tán nhóm \"{row.Name}\".";
            await LoadAsync();
            await LoadMembersAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Giải tán thất bại: " + ex.Message;
        }
    }
}
