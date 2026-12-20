using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ChatSystem.Client.Models;
using Microsoft.Win32;
using ChatSystem.Client.Services;
using ChatSystem.Client.ViewModels;
using ChatSystem.Client.Views;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client;

public partial class MainWindow : Window
{
    private readonly ChatService _chat;

    // ---- Cuoc goi hien tai (toi da 1) ----
    private CallVM? _call;
    private CallWindow? _callWindow;
    private IncomingCallWindow? _incomingWindow;
    private readonly MainViewModel _vm;
    private bool _sessionEnded;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(AuthResponse? account)
    {
        InitializeComponent();

        _chat = new ChatService(App.Client);
        _vm = new MainViewModel(account, _chat);
        DataContext = _vm;

        _vm.ScrollToEndRequested += ScrollMessagesToEnd;
        _vm.ScrollToMessageRequested += ScrollToMessage;
        _vm.OpenFriendsRequested += OnOpenFriends;
        _vm.SessionEnded += OnSessionEnded;
        _vm.EditNicknameRequested += OnEditNickname;
        _vm.InsertTextRequested += OnInsertText;
        _vm.CreateGroupRequested += OnCreateGroup;
        _vm.GroupInfoRequested += OnGroupInfo;
        _vm.ForwardRequested += OnForwardRequested;
        _vm.CallRequested += OnCallRequested;
        _vm.ProfileRequested += OnProfileRequested;
        AvatarService.Initialize(_chat);
        _chat.CallSignalReceived += OnCallSignal;
        _chat.ConnectionLost += _ => _call?.OnConnectionLost();
        _vm.NoticeRaised += msg => MessageBox.Show(this, msg, "Chat System", MessageBoxButton.OK, MessageBoxImage.Information);
        _vm.ErrorOccurred += OnError;
        _vm.Confirm = text => MessageBox.Show(this, text, "Chat System",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        _chat.BroadcastReceived += OnBroadcast;

        // Keo tha tep / anh tu Explorer vao cua so de gui
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) _ = _vm.SendFilesAsync(files);
        };

        Loaded += async (_, _) => await _vm.InitializeAsync();
        Closing += (_, _) => { if (_call is { IsEnded: false }) _ = _call.HangUpAsync(); };   // dong app = cup may
        Closed += (_, _) => { _vm.Dispose(); AvatarService.Shutdown(); _chat.Dispose(); };

