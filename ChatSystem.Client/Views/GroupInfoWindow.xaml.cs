using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ChatSystem.Client.Models;
using ChatSystem.Client.ViewModels;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Views;

/// <summary>
/// Thong tin nhom: thanh vien (vai tro), them thanh vien, roi nhom.
/// Quan tri vien: bo nhiem / go quan tri vien, bat tat phe duyet thanh vien moi, duyet yeu cau.
/// </summary>
public partial class GroupInfoWindow : Window
{
    public sealed class MemberItem
    {
        public UserModel User { get; init; } = null!;
        public GroupMemberDto Dto { get; init; } = null!;
        public string Subtitle { get; init; } = "";
        public bool HasRoleAction { get; init; }
        public string RoleActionText { get; init; } = "";
        public bool HasRemoveAction { get; init; }
    }

    public sealed class RequestItem
    {
        public UserModel User { get; init; } = null!;
        public GroupRequestDto Dto { get; init; } = null!;
        public string Subtitle { get; init; } = "";
    }

    private readonly UserModel _group;
    private readonly MainViewModel _vm;
    private List<GroupMemberDto> _members = new();
    private List<GroupRequestDto> _requests = new();

    public GroupInfoWindow(UserModel group, MainViewModel vm)
    {
        InitializeComponent();
        _group = group;
        _vm = vm;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var members = await _vm.GetGroupMembersAsync(_group);
        if (members == null) return;
        _members = members;
        _requests = await _vm.GetGroupRequestsAsync(_group);

        Render();
    }

    private void Render()
    {
        bool admin = _group.IsGroupAdmin;
        bool owner = _group.IsGroupOwner;

        NameText.Text = _group.DisplayName;
        GroupAvatar.DataContext = _group;                                  // Id am: anh dai dien cua nhom
        GroupAvatarButtons.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = $"{_members.Count} thành viên";

        // ---- Cai dat phe duyet (quan tri vien) ----
        SettingsCard.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        ApprovalHint.Text = _group.RequireApproval
            ? "Đang bật: bạn bè do thành viên thường thêm vào phải chờ quản trị viên duyệt."
            : "Đang tắt: mọi thành viên có thể thêm bạn bè vào nhóm ngay.";
        ApprovalButton.Content = _group.RequireApproval ? "Đang bật" : "Đang tắt";
        ApprovalButton.Style = (Style)FindResource(_group.RequireApproval ? "PrimaryPillButton" : "SoftPillButton");

        // ---- Yeu cau cho duyet ----
        RequestsPanel.Visibility = admin && _requests.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        RequestsTitle.Text = $"Chờ duyệt ({_requests.Count})";
        RequestList.ItemsSource = _requests.Select(r => new RequestItem
        {
            Dto = r,
            User = new UserModel { Id = r.UserId, DisplayName = r.UserName, Username = r.Username },
            Subtitle = $"Được thêm bởi {r.RequestedByName}"
        }).ToList();

        // ---- Thanh vien ----
        MemberList.ItemsSource = _members.Select(m =>
        {
            string role = m.IsOwner ? "Trưởng nhóm" : m.IsAdmin ? "Quản trị viên" : "";
            bool canAppoint = admin && !m.IsOwner && !m.IsAdmin;
            bool canRemove = owner && !m.IsOwner && m.IsAdmin;          // chi truong nhom duoc go quyen quan tri vien
            return new MemberItem
            {
                Dto = m,
                User = new UserModel { Id = m.UserId, DisplayName = m.DisplayName, Username = m.Username },
                Subtitle = "@" + m.Username + (role.Length > 0 ? " · " + role : ""),
                HasRoleAction = canAppoint || canRemove,
                RoleActionText = canAppoint ? "Bổ nhiệm QTV" : "Gỡ QTV",
                HasRemoveAction = admin && !m.IsOwner && (owner || !m.IsAdmin)
            };
        }).ToList();

        AddButton.Content = admin || !_group.RequireApproval ? "Thêm thành viên" : "Đề xuất thêm";
    }

    /// <summary>Doi anh nhom: chon anh -> keo / phong to -> gui len (chi truong nhom / quan tri vien).</summary>
    private async void ChangeGroupAvatar_Click(object sender, RoutedEventArgs e)
    {
        byte[]? jpeg = AvatarCropWindow.ChooseAndCrop(this, "Chỉnh ảnh nhóm");
        if (jpeg != null) await _vm.SetGroupAvatarAsync(_group, jpeg);
    }

    private async void RemoveGroupAvatar_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Xóa ảnh đại diện của nhóm?", "Chat System", MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes)
            await _vm.RemoveGroupAvatarAsync(_group);
    }

    private async void RenameGroup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new GroupRenameWindow(_group.DisplayName) { Owner = this };
        if (dialog.ShowDialog() == true && await _vm.RenameGroupAsync(_group, dialog.GroupName))
            await LoadAsync();
    }

    /// <summary>Bam avatar thanh vien: mo trang ca nhan cua ho.</summary>
    private void MemberAvatar_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is UserModel user) _vm.RequestProfile(user.Id);
    }

    private async void RoleButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not MemberItem item) return;
        if (await _vm.SetGroupRoleAsync(_group, item.Dto.UserId, !item.Dto.IsAdmin))
            await LoadAsync();
    }

    private async void RemoveMember_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not MemberItem item) return;
        if (MessageBox.Show(this, $"Xóa {item.Dto.DisplayName} khỏi nhóm \"{_group.DisplayName}\"?",
                "Chat System", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        if (await _vm.RemoveGroupMemberAsync(_group, item.Dto.UserId))
            await LoadAsync();
    }

    private async void ApprovalButton_Click(object sender, RoutedEventArgs e)
    {
        if (await _vm.SetGroupApprovalAsync(_group, !_group.RequireApproval))
            Render();
    }

    private async void ApproveButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RequestItem item
            && await _vm.RespondGroupRequestAsync(_group, item.Dto.RequestId, approve: true))
            await LoadAsync();
    }

    private async void RejectButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RequestItem item
            && await _vm.RespondGroupRequestAsync(_group, item.Dto.RequestId, approve: false))
            await LoadAsync();
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var pending = _requests.Select(r => r.UserId).ToHashSet();
        var candidates = _vm.Friends
            .Where(f => _members.All(m => m.UserId != f.Id) && !pending.Contains(f.Id)).ToList();
        if (candidates.Count == 0)
        {
            MessageBox.Show(this, "Không còn người bạn nào để thêm (đã ở trong nhóm hoặc đang chờ duyệt).",
                "Chat System", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string title = AddButton.Content as string ?? "Thêm thành viên";
        var dialog = new GroupPickerWindow(title, "Xác nhận", candidates, askName: false) { Owner = this };
        if (dialog.ShowDialog() == true && await _vm.AddGroupMembersAsync(_group, dialog.SelectedIds))
            await LoadAsync();
    }

    private async void LeaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (await _vm.LeaveGroupAsync(_group)) Close();
    }
}
