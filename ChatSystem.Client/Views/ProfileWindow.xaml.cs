using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChatSystem.Client.Models;
using ChatSystem.Client.Services;
using ChatSystem.Client.ViewModels;
using ChatSystem.Shared.Dtos;
using Microsoft.Win32;

namespace ChatSystem.Client.Views;

/// <summary>
/// Trang ca nhan. Chinh minh: doi anh dai dien, sua ten / gioi thieu / gioi tinh / ngay sinh / SDT, doi mat khau.
/// Nguoi khac: xem ho so (ngay sinh va SDT chi hien voi ban be), nhan tin, goi thoai / video.
/// </summary>
public partial class ProfileWindow : Window
{
    private readonly ChatService _chat;
    private readonly MainViewModel _vm;
    private readonly int _userId;
    private ProfileDto? _profile;

    // ---- bai viet ----
    private readonly ObservableCollection<PostItemVM> _posts = new();
    private long? _oldestPostId;
    private bool _postsLoaded;
    private PreparedImage? _postImage;

    public ProfileWindow(ChatService chat, MainViewModel vm, int userId)
    {
        InitializeComponent();
        _chat = chat;
        _vm = vm;
        _userId = userId;
        PostList.ItemsSource = _posts;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        try
        {
            var res = await _chat.GetProfileAsync(_userId);
            if (!res.Success || res.Profile == null)
            {
                MessageBox.Show(this, res.Message, "Chat System", MessageBoxButton.OK, MessageBoxImage.Warning);
                Close();
                return;
            }
            _profile = res.Profile;
            Render();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Chat System", MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
        }
    }