        if (account != null) Title = $"Chat System - {account.DisplayName}";
    }

    /// <summary>Cuon khung tin nhan xuong tin cuoi (sau khi layout xong).</summary>
    private void ScrollMessagesToEnd()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            int count = MessageList.Items.Count;
            if (count > 0) MessageList.ScrollIntoView(MessageList.Items[count - 1]);
        }), DispatcherPriority.Loaded);
    }

    private void ScrollToMessage(MessageModel message)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            MessageList.ScrollIntoView(message);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (MessageList.ItemContainerGenerator.ContainerFromItem(message) is ListBoxItem item)
                    item.BringIntoView();
            }), DispatcherPriority.ContextIdle);
        }), DispatcherPriority.Loaded);
    }

    /// <summary>Mo cua so Ket ban; dong lai thi nap lai danh ba.</summary>
    private async void OnOpenFriends()
    {
        var notices = _vm.TakeAcceptedNames();   // mo cua so = da xem thong bao "da chap nhan"
        var window = new FriendsWindow(_chat, notices) { Owner = this };
        window.ShowDialog();
        _vm.TakeAcceptedNames();                 // thong bao den luc cua so dang mo cung da duoc xem
        await _vm.RefreshFriendsAsync();
    }

    /// <summary>Bi kick hoac mat ket noi: bao nguoi dung roi quay lai man hinh dang nhap.</summary>
    private void OnSessionEnded(string message)
    {
        if (_sessionEnded) return;
        _sessionEnded = true;

        App.Client.Disconnect();
        MessageBox.Show(this, message, "Chat System", MessageBoxButton.OK, MessageBoxImage.Information);

        new LoginView().Show();
        Close();
    }

    /// <summary>Thong bao toan he thong tu Admin: hien thanh cua so pop-up.</summary>
    private void OnBroadcast(string message)
    {
        var notice = new SystemNoticeWindow(message) { Owner = this };
        notice.Show();
    }

    // ============================================================ TRANG CA NHAN
    private void OnProfileRequested(int userId)
        => new ProfileWindow(_chat, _vm, userId) { Owner = this }.ShowDialog();

    /// <summary>Bam avatar cua minh (goc tren trai): trang ca nhan cua minh.</summary>
    private void OwnAvatar_Click(object sender, MouseButtonEventArgs e) => _vm.RequestProfile(_vm.CurrentUser.Id);

    /// <summary>Bam avatar tren tieu de doan chat: ho so nguoi do (nhom thi mo thong tin nhom).</summary>
    private void HeaderAvatar_Click(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedConversation is not { } conversation) return;
        if (conversation.IsGroup) _vm.EditNicknameCommand.Execute(conversation);   // nhom: thong tin nhom
        else _vm.RequestProfile(conversation.Id);
    }

    private void ProfileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is UserModel { IsGroup: false } user) _vm.RequestProfile(user.Id);
    }

    // ============================================================== CUOC GOI
    /// <summary>Bam nut goi thoai / goi video: mo cua so cuoc goi va gui loi moi.</summary>
    private void OnCallRequested(UserModel peer, bool video)
    {
        if (_call != null)
        {
            MessageBox.Show(this, "Bạn đang trong một cuộc gọi khác.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var call = new CallVM(_chat, peer, video, isCaller: true, resolveUser: ResolveCallUser);
        BeginCall(call);
        ShowCallWindow(call);
        _ = call.StartAsync();
    }

    /// <summary>Tin bao hieu tu Server: loi moi moi, hoac cap nhat cua cuoc goi dang co.</summary>
    private void OnCallSignal(CallSignalDto sig)
    {
        if (sig.Action == CallActions.Invite)
        {
            if (_call != null)                                   // dang ban: tu choi ngay, may kia nghe "ban"
            {
                _ = _chat.SendCallResponseAsync(new CallSignalDto { Action = CallActions.Busy, CallId = sig.CallId });
                return;
            }

            // Cuoc goi nhom: "peer" la nhom; cuoc goi 1-1: la nguoi goi
            UserModel peer = sig.GroupId > 0
                ? _vm.Conversations.FirstOrDefault(c => c.IsGroup && c.GroupId == sig.GroupId)
                    ?? new UserModel { Id = -sig.GroupId, IsGroup = true, DisplayName = sig.GroupName }
                : _vm.Friends.FirstOrDefault(f => f.Id == sig.PeerUserId)
                    ?? new UserModel { Id = sig.PeerUserId, DisplayName = sig.PeerName };
            var call = new CallVM(_chat, peer, sig.Video, isCaller: false, callId: sig.CallId,
                starterName: sig.PeerName, resolveUser: ResolveCallUser);
            BeginCall(call);

            var incoming = new IncomingCallWindow(call);
            _incomingWindow = incoming;
            incoming.AcceptRequested += async () =>
            {
                ShowCallWindow(call);
                await call.AcceptAsync();
            };
            incoming.Closed += (_, _) => { if (ReferenceEquals(_incomingWindow, incoming)) _incomingWindow = null; };
            incoming.Show();
            incoming.Activate();
            return;
        }

        _call?.OnSignal(sig);
    }

    /// <summary>Tim nguoi trong danh ba (de hien ten / biet danh / avatar); nguoi la thi tao tam tu ten Server gui.</summary>
    private UserModel ResolveCallUser(int userId, string name)
        => _vm.Friends.FirstOrDefault(f => f.Id == userId) ?? new UserModel { Id = userId, DisplayName = name };

    private void BeginCall(CallVM call)
    {
        _call = call;
        call.Ended += _ => OnCallEnded(call);
    }

    private void ShowCallWindow(CallVM call)
    {
        var window = new CallWindow(call);
        _callWindow = window;
        window.Closed += (_, _) => { if (ReferenceEquals(_callWindow, window)) _callWindow = null; };
        window.Show();
        window.Activate();
    }

    /// <summary>Cuoc goi ket thuc: cua so goi den (neu con) dong sau ~1,5 giay; giai phong may / camera.</summary>
    private async void OnCallEnded(CallVM call)
    {
        if (ReferenceEquals(_call, call)) _call = null;

        await Task.Delay(1600);
        _incomingWindow?.Close();
        call.Dispose();
    }

    /// <summary>Mo hop thoai dat biet danh, luu xong thi cap nhat danh sach chat + tieu de.</summary>
    private async void OnEditNickname(UserModel user)
    {
        string realName = string.IsNullOrEmpty(user.OriginalName) ? user.DisplayName : user.OriginalName;
        var dialog = new NicknameWindow(realName, user.Nickname) { Owner = this };
        if (dialog.ShowDialog() == true)
            await _vm.SetNicknameAsync(user, dialog.Nickname);
    }

    private void PickImages_Click(object sender, RoutedEventArgs e)
        => PickAndSend("Chọn ảnh để gửi", "Ảnh|*.jpg;*.jpeg;*.png;*.gif;*.bmp|Tất cả tệp|*.*");

    private void PickFiles_Click(object sender, RoutedEventArgs e)
        => PickAndSend("Chọn tệp để gửi", "Tất cả tệp|*.*");

    private void PickAndSend(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) _ = _vm.SendFilesAsync(dialog.FileNames);
    }

    /// <summary>Menu chuot phai tren muc doan chat: "Dat biet danh...".</summary>
    private void NicknameMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is UserModel { IsGroup: false } user)
            _vm.EditNicknameCommand.Execute(user);
    }

    /// <summary>Nut "Tao nhom chat": chon ban + dat ten, tao xong mo luon nhom.</summary>
    private async void OnCreateGroup()
    {
        var friends = _vm.Friends.ToList();
        if (friends.Count == 0)
        {
            MessageBox.Show(this, "Bạn cần có bạn bè để tạo nhóm. Hãy kết bạn trước.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new GroupPickerWindow("Tạo nhóm chat", "Tạo nhóm", friends, askName: true) { Owner = this };
        if (dialog.ShowDialog() == true)
            await _vm.CreateGroupAsync(dialog.GroupName, dialog.SelectedIds);
    }

    private void OnGroupInfo(UserModel group)
        => new GroupInfoWindow(group, _vm) { Owner = this }.ShowDialog();

    private void SearchMessages_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedConversation is { } peer)
            new MessageSearchWindow(_vm, peer) { Owner = this }.ShowDialog();
    }

    private async void OnForwardRequested(MessageModel message)
    {
        if (_vm.Conversations.Count == 0) return;
        var picker = new GroupPickerWindow("Chuyển tiếp tin nhắn", "Chuyển tiếp",
            _vm.Conversations, askName: false) { Owner = this };
        if (picker.ShowDialog() == true)
            await _vm.ForwardMessageAsync(message, picker.SelectedIds);
    }

    /// <summary>Chen emoji tai vi tri con tro trong o nhap tin (bang chon van mo de chen tiep).</summary>
    private void OnInsertText(string text)
    {
        int pos = Math.Min(InputBox.CaretIndex, InputBox.Text.Length);
        InputBox.Text = InputBox.Text.Insert(pos, text);   // Binding PropertyChanged cap nhat InputText
        InputBox.CaretIndex = pos + text.Length;
        InputBox.Focus();
    }

    private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_vm.IsPickerOpen) return;

        Point point = e.GetPosition(StickerEmojiPanel);
        if (point.X >= 0 && point.Y >= 0
            && point.X <= StickerEmojiPanel.ActualWidth && point.Y <= StickerEmojiPanel.ActualHeight)
            return;

        point = e.GetPosition(PickerButton);
        if (point.X >= 0 && point.Y >= 0
            && point.X <= PickerButton.ActualWidth && point.Y <= PickerButton.ActualHeight)
            return;

        _vm.IsPickerOpen = false;
    }

    private void MainWindow_Deactivated(object? sender, EventArgs e)
    {
        _vm.IsPickerOpen = false;
    }

    private void OnError(string message)
        => MessageBox.Show(this, message, "Chat System", MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>Con lan chuot cuon thanh Online theo chieu ngang.</summary>
    private void OnlineScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var sv = (ScrollViewer)sender;
        sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta);
        e.Handled = true;
    }
}
