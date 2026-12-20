using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ChatSystem.Client.Models;
using ChatSystem.Client.Services;
using ChatSystem.Shared.Dtos;
using Newtonsoft.Json;

namespace ChatSystem.Client.ViewModels;

/// <summary>ViewModel man hinh chinh. Du lieu that: danh ba, lich su, tin den deu tu Server.</summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly ChatService _chat;
    private readonly List<ChatMessageDto> _queuedWhileLoading = new();
    private readonly List<string> _acceptedNames = new();   // nguoi vua chap nhan loi moi, chua xem

    private UserModel? _selectedConversation;
    private TabItemModel? _selectedTab;
    private string _inputText = "";
    private string _searchText = "";
    private int _pendingRequestCount;
    private int _loadSeq;
    private bool _loading;
    private Task _messageLoadTask = Task.CompletedTask;
    private long _tempCounter;
    private DateTime _lastTypingSentUtc = DateTime.MinValue;
    private bool _typingActive;
    private bool _isPickerOpen;
    private bool _isEmojiTab = true;
    private MessageModel? _replyingTo;
    private readonly DispatcherTimer _voiceRecordingTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly VoiceMessagePlaybackService _voicePlayback = new();
    private VoiceMessageRecorder? _voiceRecorder;
    private UserModel? _voiceRecordingPeer;
    private string? _voiceRecordingPath;
    private DateTime _voiceRecordingStartedAt;
    private MessageModel? _playingVoiceMessage;
    private long _playingVoiceToken;
    private bool _isVoiceRecording;
    private string _voiceRecordingStatus = "";
    private bool _disposed;

    private const int MaxVoiceRecordingSeconds = 60;

    public MainViewModel(AuthResponse? account, ChatService chat)
    {
        _chat = chat;

        CurrentUser = new UserModel
        {
            Id = account?.UserId ?? 0,
            Username = account?.Username ?? "",
            DisplayName = string.IsNullOrWhiteSpace(account?.DisplayName) ? "Tôi" : account!.DisplayName,
            IsOnline = true
        };

        Tabs = new ObservableCollection<TabItemModel>
        {
            new() { Key = "chats",       Title = "Đoạn chat",    Glyph = "\uE8F2" },
            new() { Key = "people",      Title = "Mọi người",    Glyph = "\uE716" },
            new() { Key = "marketplace", Title = "Marketplace",  Glyph = "\uE719" },
            new() { Key = "archive",     Title = "Kho lưu trữ",  Glyph = "\uE8B7" },
        };
        _selectedTab = Tabs[0];

        ConversationsView = new CollectionViewSource { Source = Conversations }.View;
        ConversationsView.SortDescriptions.Add(
            new SortDescription(nameof(UserModel.LastMessageTime), ListSortDirection.Descending));
        ConversationsView.Filter = FilterConversation;

        OnlineUsersView = new CollectionViewSource { Source = Conversations }.View;
        OnlineUsersView.Filter = o => o is UserModel u && u.IsOnline;

        Conversations.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNoConversations));

        SendCommand = new RelayCommand(_ => _ = SendAsync(allowLike: true));
        SendTextCommand = new RelayCommand(_ => _ = SendAsync(allowLike: false));
        CancelReplyCommand = new RelayCommand(_ => ReplyingTo = null);
        OpenConversationCommand = new RelayCommand(p =>
        {
            if (p is UserModel u) SelectedConversation = u;
        });
        EditNicknameCommand = new RelayCommand(p =>
        {
            var u = p as UserModel ?? SelectedConversation;
            if (u == null) return;
            if (u.IsGroup) GroupInfoRequested?.Invoke(u);          // nhom: mo thong tin nhom
            else EditNicknameRequested?.Invoke(u);
        });
        TogglePickerCommand = new RelayCommand(_ => IsPickerOpen = !IsPickerOpen);
        ShowEmojiTabCommand = new RelayCommand(_ => IsEmojiTab = true);
        ShowStickerTabCommand = new RelayCommand(_ => IsEmojiTab = false);
        InsertEmojiCommand = new RelayCommand(p =>
        {
            if (p is string s && s.Length > 0) InsertTextRequested?.Invoke(s);
        });
        SendStickerCommand = new RelayCommand(p =>
        {
            if (p is string code && code.Length > 0) _ = SendStickerAsync(code);
        });
        ToggleVoiceRecordingCommand = new RelayCommand(_ => ToggleVoiceRecording());
        CancelVoiceRecordingCommand = new RelayCommand(_ => _ = StopVoiceRecordingAsync(send: false));
        _voiceRecordingTimer.Tick += OnVoiceRecordingTimerTick;
        _voicePlayback.PlaybackStopped += OnVoicePlaybackStopped;

        CreateGroupCommand = new RelayCommand(_ => CreateGroupRequested?.Invoke());
        VoiceCallCommand = new RelayCommand(_ => RequestCall(video: false));
        VideoCallCommand = new RelayCommand(_ => RequestCall(video: true));
        _chat.GroupMessageReceived += OnGroupMessageReceived;
        _chat.GroupNotified += OnGroupNotified;
        _chat.GroupTyping += OnGroupTyping;
        _chat.ProfileChanged += OnProfileChanged;
        OpenMyProfileCommand = new RelayCommand(_ => ProfileRequested?.Invoke(CurrentUser.Id));
        _chat.MessageReceived += OnMessageReceived;
        _chat.MessageRecalled += OnMessageRecalled;
        _chat.ReactionChanged += OnReactionChanged;
        _chat.StatusChanged += OnStatusChanged;
        _chat.PresenceChanged += OnPresenceChanged;
        _chat.FriendNotified += OnFriendNotified;
        _chat.TypingReceived += OnTypingReceived;
        _chat.ForcedLogout += reason => SessionEnded?.Invoke(reason);
        _chat.ConnectionLost += _ => SessionEnded?.Invoke("Mất kết nối tới máy chủ. Vui lòng đăng nhập lại.");
    }

    // ------------------------------------------------------------- DU LIEU
    public UserModel CurrentUser { get; }
    public ObservableCollection<TabItemModel> Tabs { get; }
    public ObservableCollection<UserModel> Conversations { get; } = new();
    public ObservableCollection<MessageModel> Messages { get; } = new();

    public ICollectionView ConversationsView { get; }
    public ICollectionView OnlineUsersView { get; }

    public bool HasNoConversations => Conversations.Count == 0;

    public MessageModel? ReplyingTo
    {
        get => _replyingTo;
        private set
        {
            if (!SetProperty(ref _replyingTo, value)) return;
            OnPropertyChanged(nameof(HasReplyingTo));
        }
    }

    public bool HasReplyingTo => ReplyingTo != null;

    public int PendingRequestCount
    {
        get => _pendingRequestCount;
        private set
        {
            if (!SetProperty(ref _pendingRequestCount, value)) return;
            OnPropertyChanged(nameof(HasPendingRequests));
            UpdateFriendsBadge();
        }
    }

    public bool HasPendingRequests => PendingRequestCount > 0;

    public TabItemModel? SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (value?.Key == "people")
            {
                Application.Current?.Dispatcher.InvokeAsync(() =>
                {
                    OpenFriendsRequested?.Invoke();
                    OnPropertyChanged(nameof(SelectedTab));
                });
                return;
            }
            SetProperty(ref _selectedTab, value);
        }
    }

    public UserModel? SelectedConversation
    {
        get => _selectedConversation;
        set
        {
            if (IsVoiceRecording && !ReferenceEquals(value, _voiceRecordingPeer))
            {
                ErrorOccurred?.Invoke("Hãy dừng hoặc hủy ghi âm trước khi chuyển cuộc trò chuyện.");
                OnPropertyChanged(nameof(SelectedConversation));
                return;
            }
            if (!SetProperty(ref _selectedConversation, value)) return;
            _typingActive = false;
            IsPickerOpen = false;
            _messageLoadTask = LoadMessagesAsync(value);
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value)) return;
            ConversationsView.Refresh();
        }
    }

    public string InputText
    {
        get => _inputText;
        set
        {
            if (!SetProperty(ref _inputText, value)) return;
            NotifyTyping(value.Length > 0);
        }
    }

    public ICommand SendCommand { get; }
    public ICommand SendTextCommand { get; }
    public ICommand TogglePickerCommand { get; }
    public ICommand CancelReplyCommand { get; }
    public ICommand OpenConversationCommand { get; }
    public ICommand EditNicknameCommand { get; }
    public ICommand CreateGroupCommand { get; }
    public ICommand OpenMyProfileCommand { get; }

    /// <summary>Mo trang ca nhan cua 1 nguoi (UserId).</summary>
    public event Action<int>? ProfileRequested;

    public void RequestProfile(int userId)
    {
        if (userId > 0) ProfileRequested?.Invoke(userId);
    }

    /// <summary>Goi nguoi nay (dung tu trang ca nhan cua ho).</summary>
    public void StartCallWith(UserModel peer, bool video) => CallRequested?.Invoke(peer, video);

    /// <summary>Ban be vua doi ten / anh: cap nhat danh sach chat (giu biet danh neu minh da dat).</summary>
    private void OnProfileChanged(ProfileChangedDto d)
    {
        AvatarService.Instance?.Invalidate(d.UserId);

        var u = Conversations.FirstOrDefault(x => !x.IsGroup && x.Id == d.UserId);
        if (u == null) return;

        u.OriginalName = d.DisplayName;
        if (!u.HasNickname) u.DisplayName = d.DisplayName;
        ConversationsView.Refresh();
    }
    public ICommand VoiceCallCommand { get; }
    public ICommand VideoCallCommand { get; }

    public bool IsVoiceRecording
    {
        get => _isVoiceRecording;
        private set
        {
            if (!SetProperty(ref _isVoiceRecording, value)) return;
            OnPropertyChanged(nameof(VoiceRecordingButtonGlyph));
            OnPropertyChanged(nameof(VoiceRecordingTooltip));
        }
    }

    public string VoiceRecordingStatus
    {
        get => _voiceRecordingStatus;
        private set => SetProperty(ref _voiceRecordingStatus, value);
    }

    public string VoiceRecordingButtonGlyph => IsVoiceRecording ? "\uE71A" : "\uE720";
    public string VoiceRecordingTooltip => IsVoiceRecording
        ? "Dừng và gửi tin nhắn thoại"
        : "Bắt đầu ghi âm tin nhắn thoại";

    /// <summary>Nguoi dung bam nut goi thoai / goi video tren tieu de doan chat.</summary>
    public event Action<UserModel, bool>? CallRequested;

    private void RequestCall(bool video)
    {
        var peer = SelectedConversation;
        if (peer == null) return;
        CallRequested?.Invoke(peer, video);
    }

    private void ToggleVoiceRecording()
    {
        if (IsVoiceRecording)
        {
            _voiceRecordingTimer.Stop();
            _ = StopVoiceRecordingAsync(send: true);
            return;
        }

        StartVoiceRecording();
    }

    private void StartVoiceRecording()
    {
        if (_disposed) return;
        var peer = SelectedConversation;
        if (peer == null)
        {
            ErrorOccurred?.Invoke("Hãy chọn một cuộc trò chuyện trước khi ghi âm.");
            return;
        }

        string? path = null;
        var recorder = new VoiceMessageRecorder();
        try
        {
            string directory = Path.Combine(Path.GetTempPath(), "ChatSystem", "VoiceMessages");
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".wav");
            recorder.Start(path, TimeSpan.FromSeconds(MaxVoiceRecordingSeconds));

            _voiceRecorder = recorder;
            _voiceRecordingPath = path;
            _voiceRecordingPeer = peer;
            _voiceRecordingStartedAt = DateTime.UtcNow;
            IsVoiceRecording = true;
            VoiceRecordingStatus = "00:00 / 01:00";
            _voiceRecordingTimer.Start();
        }
        catch (Exception ex)
        {
            recorder.Dispose();
            DeleteTemporaryVoiceFile(path);
            ErrorOccurred?.Invoke("Không thể bắt đầu ghi âm: " + Describe(ex));
        }
    }

    private async Task StopVoiceRecordingAsync(bool send)
    {
        var recorder = _voiceRecorder;
        if (recorder == null) return;

        _voiceRecordingTimer.Stop();
        string? path = _voiceRecordingPath;
        var peer = _voiceRecordingPeer;
        _voiceRecorder = null;
        _voiceRecordingPath = null;
        _voiceRecordingPeer = null;
        IsVoiceRecording = false;

        try
        {
            if (send && recorder.RecordedBytes == 0)
                await recorder.WaitForFirstDataAsync(TimeSpan.FromSeconds(1));
            await recorder.StopAsync();
            if (_disposed)
            {
                DeleteTemporaryVoiceFile(path, reportError: false);
                return;
            }
            if (!send)
            {
                DeleteTemporaryVoiceFile(path);
                return;
            }

            if (path == null || recorder.RecordedBytes == 0)
                throw new IOException("Không nhận được dữ liệu âm thanh. Hãy kiểm tra micro mặc định và quyền truy cập micro của ứng dụng trong Windows.");

            var info = new FileInfo(path);
            if (peer == null) throw new InvalidOperationException("Không tìm thấy cuộc trò chuyện để gửi.");
            await SendFileAsync(peer, path, info, isVoiceMessage: true);
        }
        catch (Exception ex)
        {
            DeleteTemporaryVoiceFile(path);
            ErrorOccurred?.Invoke("Không thể gửi tin nhắn thoại: " + Describe(ex));
        }
        finally
        {
            recorder.Dispose();
        }
    }

    private void OnVoiceRecordingTimerTick(object? sender, EventArgs e)
    {
        var elapsed = DateTime.UtcNow - _voiceRecordingStartedAt;
        int seconds = Math.Min(MaxVoiceRecordingSeconds, (int)elapsed.TotalSeconds);
        VoiceRecordingStatus = $"{seconds / 60:00}:{seconds % 60:00} / 01:00";
        if (elapsed.TotalSeconds < MaxVoiceRecordingSeconds) return;

        _voiceRecordingTimer.Stop();
        _ = StopVoiceRecordingAsync(send: true);
    }

    private async Task PlayVoiceMessageAsync(MessageModel message)
    {
        if (!message.IsVoiceMessage || message.IsRecalled || message.IsTransferring) return;

        if (ReferenceEquals(_playingVoiceMessage, message) && message.IsVoicePlaying)
        {
            try
            {
                _voicePlayback.Stop();
                message.IsVoicePlaying = false;
                _playingVoiceMessage = null;
                _playingVoiceToken = 0;
            }
            catch (Exception ex)
            {
                message.IsVoicePlaying = false;
                _playingVoiceMessage = null;
                _playingVoiceToken = 0;
                ErrorOccurred?.Invoke("Không thể dừng phát tin nhắn thoại: " + Describe(ex));
            }
            return;
        }

        if (_playingVoiceMessage != null) _playingVoiceMessage.IsVoicePlaying = false;
        _playingVoiceMessage = null;
        _playingVoiceToken = 0;

        try
        {
            _voicePlayback.Stop();
            if (!message.HasLocalFile)
            {
                var attachment = message.Attachment;
                if (message.Id <= 0 || attachment == null) return;

                string directory = Path.Combine(Path.GetTempPath(), "ChatSystem", "VoiceCache");
                Directory.CreateDirectory(directory);
                string destination = Path.Combine(directory,
                    attachment.FileId + Path.GetExtension(attachment.Name));
                if (!File.Exists(destination))
                {
                    message.BeginTransfer(attachment.Size);
                    try
                    {
                        await _chat.Files.DownloadAsync(attachment.FileId, thumbnail: false, destination,
                            new Progress<long>(message.ReportProgress));
                    }
                    finally
                    {
                        message.EndTransfer();
                    }
                }
                message.LocalPath = destination;
            }

            long token = _voicePlayback.Play(message.LocalPath!);
            _playingVoiceMessage = message;
            _playingVoiceToken = token;
            message.IsVoicePlaying = true;
        }
        catch (Exception ex)
        {
            message.IsVoicePlaying = false;
            ErrorOccurred?.Invoke("Không phát được tin nhắn thoại: " + Describe(ex));
        }
    }

    private void OnVoicePlaybackStopped(long token)
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_playingVoiceToken != token) return;
            if (_playingVoiceMessage != null) _playingVoiceMessage.IsVoicePlaying = false;
            _playingVoiceMessage = null;
            _playingVoiceToken = 0;
        }), DispatcherPriority.DataBind);
    }

    public void Dispose()
    {
        _disposed = true;
        _voiceRecordingTimer.Stop();
        if (_voiceRecorder != null)
        {
            _voiceRecorder.Dispose();
            _voiceRecorder = null;
            DeleteTemporaryVoiceFile(_voiceRecordingPath, reportError: false);
            _voiceRecordingPath = null;
            _voiceRecordingPeer = null;
            IsVoiceRecording = false;
        }
        _voicePlayback.Dispose();
    }

    private void DeleteTemporaryVoiceFile(string? path, bool reportError = true)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (reportError)
                ErrorOccurred?.Invoke("Không thể xóa tệp ghi âm tạm: " + Describe(ex));
        }
    }
    public ICommand ShowEmojiTabCommand { get; }
    public ICommand ShowStickerTabCommand { get; }
    public ICommand InsertEmojiCommand { get; }
    public ICommand SendStickerCommand { get; }
    public ICommand ToggleVoiceRecordingCommand { get; }
    public ICommand CancelVoiceRecordingCommand { get; }
    public event Action? ScrollToEndRequested;
    public event Action<MessageModel>? ScrollToMessageRequested;
    public event Action? OpenFriendsRequested;

    /// <summary>View mo hop thoai chon ban + dat ten nhom.</summary>
    public event Action? CreateGroupRequested;

    /// <summary>View mo thong tin nhom (thanh vien, them thanh vien, roi nhom).</summary>
    public event Action<UserModel>? GroupInfoRequested;

    /// <summary>Danh sach ban be (khong gom nhom) de chon khi tao nhom / them thanh vien.</summary>
    public IEnumerable<UserModel> Friends => Conversations.Where(c => !c.IsGroup);

    /// <summary>View mo hop thoai dat biet danh cho nguoi nay.</summary>
    public event Action<UserModel>? EditNicknameRequested;

    /// <summary>View chen emoji vao o nhap tin tai vi tri con tro.</summary>
    public event Action<string>? InsertTextRequested;

    /// <summary>Thong bao nhe (khong phai loi): vai tro doi, yeu cau cho duyet...</summary>
    public event Action<string>? NoticeRaised;
    public event Action<MessageModel>? ForwardRequested;

    /// <summary>Loi can bao nguoi dung (thu hoi / xoa / reaction / biet danh that bai).</summary>
    public event Action<string>? ErrorOccurred;

    /// <summary>View gan ham hoi xac nhan (Yes/No) cho cac thao tac khong hoan tac duoc.</summary>
    public Func<string, bool>? Confirm { get; set; }

    // ------------------------------------------------- BANG EMOJI / STICKER
    public IReadOnlyList<string> Emojis => EmojiCatalog.All;
    public IReadOnlyList<StickerInfo> Stickers => StickerCatalog.All;

    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        set => SetProperty(ref _isPickerOpen, value);
    }

    public bool IsEmojiTab
    {
        get => _isEmojiTab;
        private set
        {
            if (!SetProperty(ref _isEmojiTab, value)) return;
            OnPropertyChanged(nameof(IsStickerTab));
        }
    }

    public bool IsStickerTab => !_isEmojiTab;

    /// <summary>Phien ket thuc (bi kick / mat ket noi): View se quay lai man hinh dang nhap.</summary>
    public event Action<string>? SessionEnded;

    // ------------------------------------------------------------ KHOI TAO
    public async Task InitializeAsync()
    {
        await RefreshFriendsAsync();
        await RefreshGroupsAsync();
    }

    /// <summary>Nap lai danh ba + loi moi tu Server (giu nguyen doan chat dang mo).</summary>
    public async Task RefreshFriendsAsync()
    {
        try
        {
            var res = await _chat.GetFriendsAsync();
            if (!res.Success) return;

            PendingRequestCount = res.PendingRequests.Count;

            var keep = new HashSet<int>();
            foreach (var f in res.Friends)
            {
                keep.Add(f.UserId);
                var u = Conversations.FirstOrDefault(x => x.Id == f.UserId);
                if (u == null)
                {
                    u = new UserModel { Id = f.UserId };
                    ApplyFriend(u, f);
                    AddConversation(u);
                }
                else ApplyFriend(u, f);
            }

            foreach (var gone in Conversations.Where(c => !c.IsGroup && !keep.Contains(c.Id)).ToList())
            {
                if (ReferenceEquals(gone, SelectedConversation)) SelectedConversation = null;
                Conversations.Remove(gone);
            }

            ConversationsView.Refresh();
            OnlineUsersView.Refresh();
            UpdateChatsBadge();
        }
        catch
        {
            // Mat ket noi: su kien ConnectionLost se xu ly
        }
    }

    private void ApplyFriend(UserModel u, FriendDto f)
    {
        u.Username = f.Username;
        u.OriginalName = f.DisplayName;
        u.Nickname = string.IsNullOrWhiteSpace(f.Nickname) ? null : f.Nickname;
        u.DisplayName = u.Nickname ?? f.DisplayName;
        u.IsOnline = f.IsOnline;
        u.LastMessage = f.LastMessage == null ? "" : (f.LastMessageFromMe ? "Bạn: " : "") + f.LastMessage;
        u.LastMessageTime = f.LastMessageTime?.ToLocalTime();
        u.UnreadCount = ReferenceEquals(u, SelectedConversation) ? 0 : f.UnreadCount;
    }

    private void AddConversation(UserModel u)
    {
        u.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(UserModel.IsOnline)) OnlineUsersView.Refresh();
            else if (e.PropertyName == nameof(UserModel.HasUnread)) UpdateChatsBadge();
        };
        Conversations.Add(u);
    }

    // ------------------------------------------------------------------ NHOM
    private readonly Dictionary<int, UserModel> _groupSenders = new();

    /// <summary>Nguoi gui trong nhom (co the khong phai ban be): giu 1 doi tuong moi nguoi de gom cum tin dung.</summary>
    private UserModel GroupSender(ChatMessageDto dto)
    {
        string name = string.IsNullOrWhiteSpace(dto.SenderName) ? "Thành viên" : dto.SenderName;
        if (!_groupSenders.TryGetValue(dto.FromUserId, out var u))
        {
            u = new UserModel { Id = dto.FromUserId, DisplayName = name };
            _groupSenders[dto.FromUserId] = u;
        }
        else if (u.DisplayName != name) u.DisplayName = name;
        return u;
    }

    private UserModel? FindGroup(int groupId) => Conversations.FirstOrDefault(c => c.IsGroup && c.GroupId == groupId);

    private void ApplyGroup(UserModel u, GroupDto g, bool keepLast = false)
    {
        bool roleChanged = u.MyRole != g.MyRole;

        u.OriginalName = g.Name;
        u.DisplayName = g.Name;
        u.OwnerId = g.OwnerId;
        u.MemberCount = g.MemberCount;
        u.MyRole = g.MyRole;
        u.RequireApproval = g.RequireApproval;
        u.PendingCount = g.PendingCount;
        u.UnreadCount = ReferenceEquals(u, SelectedConversation) ? 0 : g.UnreadCount;   // luu trong DB

        // Doi vai tro: quan tri vien moi duoc thu hoi tin cua nguoi khac ngay trong khung dang mo
        if (roleChanged && ReferenceEquals(u, SelectedConversation))
            foreach (var m in Messages.Where(x => x.IsGroupMessage)) m.CanRecallOthers = u.IsGroupAdmin;

        if (keepLast) return;

        if (g.LastRecalled)
            u.LastMessage = MessageModel.RecalledText;
        else if (g.LastMessage != null)
        {
            string who = g.LastSenderId == CurrentUser.Id ? "Bạn" : g.LastSenderName;
            u.LastMessage = g.LastMessageType == ChatMessageTypes.CallLog
                ? Preview(g.LastMessageType, g.LastMessage, g.LastSenderId == CurrentUser.Id)
                : $"{who}: {Preview(g.LastMessageType, g.LastMessage)}";
        }
        u.LastMessageTime = g.LastMessageTime?.ToLocalTime() ?? u.LastMessageTime ?? DateTime.Now;
    }

    private UserModel AddGroupConversation(GroupDto g)
    {
        var u = new UserModel { Id = -g.GroupId, IsGroup = true };
        ApplyGroup(u, g);
        AddConversation(u);
        return u;
    }

    /// <summary>Nap lai cac nhom cua minh (them nhom moi, bo nhom da roi / bi giai tan).</summary>
    public async Task RefreshGroupsAsync()
    {
        try
        {
            var res = await _chat.GetGroupsAsync();
            if (!res.Success) return;

            var keep = new HashSet<int>();
            foreach (var g in res.Groups)
            {
                keep.Add(g.GroupId);
                var u = FindGroup(g.GroupId);
                if (u == null) AddGroupConversation(g);
                else ApplyGroup(u, g);
            }

            foreach (var gone in Conversations.Where(c => c.IsGroup && !keep.Contains(c.GroupId)).ToList())
            {
                if (ReferenceEquals(gone, SelectedConversation)) SelectedConversation = null;
                Conversations.Remove(gone);
            }

            ConversationsView.Refresh();
            UpdateChatsBadge();
        }
        catch
        {
            // mat ket noi: ConnectionLost xu ly
        }
    }

    /// <summary>Tao nhom roi mo luon doan chat cua nhom.</summary>
    public async Task<bool> CreateGroupAsync(string name, IEnumerable<int> memberIds)
    {
        try
        {
            var res = await _chat.CreateGroupAsync(name, memberIds);
            if (!res.Success || res.Group == null)
            {
                ErrorOccurred?.Invoke(string.IsNullOrEmpty(res.Message) ? "Không tạo được nhóm." : res.Message);
                return false;
            }

            var u = FindGroup(res.Group.GroupId) ?? AddGroupConversation(res.Group);
            ConversationsView.Refresh();
            SelectedConversation = u;
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<List<GroupMemberDto>?> GetGroupMembersAsync(UserModel group)
    {
        try
        {
            var res = await _chat.GetGroupMembersAsync(group.GroupId);
            if (res.Success) return res.Members;
            ErrorOccurred?.Invoke(res.Message);
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
        return null;
    }

    public async Task<bool> AddGroupMembersAsync(UserModel group, IEnumerable<int> memberIds)
    {
        try
        {
            var res = await _chat.AddGroupMembersAsync(group.GroupId, memberIds);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            if (res.Group != null) ApplyGroup(group, res.Group, keepLast: true);
            if (!string.IsNullOrEmpty(res.Message)) NoticeRaised?.Invoke(res.Message);   // vd "Da gui yeu cau, cho duyet"
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<bool> RemoveGroupMemberAsync(UserModel group, int userId)
    {
        try
        {
            var res = await _chat.RemoveGroupMemberAsync(group.GroupId, userId);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            await RefreshGroupsAsync();
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<bool> RenameGroupAsync(UserModel group, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.Length > GroupLimits.MaxNameLength)
        { ErrorOccurred?.Invoke($"Tên nhóm phải từ 1 đến {GroupLimits.MaxNameLength} ký tự."); return false; }
        try
        {
            var res = await _chat.RenameGroupAsync(group.GroupId, name);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            if (res.Group != null) ApplyGroup(group, res.Group, keepLast: true);
            ConversationsView.Refresh();
            NoticeRaised?.Invoke(res.Message);
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<bool> LeaveGroupAsync(UserModel group)
    {
        string extra = group.IsGroupOwner
            ? "\nBạn là trưởng nhóm: quyền sẽ chuyển cho một quản trị viên (hoặc thành viên lâu nhất)."
            : "";
        if (Confirm != null && !Confirm($"Rời nhóm \"{group.DisplayName}\"?\nBạn sẽ không nhận được tin nhắn của nhóm nữa.{extra}"))
            return false;

        try
        {
            var res = await _chat.LeaveGroupAsync(group.GroupId);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }

            if (ReferenceEquals(group, SelectedConversation)) SelectedConversation = null;
            Conversations.Remove(group);
            ConversationsView.Refresh();
            UpdateChatsBadge();
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<List<GroupRequestDto>> GetGroupRequestsAsync(UserModel group)
    {
        if (!group.IsGroupAdmin) return new List<GroupRequestDto>();
        try
        {
            var res = await _chat.GetGroupRequestsAsync(group.GroupId);
            if (res.Success) return res.Requests;
            ErrorOccurred?.Invoke(res.Message);
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
        return new List<GroupRequestDto>();
    }

    /// <summary>Quan tri vien duyet / tu choi yeu cau them thanh vien.</summary>
    public async Task<bool> RespondGroupRequestAsync(UserModel group, int requestId, bool approve)
    {
        try
        {
            var res = await _chat.RespondGroupRequestAsync(group.GroupId, requestId, approve);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            if (res.Group != null) ApplyGroup(group, res.Group, keepLast: true);
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    /// <summary>Bo nhiem (isAdmin = true) hoac go quyen quan tri vien.</summary>
    public async Task<bool> SetGroupRoleAsync(UserModel group, int userId, bool isAdmin)
    {
        try
        {
            var res = await _chat.SetGroupRoleAsync(group.GroupId, userId, isAdmin);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            if (res.Group != null) ApplyGroup(group, res.Group, keepLast: true);
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    /// <summary>Bat / tat phe duyet thanh vien moi (khi tat: thanh vien thuong them ban truc tiep).</summary>
    /// <summary>Doi anh nhom (truong nhom / quan tri vien): jpeg 256x256 tu cong cu cat anh.</summary>
    public async Task<bool> SetGroupAvatarAsync(UserModel group, byte[] jpeg)
    {
        try
        {
            var res = await _chat.SetAvatarAsync(jpeg, group.GroupId);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            AvatarService.Instance?.Invalidate(group.Id);          // Id am = anh nhom
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<bool> RemoveGroupAvatarAsync(UserModel group)
    {
        try
        {
            var res = await _chat.RemoveAvatarAsync(group.GroupId);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            AvatarService.Instance?.Invalidate(group.Id);
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    public async Task<bool> SetGroupApprovalAsync(UserModel group, bool enabled)
    {
        try
        {
            var res = await _chat.SetGroupApprovalAsync(group.GroupId, enabled);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return false; }
            if (res.Group != null) ApplyGroup(group, res.Group, keepLast: true);
            return true;
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return false; }
    }

    private void OnGroupMessageReceived(ChatMessageDto dto)
    {
        var u = FindGroup(dto.GroupId);
        if (u == null) { _ = RefreshGroupsAsync(); return; }     // nhom moi chua co trong danh sach

        bool mine = dto.FromUserId == CurrentUser.Id;
        u.LastMessage = dto.Type == ChatMessageTypes.CallLog
            ? Preview(dto.Type, dto.Text, mine)
            : $"{dto.SenderName}: {Preview(dto.Type, dto.Text)}";
        u.LastMessageTime = dto.SentAt.ToLocalTime();

        if (ReferenceEquals(u, SelectedConversation))
        {
            if (_loading) _queuedWhileLoading.Add(dto);
            else
            {
                Messages.Add(ToModel(dto, u));
                RefreshGrouping();
                ScrollToEndRequested?.Invoke();
                _ = FireAsync(() => _chat.MarkGroupReadAsync(u.GroupId));
            }
        }
        else if (!mine) u.UnreadCount++;

        ConversationsView.Refresh();
    }

    /// <summary>Nhom moi / doi thanh vien / bi giai tan boi Admin / bi xoa khoi nhom.</summary>
    private void OnGroupNotified(GroupNotifyDto d)
    {
        var existing = FindGroup(d.GroupId);
        switch (d.Kind)
        {
            case "created" when d.Group != null:
                if (existing == null) AddGroupConversation(d.Group);
                else ApplyGroup(existing, d.Group);
                break;

            case "updated" when d.Group != null && existing != null:
                ApplyGroup(existing, d.Group, keepLast: true);
                if (!string.IsNullOrEmpty(d.Message)) NoticeRaised?.Invoke(d.Message);   // vd duoc bo nhiem quan tri vien
                break;

            case "disbanded":
            case "removed":
                if (existing != null)
                {
                    if (ReferenceEquals(existing, SelectedConversation)) SelectedConversation = null;
                    Conversations.Remove(existing);
                }
                if (!string.IsNullOrEmpty(d.Message)) ErrorOccurred?.Invoke(d.Message);
                break;
        }

        ConversationsView.Refresh();
        UpdateChatsBadge();
    }

    // ------------------------------------------------------------- LICH SU
    private async Task LoadMessagesAsync(UserModel? peer, long? beforeMessageId = null)
    {
        int seq = ++_loadSeq;
        Messages.Clear();
        _queuedWhileLoading.Clear();
        _loading = peer != null;
        if (peer == null) return;

        bool hadUnread = peer.UnreadCount > 0;
        peer.UnreadCount = 0;

        try
        {
            var res = peer.IsGroup
                ? await _chat.GetGroupHistoryAsync(peer.GroupId, beforeMessageId)
                : await _chat.GetHistoryAsync(peer.Id, beforeMessageId);
            if (seq != _loadSeq) return;   // da chuyen sang doan chat khac

            if (res.Success)
                foreach (var dto in res.Messages) Messages.Add(ToModel(dto, peer));
            else
                ErrorOccurred?.Invoke(string.IsNullOrWhiteSpace(res.Message)
                    ? "Không tải được lịch sử trò chuyện."
                    : res.Message);

            // Tin den trong luc dang tai lich su
            bool gotNew = false;
            foreach (var q in _queuedWhileLoading)
            {
                if (Messages.Any(m => m.Id == q.MessageId)) continue;
                Messages.Add(ToModel(q, peer));
                gotNew = true;
            }
            _queuedWhileLoading.Clear();
            _loading = false;

            RefreshGrouping();
            RefreshStatusDisplay();
            ScrollToEndRequested?.Invoke();

            if (peer.IsGroup) await _chat.MarkGroupReadAsync(peer.GroupId);          // luu "da doc" vao DB
            else if (hadUnread || gotNew) await _chat.MarkSeenAsync(peer.Id);
        }
        catch (Exception ex)
        {
            if (seq == _loadSeq)
            {
                _loading = false;
                ErrorOccurred?.Invoke($"Không thể tải lịch sử trò chuyện: {Describe(ex)}");
            }
        }
    }

    private MessageModel ToModel(ChatMessageDto dto, UserModel peer)
    {
        bool mine = dto.FromUserId == CurrentUser.Id;
        var m = new MessageModel
        {
            Id = dto.MessageId,
            Type = dto.Type,
            Text = dto.Text,
            IsMe = mine,
            IsGroupMessage = peer.IsGroup,
            CanRecallOthers = peer.IsGroup && peer.IsGroupAdmin,
            SenderName = dto.SenderName,
            Sender = mine ? CurrentUser : peer.IsGroup ? GroupSender(dto) : peer,
            SentAt = dto.SentAt.ToLocalTime(),
            Status = MapStatus(dto.Status),
            IsRecalled = dto.IsRecalled,
            ReplyToMessageId = dto.ReplyToMessageId,
            ReplyToText = dto.ReplyToText,
            ReplyToSenderName = dto.ReplyToSenderName,
            IsForwarded = dto.IsForwarded,
            ForwardedFromSenderName = dto.ForwardedFromSenderName
        };
        m.SetReactions(dto.Reactions, CurrentUser.Id);
        Wire(m);

        if (m.IsCallLog)
        {
            var log = CallLogFormatter.TryParse(dto.Text);
            if (log != null) m.SetCallLog(log, dto.FromUserId == CurrentUser.Id);
        }

        if (m.IsAttachment && !dto.IsRecalled)
        {
            try { m.Attachment = JsonConvert.DeserializeObject<FileAttachmentDto>(dto.Text); }
            catch (JsonException) { }
            if (m.Attachment != null && m.IsImageAttachment) _ = LoadThumbnailAsync(m);
        }
        return m;
    }

    /// <summary>Gan lenh Reaction / Thu hoi / Xoa cho 1 tin (de thanh hanh dong khi re chuot bind thang vao tin).</summary>
    private void Wire(MessageModel m)
    {
        m.ReactCommand = new RelayCommand(p =>
        {
            if (int.TryParse(p?.ToString(), out int type)) _ = ReactAsync(m, type);
        });
        m.RecallCommand = new RelayCommand(_ => _ = RecallAsync(m));
        m.DeleteCommand = new RelayCommand(_ => _ = DeleteForMeAsync(m));
        m.TranslateCommand = new RelayCommand(_ => _ = TranslateAsync(m));
        m.OpenAttachmentCommand = new RelayCommand(_ => _ = OpenAttachmentAsync(m));
        m.PlayVoiceMessageCommand = new RelayCommand(_ => _ = PlayVoiceMessageAsync(m));
        m.ReplyCommand = new RelayCommand(_ =>
        {
            m.IsMenuOpen = false;
            if (m.CanReply) ReplyingTo = m;
        });
        m.ForwardCommand = new RelayCommand(_ =>
        {
            m.IsMenuOpen = false;
            if (m.CanForward) ForwardRequested?.Invoke(m);
        });
    }

    public async Task<List<MessageSearchResult>> SearchMessagesAsync(UserModel peer, string keyword)
    {
        keyword = (keyword ?? "").Trim();
        if (keyword.Length is < 2 or > 100)
        { ErrorOccurred?.Invoke("Từ khóa tìm kiếm cần từ 2 đến 100 ký tự."); return new(); }
        try
        {
            var response = peer.IsGroup
                ? await _chat.SearchGroupMessagesAsync(peer.GroupId, keyword, 100)
                : await _chat.SearchMessagesAsync(peer.Id, keyword, 100);
            if (!response.Success) { ErrorOccurred?.Invoke(response.Message); return new(); }
            return response.Messages.Select(dto =>
                new MessageSearchResult(dto, peer.IsGroup, CurrentUser.Id, peer.DisplayName)).ToList();
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); return new(); }
    }

    public async Task OpenSearchResultAsync(UserModel peer, long messageId, string keyword)
    {
        if (messageId <= 0) return;
        if (!ReferenceEquals(SelectedConversation, peer)) SelectedConversation = peer;
        await _messageLoadTask;
        if (!ReferenceEquals(SelectedConversation, peer)) return;

        if (!Messages.Any(m => m.Id == messageId))
        {
            string? error = await LoadOlderMessagesUntilAsync(peer, messageId);
            if (error != null)
            {
                ErrorOccurred?.Invoke(error);
                return;
            }
        }
        if (!ReferenceEquals(SelectedConversation, peer)) return;

        foreach (var message in Messages)
            message.HighlightedKeyword = "";

        var target = Messages.FirstOrDefault(m => m.Id == messageId);
        if (target == null) return;

        target.HighlightedKeyword = keyword.Trim();
        RefreshGrouping();
        ScrollToMessageRequested?.Invoke(target);
    }

    private async Task<string?> LoadOlderMessagesUntilAsync(UserModel peer, long targetMessageId)
    {
        while (ReferenceEquals(SelectedConversation, peer)
               && !Messages.Any(message => message.Id == targetMessageId))
        {
            long oldestId = Messages.Where(message => message.Id > 0)
                .Select(message => message.Id)
                .DefaultIfEmpty(long.MaxValue)
                .Min();
            if (oldestId == long.MaxValue || targetMessageId >= oldestId)
                return "Không tìm thấy tin nhắn trong lịch sử trò chuyện.";

            ChatHistoryResponse response;
            try
            {
                response = peer.IsGroup
                    ? await _chat.GetGroupHistoryAsync(peer.GroupId, oldestId, limit: 100)
                    : await _chat.GetHistoryAsync(peer.Id, oldestId, limit: 100);
            }
            catch (Exception ex)
            {
                return "Không thể tải lịch sử trò chuyện: " + Describe(ex);
            }
            if (!response.Success)
                return string.IsNullOrWhiteSpace(response.Message)
                    ? "Không thể tải lịch sử trò chuyện."
                    : response.Message;
            if (response.Messages.Count == 0)
                return "Không tìm thấy tin nhắn trong lịch sử trò chuyện.";

            var loadedIds = Messages.Select(message => message.Id).ToHashSet();
            var olderMessages = response.Messages
                .Where(dto => dto.MessageId < oldestId && loadedIds.Add(dto.MessageId))
                .Select(dto => ToModel(dto, peer))
                .ToList();
            if (olderMessages.Count == 0)
                return "Không thể tải thêm tin nhắn trước đó.";

            for (int i = 0; i < olderMessages.Count; i++)
                Messages.Insert(i, olderMessages[i]);
        }

        if (!ReferenceEquals(SelectedConversation, peer)) return null;
        RefreshGrouping();
        RefreshStatusDisplay();
        return Messages.Any(message => message.Id == targetMessageId)
            ? null
            : "Không tìm thấy tin nhắn trong lịch sử trò chuyện.";
    }

    public async Task ForwardMessageAsync(MessageModel source, IEnumerable<int> targetConversationIds)
    {
        foreach (int id in targetConversationIds.Distinct())
        {
            var target = Conversations.FirstOrDefault(c => c.Id == id);
            if (target == null) continue;
            try
            {
                var response = await _chat.ForwardMessageAsync(source.Id,
                    target.IsGroup ? 0 : target.Id, target.GroupId);
                if (!response.Success || response.ForwardedMessage == null)
                {
                    ErrorOccurred?.Invoke(string.IsNullOrEmpty(response.Message)
                        ? $"Không chuyển tiếp được tới {target.DisplayName}."
                        : response.Message);
                    continue;
                }

                var dto = response.ForwardedMessage;
                target.LastMessage = $"Bạn: {Preview(dto.Type, dto.Text)}";
                target.LastMessageTime = dto.SentAt.ToLocalTime();
                if (ReferenceEquals(target, SelectedConversation))
                {
                    Messages.Add(ToModel(dto, target));
                    RefreshGrouping();
                    RefreshStatusDisplay();
                    ScrollToEndRequested?.Invoke();
                }
            }
            catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
        }
        ConversationsView.Refresh();
    }

    /// <summary>Nut "Dich": lan dau goi Server; sau do bam chi an / hien ban dich da co.</summary>
    private async Task TranslateAsync(MessageModel m)
    {
        if (!m.CanTranslate || m.IsTranslating) return;

        if (m.HasTranslation && !m.TranslationFailed)
        {
            m.ToggleTranslation();
            return;
        }

        m.SetTranslating();
        try
        {
            string target = App.Config.TranslateLanguage;
            var res = await _chat.TranslateAsync(m.Id, target);
            if (res.Success && SameLanguage(res.SourceLang, target))
            {
                // Doan sai phia Client: Server nhan ra tin da bang ngon ngu cua minh
                m.MarkSameLanguage("Tin nhắn đã bằng ngôn ngữ của bạn, không cần dịch.");
            }
            else if (res.Success)
            {
                string note = string.IsNullOrEmpty(res.SourceLang)
                    ? "Bản dịch tự động"
                    : "Đã dịch từ " + res.SourceLang.ToUpperInvariant();
                m.SetTranslation(res.TranslatedText, note);
            }
            else m.SetTranslationError(res.Message);
        }
        catch (Exception ex) { m.SetTranslationError(Describe(ex)); }
    }

    /// <summary>Noi dung tin cuoi hien trong danh sach doan chat.</summary>
    private static string Preview(int type, string text, bool mine = false) => type switch
    {
        ChatMessageTypes.CallLog => CallLogFormatter.Preview(text, mine),
        ChatMessageTypes.Sticker => "[Sticker]",
        ChatMessageTypes.Image => "[Hình ảnh]",
        ChatMessageTypes.File => "[Tệp đính kèm]",
        ChatMessageTypes.VoiceMessage => "[Tin nhắn thoại]",
        _ => text
    };

    private static MessageStatus MapStatus(int status) => status switch
    {
        2 => MessageStatus.Seen,
        1 => MessageStatus.Delivered,
        _ => MessageStatus.Sent
    };

    // ---------------------------------------------------------------- GUI TIN
    private async Task SendAsync(bool allowLike)
    {
        var peer = SelectedConversation;
        if (peer == null) return;

        string text = InputText.Trim();
        if (InputText.Length == 0)
        {
            if (!allowLike) return;
            text = "👍";
        }
        else if (text.Length == 0) return;

        InputText = "";
        var reply = ReplyingTo;
        ReplyingTo = null;
        await SendOutgoingAsync(peer, text, ChatMessageTypes.Text, reply);
    }

    /// <summary>Gui sticker (code = ma trong StickerCatalog) va dong bang chon.</summary>
    private async Task SendStickerAsync(string code)
    {
        var peer = SelectedConversation;
        if (peer == null) return;

        IsPickerOpen = false;
        var reply = ReplyingTo;
        ReplyingTo = null;
        await SendOutgoingAsync(peer, code, ChatMessageTypes.Sticker, reply);
    }

    /// <summary>Them tin vao khung chat ngay (Dang gui...) roi gui len Server; ack se cap nhat Id + trang thai.</summary>
    private async Task SendOutgoingAsync(UserModel peer, string text, int type, MessageModel? reply = null)
    {
        var msg = new MessageModel
        {
            Id = --_tempCounter,
            TempId = Guid.NewGuid().ToString("N"),
            Type = type,
            Text = text,
            IsMe = true,
            IsGroupMessage = peer.IsGroup,
            Sender = CurrentUser,
            SentAt = DateTime.Now,
            Status = MessageStatus.Sending,
            ReplyToMessageId = reply?.Id,
            ReplyToText = reply?.DisplayText ?? "",
            ReplyToSenderName = reply?.IsMe == true ? "Bạn" : reply?.SenderName ?? peer.DisplayName
        };
        Wire(msg);
        Messages.Add(msg);

        peer.LastMessage = "Bạn: " + Preview(type, text);
        peer.LastMessageTime = msg.SentAt;
        ConversationsView.Refresh();

        RefreshGrouping();
        RefreshStatusDisplay();
        ScrollToEndRequested?.Invoke();

        try
        {
            if (peer.IsGroup)
                await _chat.SendGroupAsync(peer.GroupId, text, msg.TempId!, type, reply?.Id);
            else if (type == ChatMessageTypes.Sticker)
                await _chat.SendStickerAsync(peer.Id, text, msg.TempId!, reply?.Id);
            else
                await _chat.SendTextAsync(peer.Id, text, msg.TempId!, reply?.Id);
        }
        catch
        {
            msg.Status = MessageStatus.Failed;
        }
    }

    // ------------------------------------------------------------ GUI TEP / ANH
    /// <summary>Gui nhieu tep / anh cho nguoi dang chat (nut dinh kem, keo tha vao cua so).</summary>
    public async Task SendFilesAsync(IEnumerable<string> paths)
    {
        var peer = SelectedConversation;
        if (peer == null) { ErrorOccurred?.Invoke("Hãy chọn một cuộc trò chuyện trước khi gửi tệp."); return; }

        foreach (string path in paths.ToList())
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) continue;                       // thu muc / tep da bi xoa
                if (info.Length == 0) { ErrorOccurred?.Invoke($"Tệp \"{info.Name}\" rỗng."); continue; }
                if (info.Length > FileLimits.MaxFileSizeBytes)
                {
                    ErrorOccurred?.Invoke($"Tệp \"{info.Name}\" ({MessageModel.FormatBytes(info.Length)}) " +
                        $"vượt quá giới hạn {FileLimits.MaxFileSizeBytes / 1024 / 1024} MB.");
                    continue;
                }
                await SendFileAsync(peer, path, info);
            }
            catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
        }
    }

    /// <summary>
    /// Hien tin ngay (anh: xem truoc tu chinh file dang chon) kem thanh tien trinh, roi day tung chunk len Server.
    /// Ack cuoi cung (Da gui / loi) den qua Chat_Status, khop theo TempId.
    /// </summary>
    private async Task SendFileAsync(UserModel peer, string path, FileInfo info, bool isVoiceMessage = false)
    {
        var reply = ReplyingTo;
        ReplyingTo = null;
        var att = new FileAttachmentDto
        {
            Name = info.Name,
            Size = info.Length,
            Mime = isVoiceMessage ? "audio/wav" : "",
            IsImage = false
        };
        BitmapSource? preview = null;

        if (ThumbnailService.IsImageFile(path))
        {
            preview = ThumbnailService.LoadFile(path, 360);
            if (preview != null)                                   // khong giai ma duoc -> gui nhu tep thuong
            {
                (att.Width, att.Height) = ThumbnailService.GetSize(path);
                att.IsImage = true;
            }
        }

        var msg = new MessageModel
        {
            Id = --_tempCounter,
            TempId = Guid.NewGuid().ToString("N"),
            Type = att.IsImage ? ChatMessageTypes.Image
                : isVoiceMessage ? ChatMessageTypes.VoiceMessage : ChatMessageTypes.File,
            Text = info.Name,
            IsMe = true,
            Sender = CurrentUser,
            SentAt = DateTime.Now,
            Status = MessageStatus.Sending,
            IsGroupMessage = peer.IsGroup,
            Attachment = att,
            LocalPath = path,
            ImageSource = preview,
            ReplyToMessageId = reply?.Id,
            ReplyToText = reply?.DisplayText ?? "",
            ReplyToSenderName = reply?.IsMe == true ? "Bạn" : reply?.SenderName ?? peer.DisplayName
        };
        Wire(msg);
        msg.BeginTransfer(info.Length);
        Messages.Add(msg);

        peer.LastMessage = "Bạn: " + Preview(msg.Type, info.Name);
        peer.LastMessageTime = msg.SentAt;
        ConversationsView.Refresh();

        RefreshGrouping();
        RefreshStatusDisplay();
        ScrollToEndRequested?.Invoke();

        var progress = new Progress<long>(sent => msg.ReportProgress(sent));
        try
        {
            await _chat.Files.UploadAsync(path, peer.IsGroup ? 0 : peer.Id, peer.GroupId, msg.TempId!, progress,
                replyToMessageId: reply?.Id);
            if (msg.Id <= 0) msg.MarkProcessing();                 // da gui het, cho Server luu va xac nhan
        }
        catch (Exception ex)
        {
            msg.Status = MessageStatus.Failed;
            msg.EndTransfer(Describe(ex));
        }
    }

    /// <summary>Tai anh thu nho (nhe, ~vai chuc KB) de xem truoc trong khung chat; luu cache de lan sau khong tai lai.</summary>
    private async Task LoadThumbnailAsync(MessageModel m)
    {
        var att = m.Attachment;
        if (att == null) return;

        try
        {
            string cache = ThumbnailService.ThumbPath(att.FileId);
            if (!File.Exists(cache))
                await _chat.Files.DownloadAsync(att.FileId, thumbnail: true, cache, progress: null);

            m.ImageSource = await Task.Run(() => ThumbnailService.LoadFile(cache, 360));
        }
        catch
        {
            // khong tai duoc anh thu nho (tin da thu hoi, Server tat...): giu khung trong, bam vao van thu tai anh goc
        }
    }

    /// <summary>
    /// Anh: tai ban goc (neu chua co) roi mo bang trinh xem anh. Tep: bam lan 1 de tai ve (Downloads\ChatSystem),
    /// lan 2 de mo. Tep co the chay duoc (.exe, .bat...) chi duoc "hien trong thu muc", khong tu chay.
    /// </summary>
    private async Task OpenAttachmentAsync(MessageModel m)
    {
        var att = m.Attachment;
        if (att == null || m.IsRecalled || m.IsTransferring) return;

        try
        {
            if (!m.HasLocalFile)
            {
                if (m.Id <= 0) return;                              // tin minh dang gui, chua co tren Server

                string dest = att.IsImage
                    ? ThumbnailService.OriginalPath(att.FileId, att.Name)
                    : ThumbnailService.UniquePath(ThumbnailService.DownloadDir, att.Name);

                if (!(att.IsImage && File.Exists(dest)))
                {
                    m.BeginTransfer(att.Size);
                    try { await _chat.Files.DownloadAsync(att.FileId, false, dest, new Progress<long>(m.ReportProgress)); }
                    finally { m.EndTransfer(); }
                }
                m.LocalPath = dest;
                if (!att.IsImage) return;                           // tep thuong: tai xong, bam them lan nua de mo
            }

            string path = m.LocalPath!;
            if (m.CanOpenDirectly) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        catch (Exception ex) { ErrorOccurred?.Invoke("Không xử lý được tệp: " + Describe(ex)); }
    }

    // ----------------------------------------- THU HOI / XOA / REACTION (MINH LAM)
    /// <summary>Thu hoi tin cua minh: ca hai ben cung thay "Tin nhan da bi thu hoi".</summary>
    private async Task RecallAsync(MessageModel m)
    {
        m.IsMenuOpen = false;
        if (!m.CanRecall) return;
        if (Confirm != null && !Confirm("Thu hồi tin nhắn này?\nCả hai bên sẽ chỉ thấy \"Tin nhắn đã bị thu hồi\"."))
            return;

        try
        {
            var res = await _chat.RecallMessageAsync(m.Id, m.IsGroupMessage);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return; }
            MarkRecalled(m);
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
    }

    /// <summary>Xoa tin phia minh: chi an tren may nay, nguoi kia van thay.</summary>
    private async Task DeleteForMeAsync(MessageModel m)
    {
        m.IsMenuOpen = false;
        if (Confirm != null && !Confirm("Xóa tin nhắn này ở phía bạn?\nNgười kia vẫn nhìn thấy tin nhắn."))
            return;

        try
        {
            if (m.Id > 0)
            {
                var res = await _chat.DeleteMessageForMeAsync(m.Id, m.IsGroupMessage);
                if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return; }
            }

            Messages.Remove(m);
            RefreshGrouping();
            RefreshStatusDisplay();
            _ = m.IsGroupMessage ? RefreshGroupsAsync() : RefreshFriendsAsync();   // tin cuoi trong danh sach co the doi
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
    }

    /// <summary>Tha cam xuc (1..6). Bam lai dung cam xuc dang chon thi go.</summary>
    private async Task ReactAsync(MessageModel m, int type)
    {
        m.IsReactionPickerOpen = false;
        if (!m.CanReact || !ReactionTypes.IsValid(type)) return;
        if (m.MyReaction == type) type = ReactionTypes.None;

        try
        {
            var res = await _chat.ReactAsync(m.Id, type, m.IsGroupMessage);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return; }
            m.SetReactions(res.Reactions, CurrentUser.Id);
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
    }

    private void MarkRecalled(MessageModel m)
    {
        m.IsRecalled = true;
        m.SetReactions(null, CurrentUser.Id);
        _ = m.IsGroupMessage ? RefreshGroupsAsync() : RefreshFriendsAsync();   // tin cuoi doi thanh "Tin nhan da bi thu hoi"
    }

    // ------------------------------------------------------------- BIET DANH
    /// <summary>Dat / xoa biet danh (nickname rong = xoa). Chi minh thay, hien trong danh sach chat va tieu de.</summary>
    public async Task SetNicknameAsync(UserModel user, string nickname)
    {
        nickname = (nickname ?? "").Trim();
        if (nickname.Length > 50) { ErrorOccurred?.Invoke("Biệt danh tối đa 50 ký tự."); return; }

        try
        {
            var res = await _chat.SetNicknameAsync(user.Id, nickname.Length == 0 ? null : nickname);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Message); return; }

            user.Nickname = nickname.Length == 0 ? null : nickname;
            user.DisplayName = user.Nickname ?? (string.IsNullOrEmpty(user.OriginalName) ? user.DisplayName : user.OriginalName);
            ConversationsView.Refresh();
        }
        catch (Exception ex) { ErrorOccurred?.Invoke(Describe(ex)); }
    }

    /// <summary>So sanh ma ngon ngu theo phan goc ("zh-CN" ~ "zh").</summary>
    private static bool SameLanguage(string? a, string? b)
    {
        static string Root(string? s) => (s ?? "").Split('-')[0].Trim().ToLowerInvariant();
        string ra = Root(a), rb = Root(b);
        return ra.Length > 0 && ra == rb;
    }

    private static string Describe(Exception ex) => ex switch
    {
        TimeoutException => "Máy chủ không phản hồi, vui lòng thử lại.",
        _ => ex.Message
    };

    // ------------------------------------------------------- SU KIEN TU SERVER
    private void OnMessageReceived(ChatMessageDto dto)
    {
        // Tin do CHINH MINH la nguoi gui (vd nhat ky cuoc goi Server day ve ca hai ben): doan chat la cua nguoi nhan
        bool mine = dto.FromUserId == CurrentUser.Id;
        var u = Conversations.FirstOrDefault(x => x.Id == (mine ? dto.ToUserId : dto.FromUserId));
        if (u == null)
        {
            _ = RefreshFriendsAsync();   // nguoi gui chua co trong danh ba (vua ket ban)
            return;
        }

        if (!mine) u.IsTyping = false;
        u.LastMessage = dto.Type == ChatMessageTypes.CallLog
            ? Preview(dto.Type, dto.Text, mine)
            : (mine ? "Bạn: " : "") + Preview(dto.Type, dto.Text);
        u.LastMessageTime = dto.SentAt.ToLocalTime();

        if (ReferenceEquals(u, SelectedConversation))
        {
            if (_loading)
            {
                _queuedWhileLoading.Add(dto);
            }
            else
            {
                Messages.Add(ToModel(dto, u));
                RefreshGrouping();
                ScrollToEndRequested?.Invoke();
                if (!mine) _ = FireAsync(() => _chat.MarkSeenAsync(u.Id));
            }
        }
        else if (!mine)
        {
            u.UnreadCount++;
        }

        ConversationsView.Refresh();
    }

    /// <summary>Nguoi kia thu hoi tin: doi thanh "Tin nhan da bi thu hoi" ngay lap tuc.</summary>
    private void OnMessageRecalled(ChatRecallNotifyDto d)
    {
        var u = Conversations.FirstOrDefault(x => x.Id == d.PeerUserId);
        if (u == null) return;

        if (ReferenceEquals(u, SelectedConversation))
        {
            if (_loading)
            {
                foreach (var q in _queuedWhileLoading.Where(x => x.MessageId == d.MessageId).ToList())
                { q.IsRecalled = true; q.Text = ""; q.Reactions.Clear(); }
            }
            else
            {
                var m = Messages.FirstOrDefault(x => x.Id == d.MessageId);
                if (m != null)
                {
                    m.IsRecalled = true;
                    m.SetReactions(null, CurrentUser.Id);
                }
            }
        }

        _ = u.IsGroup ? RefreshGroupsAsync() : RefreshFriendsAsync();   // cap nhat tin cuoi + so tin chua doc
    }

    /// <summary>Nguoi kia tha / doi / go cam xuc: cap nhat chip cam xuc + so luong.</summary>
    private void OnReactionChanged(ChatReactionDto d)
    {
        if (!d.Success || SelectedConversation?.Id != d.PeerUserId) return;
        Messages.FirstOrDefault(x => x.Id == d.MessageId)?.SetReactions(d.Reactions, CurrentUser.Id);
    }

    private void OnStatusChanged(ChatStatusDto d)
    {
        // Ack cho tin minh vua gui
        if (!string.IsNullOrEmpty(d.TempId))
        {
            var m = Messages.FirstOrDefault(x => x.TempId == d.TempId);
            if (m == null) return;

            if (d.Status < 0)
            {
                m.Status = MessageStatus.Failed;
                if (m.IsAttachment) m.EndTransfer(d.Error ?? "Gửi thất bại");
            }
            else
            {
                m.Id = d.MessageId;
                m.Status = MapStatus(d.Status);
            }
            return;
        }

        // Nguoi nhan da xem: danh dau cac tin minh gui toi do
        if (d.Status == 2 && SelectedConversation?.Id == d.PeerUserId)
        {
            foreach (var m in Messages.Where(x => x.IsMe && x.Id > 0 && x.Id <= d.MessageId))
                m.Status = MessageStatus.Seen;
        }
    }

    private void OnPresenceChanged(PresenceDto d)
    {
        var u = Conversations.FirstOrDefault(x => x.Id == d.UserId);
        if (u == null) return;
        u.IsOnline = d.IsOnline;
        if (!d.IsOnline) u.IsTyping = false;
    }

    private async void OnTypingReceived(ChatTypingDto d)
    {
        var u = Conversations.FirstOrDefault(x => x.Id == d.UserId);
        if (u == null) return;

        u.IsTyping = d.IsTyping;
        if (!d.IsTyping) return;

        int stamp = ++u.TypingStamp;
        await Task.Delay(4000);               // tu tat neu khong nhan them tin "dang go"
        if (u.TypingStamp == stamp) u.IsTyping = false;
    }

    /// <summary>Co thanh vien dang go trong nhom: hien "A dang go..." duoi ten nhom, tu tat sau 4 giay.</summary>
    private async void OnGroupTyping(GroupTypingDto d)
    {
        var u = FindGroup(d.GroupId);
        if (u == null || d.UserId == CurrentUser.Id) return;

        if (!d.IsTyping)
        {
            if (u.TypingName == d.UserName) u.IsTyping = false;
            return;
        }

        u.TypingName = d.UserName;
        u.IsTyping = true;
        int stamp = ++u.TypingStamp;
        await Task.Delay(4000);
        if (u.TypingStamp == stamp) u.IsTyping = false;
    }

    // ------------------------------------------------------- CHAM DO "BAN BE" / "TIN NHAN"
    private async void OnFriendNotified(FriendNotifyDto d)
    {
        try
        {
            await RefreshFriendsAsync();

            if (d.Kind == "accepted")
            {
                var u = Conversations.FirstOrDefault(x => x.Id == d.UserId);
                _acceptedNames.Add(u?.DisplayName ?? "Một người bạn mới");
                UpdateFriendsBadge();
            }
        }
        catch
        {
            // Mat ket noi se duoc xu ly boi ConnectionLost.
        }
    }

    /// <summary>Cham do tren tab "Mọi người": con loi moi dang cho hoac co ban moi chua xem.</summary>
    private void UpdateFriendsBadge()
    {
        var people = Tabs.FirstOrDefault(t => t.Key == "people");
        if (people != null)
            people.HasBadge = PendingRequestCount > 0 || _acceptedNames.Count > 0;
    }

    /// <summary>Cham do tren tab "Đoạn chat" khi con tin nhan chua doc.</summary>
    private void UpdateChatsBadge()
    {
        var chats = Tabs.FirstOrDefault(t => t.Key == "chats");
        if (chats != null)
            chats.HasBadge = Conversations.Any(c => c.UnreadCount > 0);
    }

    /// <summary>Lay va xoa danh sach ban vua chap nhan loi moi.</summary>
    public IReadOnlyList<string> TakeAcceptedNames()
    {
        var copy = _acceptedNames.ToList();
        _acceptedNames.Clear();
        UpdateFriendsBadge();
        return copy;
    }

    // ------------------------------------------------------------- DANG GO
    private void NotifyTyping(bool typing)
    {
        var peer = SelectedConversation;
        if (peer == null) return;

        if (typing)
        {
            if ((DateTime.UtcNow - _lastTypingSentUtc).TotalSeconds < 2.5) return;
            _lastTypingSentUtc = DateTime.UtcNow;
            _typingActive = true;
        }
        else
        {
            if (!_typingActive) return;
            _typingActive = false;
            _lastTypingSentUtc = DateTime.MinValue;
        }

        _ = peer.IsGroup
            ? FireAsync(() => _chat.SendGroupTypingAsync(peer.GroupId, typing))
            : FireAsync(() => _chat.SendTypingAsync(peer.Id, typing));
    }

    // ------------------------------------------------------------- TIEN ICH
    private static async Task FireAsync(Func<Task> action)
    {
        try { await action(); }
        catch { /* gui khong duoc: bo qua */ }
    }

    /// <summary>Chi hien avatar o tin cuoi cua moi cum tin lien tiep cua cung nguoi gui.</summary>
    private void RefreshGrouping()
    {
        for (int i = 0; i < Messages.Count; i++)
        {
            var m = Messages[i];
            bool isLastOfRun = i == Messages.Count - 1
                               || Messages[i + 1].IsMe != m.IsMe
                               || Messages[i + 1].IsCallLog || m.IsCallLog
                               || !ReferenceEquals(Messages[i + 1].Sender, m.Sender);
            m.ShowAvatar = !m.IsMe && isLastOfRun;
            m.ShowSenderName = m.IsGroupMessage && !m.IsMe
                               && (i == 0 || Messages[i - 1].IsMe || Messages[i - 1].IsCallLog || !ReferenceEquals(Messages[i - 1].Sender, m.Sender));
        }
    }

    /// <summary>Chi tin gui cuoi cung hien dong trang thai ("Đã gửi", "Đã xem"...).</summary>
    private void RefreshStatusDisplay()
    {
        MessageModel? last = null;
        foreach (var m in Messages)
        {
            m.ShowStatus = false;
            if (m.IsMe && !m.IsCallLog) last = m;
        }
        if (last != null) last.ShowStatus = true;
    }

    private bool FilterConversation(object o)
    {
        if (o is not UserModel u) return false;
        if (string.IsNullOrWhiteSpace(SearchText)) return true;
        string key = Normalize(SearchText.Trim());
        return Normalize(u.DisplayName).Contains(key) || Normalize(u.OriginalName).Contains(key);
    }

    private static string Normalize(string s)
    {
        string d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    }
}

public sealed class MessageSearchResult
{
    public ChatMessageDto Message { get; }
    public string Summary { get; }
    public string Timestamp => Message.SentAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    public MessageSearchResult(ChatMessageDto message, bool isGroup, int currentUserId, string peerName)
    {
        Message = message;
        string sender = isGroup
            ? message.SenderName
            : message.FromUserId == currentUserId ? "Bạn" : peerName;
        string text = (message.Text ?? "").Replace("\r", " ").Replace("\n", " ");
        if (text.Length > 140) text = text[..140] + "…";
        Summary = $"{sender}: {text}";
    }
}