    // ------------------------------------------------------------------- VE
    private void Render()
    {
        var p = _profile!;
        bool self = p.IsSelf;

        Avatar.DataContext = new UserModel { Id = p.UserId, DisplayName = p.DisplayName, Username = p.Username, IsOnline = p.IsOnline };
        Title = self ? "Trang cá nhân của tôi" : "Trang cá nhân của " + p.DisplayName;
        NameText.Text = p.DisplayName;
        UsernameText.Text = "@" + p.Username;

        AvatarButtons.Visibility = self ? Visibility.Visible : Visibility.Collapsed;
        Composer.Visibility = self ? Visibility.Visible : Visibility.Collapsed;
        if (!_postsLoaded) { _postsLoaded = true; _ = LoadPostsAsync(reset: true); }
        PeerActions.Visibility = !self && p.IsFriend ? Visibility.Visible : Visibility.Collapsed;
        ViewCard.Visibility = self ? Visibility.Collapsed : Visibility.Visible;
        EditPanel.Visibility = self ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.Visibility = self ? Visibility.Visible : Visibility.Collapsed;

        if (self)
        {
            PresenceText.Text = $"Tham gia {p.CreatedAt.ToLocalTime():dd/MM/yyyy} · {p.FriendCount} bạn bè · {p.GroupCount} nhóm";
            NameBox.Text = p.DisplayName;
            BioBox.Text = p.Bio;
            GenderBox.SelectedIndex = Math.Clamp(p.Gender, 0, 3);
            BirthBox.SelectedDate = DateTime.TryParseExact(p.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var b) ? b : null;
            PhoneBox.Text = p.Phone ?? "";
            return;
        }

        PresenceText.Text = p.IsOnline ? "Đang hoạt động" : LastSeen(p.LastSeenAt);

        ViewRows.Children.Clear();
        AddRow("Giới thiệu", string.IsNullOrWhiteSpace(p.Bio) ? "Chưa có giới thiệu" : p.Bio);
        AddRow("Giới tính", Genders.Name(p.Gender));
        if (p.IsFriend)
        {
            AddRow("Ngày sinh", DateTime.TryParseExact(p.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var birth) ? birth.ToString("dd/MM/yyyy") : "Chưa cho biết");
            AddRow("Số điện thoại", string.IsNullOrWhiteSpace(p.Phone) ? "Chưa cho biết" : p.Phone!);
        }
        else AddRow("Ngày sinh, số điện thoại", "Chỉ bạn bè xem được");
        AddRow("Tham gia", p.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy"));
        AddRow("Bạn bè", p.FriendCount + (p.MutualFriends > 0 ? $" ({p.MutualFriends} bạn chung)" : ""));
    }

    private void AddRow(string label, string value)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 9, 0, 9) };
        panel.Children.Add(new TextBlock
        {
            Text = label, FontSize = 12, Foreground = (Brush)FindResource("TextSecondaryBrush")
        });
        panel.Children.Add(new TextBlock
        {
            Text = value, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
            Foreground = (Brush)FindResource("TextPrimaryBrush")
        });
        ViewRows.Children.Add(panel);
    }

    private static string LastSeen(DateTime? utc)
    {
        if (utc == null) return "Không hoạt động";
        var span = DateTime.UtcNow - utc.Value;
        if (span.TotalMinutes < 1) return "Vừa mới hoạt động";
        if (span.TotalMinutes < 60) return $"Hoạt động {(int)span.TotalMinutes} phút trước";
        if (span.TotalHours < 24) return $"Hoạt động {(int)span.TotalHours} giờ trước";
        return $"Hoạt động {(int)span.TotalDays} ngày trước";
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.Foreground = error ? new SolidColorBrush(Color.FromRgb(0xFA, 0x3C, 0x4C))
                                      : (Brush)FindResource("OnlineBrush");
    }

    // ------------------------------------------------------------ ANH DAI DIEN
    private async void ChangeAvatar_Click(object sender, RoutedEventArgs e)
    {
        // Chon anh -> keo / phong to de chon vung -> JPEG 256x256
        byte[]? jpeg = AvatarCropWindow.ChooseAndCrop(this, "Chỉnh ảnh đại diện");
        if (jpeg == null) return;

        try
        {
            var res = await _chat.SetAvatarAsync(jpeg);
            if (!res.Success) { SetStatus(res.Message, true); return; }

            AvatarService.Instance?.Invalidate(_userId);          // cap nhat ngay moi noi dang hien avatar cua minh
            SetStatus("Đã đổi ảnh đại diện.", false);
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    private async void RemoveAvatar_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Xóa ảnh đại diện hiện tại?", "Chat System", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            var res = await _chat.RemoveAvatarAsync();
            if (!res.Success) { SetStatus(res.Message, true); return; }

            AvatarService.Instance?.Invalidate(_userId);
            SetStatus("Đã xóa ảnh đại diện.", false);
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    // ------------------------------------------------------------------- LUU
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0) { SetStatus("Tên hiển thị không được để trống.", true); return; }

        var request = new ProfileUpdateRequest
        {
            DisplayName = name,
            Bio = BioBox.Text.Trim(),
            Gender = Math.Max(0, GenderBox.SelectedIndex),
            BirthDate = BirthBox.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Phone = string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim()
        };

        SaveButton.IsEnabled = false;
        try
        {
            var res = await _chat.UpdateProfileAsync(request);
            if (!res.Success) { SetStatus(res.Message, true); return; }

            _profile = res.Profile ?? _profile;
            _vm.CurrentUser.DisplayName = name;               // ten moi hien ngay tren may nay
            NameText.Text = name;
            SetStatus("Đã lưu thay đổi.", false);
        }
        catch (Exception ex) { SetStatus(ex is TimeoutException ? "Máy chủ không phản hồi, vui lòng thử lại." : ex.Message, true); }
        finally { SaveButton.IsEnabled = true; }
    }

    private void ChangePassword_Click(object sender, RoutedEventArgs e)
        => new ChangePasswordWindow(_chat) { Owner = this }.ShowDialog();

    // ===================================================================== BAI VIET
    /// <summary>Tai 1 trang bai viet (reset = tai tu bai moi nhat; nguoc lai tai tiep bai cu hon).</summary>
    private async System.Threading.Tasks.Task LoadPostsAsync(bool reset)
    {
        try
        {
            if (reset) { _posts.Clear(); _oldestPostId = null; }

            var res = await _chat.GetPostsAsync(_userId, _oldestPostId);
            if (!res.Success) { SetStatus(res.Message, true); return; }

            foreach (var dto in res.Posts)
                _posts.Add(new PostItemVM(dto, _chat, _vm.CurrentUser.Id, OnDeletePost));
            if (res.Posts.Count > 0) _oldestPostId = res.Posts[^1].PostId;

            MoreButton.Visibility = res.HasMore ? Visibility.Visible : Visibility.Collapsed;
            NoPostsText.Visibility = _posts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    private async void MorePosts_Click(object sender, RoutedEventArgs e) => await LoadPostsAsync(reset: false);

    private void AttachPostImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh cho bài viết",
            Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.bmp;*.gif|Tất cả tệp|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        var prepared = ImageTools.PrepareForPost(dialog.FileName);
        if (prepared == null) { SetStatus("Không đọc được ảnh này, hãy chọn ảnh khác.", true); return; }

        _postImage = prepared;
        PostImagePreview.Source = prepared.Preview;
        PostImagePanel.Visibility = Visibility.Visible;
    }

    private void RemovePostImage_Click(object sender, RoutedEventArgs e)
    {
        _postImage = null;
        PostImagePreview.Source = null;
        PostImagePanel.Visibility = Visibility.Collapsed;
    }

    private async void PublishPost_Click(object sender, RoutedEventArgs e)
    {
        string content = PostBox.Text.Trim();
        if (content.Length == 0 && _postImage == null) { SetStatus("Hãy viết gì đó hoặc thêm ảnh trước khi đăng.", true); return; }

        PublishButton.IsEnabled = false;
        try
        {
            int visibility = VisibilityBox.SelectedIndex == 1 ? PostVisibility.Friends : PostVisibility.Public;
            var res = await _chat.CreatePostAsync(content, visibility, _postImage?.Jpeg);
            if (!res.Success || res.Post == null) { SetStatus(res.Message, true); return; }

            _posts.Insert(0, new PostItemVM(res.Post, _chat, _vm.CurrentUser.Id, OnDeletePost));
            NoPostsText.Visibility = Visibility.Collapsed;

            PostBox.Clear();
            RemovePostImage_Click(sender, e);
            SetStatus("Đã đăng bài viết.", false);
        }
        catch (Exception ex) { SetStatus(ex is TimeoutException ? "Máy chủ không phản hồi, vui lòng thử lại." : ex.Message, true); }
        finally { PublishButton.IsEnabled = true; }
    }

    private async void OnDeletePost(PostItemVM post)
    {
        if (MessageBox.Show(this, "Xóa bài viết này? Mọi người sẽ không còn thấy bài viết nữa.", "Chat System",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            var res = await _chat.DeletePostAsync(post.PostId);
            if (!res.Success) { SetStatus(res.Message, true); return; }

            _posts.Remove(post);
            NoPostsText.Visibility = _posts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    // ------------------------------------------------------- HANH DONG VOI BAN
    private void Message_Click(object sender, RoutedEventArgs e)
    {
        var friend = _vm.Friends.FirstOrDefault(f => f.Id == _userId);
        if (friend != null) _vm.SelectedConversation = friend;
        Close();
    }

    private void VoiceCall_Click(object sender, RoutedEventArgs e) => StartCall(video: false);
    private void VideoCall_Click(object sender, RoutedEventArgs e) => StartCall(video: true);

    private void StartCall(bool video)
    {
        var friend = _vm.Friends.FirstOrDefault(f => f.Id == _userId);
        Close();
        if (friend != null) _vm.StartCallWith(friend, video);
    }
}
