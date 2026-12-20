using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ChatSystem.Client.Models;
using ChatSystem.Client.Network;
using ChatSystem.Client.Services;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.ViewModels;

public enum CallPhase { Calling, IncomingRinging, Connecting, Active, Ended }

/// <summary>1 nguoi khac trong cuoc goi (1 o hinh): avatar + ten, hoac hinh camera cua ho.</summary>
public sealed class CallParticipantVM : ViewModelBase
{
    private BitmapSource? _frame;
    private bool _hasVideo;

    public CallParticipantVM(UserModel user)
    {
        User = user;
    }

    public UserModel User { get; }
    public int UserId => User.Id;
    public string Name => User.DisplayName;

    public BitmapSource? Frame { get => _frame; set => SetProperty(ref _frame, value); }
    public bool HasVideo { get => _hasVideo; set => SetProperty(ref _hasVideo, value); }

    // giai ma hinh o luong nen: chi giu khung MOI NHAT
    internal byte[]? Latest;
    internal int Pending;
    internal DateTime LastVideoUtc = DateTime.MinValue;
}

/// <summary>
/// 1 cuoc goi (1-1 hoac nhom, goi di hoac goi den): bao hieu qua socket chinh, am thanh + hinh anh qua socket media rieng.
/// Giao dien chi bind vao day: trang thai, dong ho, danh sach nguoi (o hinh), micro / camera, hinh cua minh, chon camera.
/// </summary>
public sealed class CallVM : ViewModelBase, IDisposable
{
    private readonly ChatService _chat;
    private readonly Func<int, string, UserModel> _resolveUser;
    private readonly Dispatcher _ui = Application.Current.Dispatcher;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _videoWatch;
    private readonly DispatcherTimer _ring;
    private readonly ConcurrentDictionary<int, CallParticipantVM> _byId = new();

    private AudioService? _audio;
    private VideoService? _video;
    private MediaStreamClient? _media;

    private string _callId;
    private CallPhase _phase;
    private string _statusText = "";
    private string _durationText = "00:00";
    private string _warningText = "";
    private bool _isMicOn = true;
    private bool _isCameraOn;
    private BitmapSource? _localFrame;
    private DateTime _activeSince;
    private int _disposed;

    /// <param name="peer">Cuoc goi 1-1: nguoi kia. Cuoc goi nhom: UserModel cua nhom (IsGroup).</param>
    /// <param name="starterName">Nguoi khoi xuong (hien tren hop thoai cuoc goi nhom den).</param>
    /// <param name="resolveUser">Tim UserModel (ten / avatar) theo UserId de ve o hinh; null = tao tam tu ten.</param>
    public CallVM(ChatService chat, UserModel peer, bool video, bool isCaller, string callId = "",
        string starterName = "", Func<int, string, UserModel>? resolveUser = null)
    {
        _chat = chat;
        PeerUser = peer;
        IsVideoCall = video;
        IsCaller = isCaller;
        _callId = callId;
        _resolveUser = resolveUser ?? ((id, name) => new UserModel { Id = id, DisplayName = name });

        ToggleMicCommand = new RelayCommand(_ => ToggleMic());
        ToggleCameraCommand = new RelayCommand(_ => ToggleCamera());
        HangUpCommand = new RelayCommand(_ => _ = HangUpAsync());

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) => UpdateDuration();

        // Doi phuong tat camera thi 2 giay khong co khung hinh -> hien lai avatar
        _videoWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _videoWatch.Tick += (_, _) =>
        {
            foreach (var p in Participants)
                if (p.HasVideo && (DateTime.UtcNow - p.LastVideoUtc).TotalSeconds > 2) p.HasVideo = false;
        };

        _ring = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _ring.Tick += (_, _) => SystemSounds.Exclamation.Play();

        Phase = isCaller ? CallPhase.Calling : CallPhase.IncomingRinging;
        string kind = video ? "video" : "thoại";
        StatusText = isCaller
            ? "Đang gọi..."
            : IsGroupCall
                ? $"{(string.IsNullOrEmpty(starterName) ? "Một thành viên" : starterName)} mời bạn tham gia cuộc gọi {kind} nhóm..."
                : $"Cuộc gọi {kind} đến...";

        Participants.CollectionChanged += (_, _) => OnParticipantsChanged();
    }

    // ------------------------------------------------------------------ TRANG THAI
    public UserModel PeerUser { get; }
    public string PeerName => PeerUser.DisplayName;
    public bool IsGroupCall => PeerUser.IsGroup;
    public bool IsVideoCall { get; }
    public bool IsCaller { get; }
    public string CallId => _callId;

    /// <summary>Nhung nguoi KHAC dang trong cuoc goi (moi nguoi 1 o hinh).</summary>
    public ObservableCollection<CallParticipantVM> Participants { get; } = new();

    public bool HasParticipants => Participants.Count > 0;

    /// <summary>So cot cua luoi o hinh: 1 nguoi 1 cot, 2-4 nguoi 2 cot, hon nua 3 cot.</summary>
    public int GridColumns => Participants.Count <= 1 ? 1 : Participants.Count <= 4 ? 2 : 3;

    /// <summary>Tieu de tren cua so: ten nguoi / nhom; cuoc goi nhom kem so nguoi.</summary>
    public string HeaderText => IsGroupCall ? $"{PeerName} · {Participants.Count + 1} người" : PeerName;

    /// <summary>Cuoc goi ket thuc (kem ly do): cua so dong sau ~1,5 giay.</summary>
    public event Action<string>? Ended;

    public CallPhase Phase
    {
        get => _phase;
        private set
        {
            if (!SetProperty(ref _phase, value)) return;
            OnPropertyChanged(nameof(IsActive));
            OnPropertyChanged(nameof(IsEnded));
            if (value == CallPhase.IncomingRinging) { SystemSounds.Exclamation.Play(); _ring.Start(); }
            else _ring.Stop();
        }
    }

    public bool IsActive => Phase == CallPhase.Active;
    public bool IsEnded => Phase == CallPhase.Ended;

    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string DurationText { get => _durationText; private set => SetProperty(ref _durationText, value); }

    public string WarningText
    {
        get => _warningText;
        private set
        {
            if (!SetProperty(ref _warningText, value)) return;
            OnPropertyChanged(nameof(HasWarning));
        }
    }
    public bool HasWarning => !string.IsNullOrEmpty(_warningText);

    // --------------------------------------------------------------- MICRO / CAMERA
    public bool IsMicOn
    {
        get => _isMicOn;
        private set
        {
            if (!SetProperty(ref _isMicOn, value)) return;
            OnPropertyChanged(nameof(MicLabel));
        }
    }

    public bool IsCameraOn
    {
        get => _isCameraOn;
        private set
        {
            if (!SetProperty(ref _isCameraOn, value)) return;
            OnPropertyChanged(nameof(CameraLabel));
            OnPropertyChanged(nameof(HasLocalVideo));
        }
    }

    public string MicLabel => IsMicOn ? "Tắt micro" : "Bật micro";
    public string CameraLabel => IsCameraOn ? "Tắt camera" : "Bật camera";

    public BitmapSource? LocalFrame
    {
        get => _localFrame;
        private set
        {
            if (!SetProperty(ref _localFrame, value)) return;
            OnPropertyChanged(nameof(HasLocalVideo));
        }
    }

    public bool HasLocalVideo => IsCameraOn && LocalFrame != null;

    /// <summary>Camera tren may nay (de chon). Chi co nghia sau khi cuoc goi bat dau.</summary>
    public List<CameraInfo> Cameras { get; private set; } = new();
    public bool HasMultipleCameras => Cameras.Count > 1;

    public ICommand ToggleMicCommand { get; }
    public ICommand ToggleCameraCommand { get; }
    public ICommand HangUpCommand { get; }

    // ----------------------------------------------------------------- BAO HIEU
    /// <summary>
    /// Nguoi goi: gui loi moi. Cuoc goi 1-1: may kia do chuong -> "ringing". Cuoc goi nhom: moi cac thanh vien dang online
    /// (neu nhom DANG co cuoc goi thi Server cho vao thang -> "ready").
    /// </summary>
    public async Task StartAsync()
    {
        await _chat.SendCallRequestAsync(new CallSignalDto
        {
            Action = CallActions.Invite,
            PeerUserId = IsGroupCall ? 0 : PeerUser.Id,
            GroupId = IsGroupCall ? PeerUser.GroupId : 0,
            GroupName = IsGroupCall ? PeerName : "",
            Video = IsVideoCall
        });

        // Du phong: Server quen / mat goi tin thi tu thoi sau 50 giay
        _ = Task.Delay(TimeSpan.FromSeconds(50)).ContinueWith(_ =>
            _ui.BeginInvoke(new Action(() => { if (Phase == CallPhase.Calling) Finish("Không ai trả lời.", true); })));
    }

    /// <summary>Nguoi nhan bam Nghe / Tham gia: Server se gui "ready" kem thong tin ket noi media.</summary>
    public async Task AcceptAsync()
    {
        if (Phase != CallPhase.IncomingRinging) return;
        Phase = CallPhase.Connecting;
        StatusText = "Đang kết nối...";
        await _chat.SendCallResponseAsync(new CallSignalDto { Action = CallActions.Accept, CallId = _callId });
    }

    public async Task DeclineAsync()
    {
        if (Phase != CallPhase.IncomingRinging) return;
        await _chat.SendCallResponseAsync(new CallSignalDto { Action = CallActions.Reject, CallId = _callId });
        Finish("Đã từ chối cuộc gọi.", false);
    }

    /// <summary>Cup may: huy khi dang do chuong, hoac roi cuoc goi dang dien ra.</summary>
    public async Task HangUpAsync()
    {
        if (Phase == CallPhase.Ended) return;

        if (Phase == CallPhase.IncomingRinging) { await DeclineAsync(); return; }

        // Nguoi goi bam huy ngay khi chua nhan duoc CallId tu Server: cho toi da 2 giay
        for (int i = 0; i < 20 && string.IsNullOrEmpty(_callId) && Phase == CallPhase.Calling; i++)
            await Task.Delay(100);

        bool wasActive = Phase == CallPhase.Active;
        if (!string.IsNullOrEmpty(_callId))
            await _chat.SendCallRequestAsync(new CallSignalDto { Action = CallActions.End, CallId = _callId });

        Finish(wasActive ? "Cuộc gọi đã kết thúc." : "Đã hủy cuộc gọi.", false);
    }

    /// <summary>Tin bao hieu tu Server (goi tu UI thread).</summary>
    public void OnSignal(CallSignalDto sig)
    {
        if (Phase == CallPhase.Ended) return;
        if (!string.IsNullOrEmpty(_callId) && !string.IsNullOrEmpty(sig.CallId) && sig.CallId != _callId) return;

        switch (sig.Action)
        {
            case CallActions.Ringing:
                _callId = sig.CallId;
                StatusText = IsGroupCall ? "Đang đổ chuông các thành viên..." : "Đang đổ chuông...";
                break;
            case CallActions.Busy: Finish(string.IsNullOrEmpty(sig.Message) ? "Người dùng đang bận." : sig.Message, false); break;
            case CallActions.Offline: Finish(string.IsNullOrEmpty(sig.Message) ? "Người dùng hiện không trực tuyến." : sig.Message, false); break;
            case CallActions.Reject: Finish("Cuộc gọi bị từ chối.", false); break;
            case CallActions.Timeout: Finish(string.IsNullOrEmpty(sig.Message) ? "Không ai trả lời." : sig.Message, false); break;
            case CallActions.Cancel: Finish("Cuộc gọi nhỡ.", false); break;
            case CallActions.Error: Finish(string.IsNullOrEmpty(sig.Message) ? "Không thực hiện được cuộc gọi." : sig.Message, false); break;
            case CallActions.End:
                Finish(string.IsNullOrEmpty(sig.Message) ? "Cuộc gọi đã kết thúc." : sig.Message, false);
                break;

            case CallActions.Ready:
                _callId = sig.CallId;
                foreach (var p in sig.Participants) AddParticipant(p.UserId, p.Name);
                _ = StartMediaAsync(sig);
                break;

            case CallActions.Joined:            // cuoc goi nhom: co nguoi vua vao
                AddParticipant(sig.ParticipantId, sig.ParticipantName);
                break;
            case CallActions.Left:              // cuoc goi nhom: co nguoi vua roi
                RemoveParticipant(sig.ParticipantId);
                break;
        }
    }

    /// <summary>Mat ket noi chinh toi Server.</summary>
    public void OnConnectionLost() => Finish("Mất kết nối tới máy chủ.", false);

    // -------------------------------------------------------------- NGUOI THAM GIA
    private void AddParticipant(int userId, string name)
    {
        if (userId <= 0 || _byId.ContainsKey(userId)) return;

        var p = new CallParticipantVM(_resolveUser(userId, string.IsNullOrEmpty(name) ? "Thành viên" : name));
        _byId[userId] = p;
        Participants.Add(p);
    }

    private void RemoveParticipant(int userId)
    {
        if (!_byId.TryRemove(userId, out var p)) return;
        Participants.Remove(p);
        _audio?.RemoveVoice(userId);
    }

    private void OnParticipantsChanged()
    {
        OnPropertyChanged(nameof(HasParticipants));
        OnPropertyChanged(nameof(GridColumns));
        OnPropertyChanged(nameof(HeaderText));
    }

    // ------------------------------------------------------------------- MEDIA
    private async Task StartMediaAsync(CallSignalDto sig)
    {
        Phase = CallPhase.Connecting;
        StatusText = "Đang kết nối...";

        try
        {
            var media = new MediaStreamClient();
            _media = media;
            media.AudioReceived += (sender, pcm) => _audio?.Play(sender, pcm);
            media.VideoReceived += OnRemoteVideo;
            media.Closed += reason => _ui.BeginInvoke(new Action(() => Finish(reason, true)));

            await media.ConnectAsync(App.Config.Host, sig.MediaPort,
                Guid.ParseExact(sig.CallId, "N"), Guid.ParseExact(sig.MediaToken, "N"));

            // ---- Am thanh ----
            var audio = new AudioService();
            _audio = audio;
            audio.FrameCaptured += pcm => _media?.SendAudio(pcm);
            audio.Muted = !IsMicOn;
            string? audioError = audio.Start();
            if (audioError != null) WarningText = audioError;

            // ---- Hinh anh ----
            Cameras = await Task.Run(CameraDevices.List);
            OnPropertyChanged(nameof(Cameras));
            OnPropertyChanged(nameof(HasMultipleCameras));

            var video = new VideoService();
            _video = video;
            video.FrameEncoded += jpeg => _media?.SendVideo(jpeg);
            video.LocalFrame += frame => _ui.BeginInvoke(new Action(() => LocalFrame = frame), DispatcherPriority.Render);
            video.Failed += msg => _ui.BeginInvoke(new Action(() =>
            {
                IsCameraOn = false;
                LocalFrame = null;
                WarningText = msg;
            }));

            if (IsVideoCall)
            {
                IsCameraOn = true;
                video.Start(UserSettings.Current.CameraMoniker);
            }

            if (Phase == CallPhase.Ended) return;     // bi ket thuc trong luc dang ket noi

            _activeSince = DateTime.UtcNow;
            Phase = CallPhase.Active;
            StatusText = "Đang trong cuộc gọi";
            UpdateDuration();
            _clock.Start();
            _videoWatch.Start();
        }
        catch (Exception ex)
        {
            if (Phase == CallPhase.Ended) return;
            await _chat.SendCallRequestAsync(new CallSignalDto { Action = CallActions.End, CallId = _callId });
            Finish("Không kết nối được máy chủ media (cổng " + sig.MediaPort + "): " + ex.Message, false);
        }
    }

    private void OnRemoteVideo(int senderId, byte[] jpeg)
    {
        if (!_byId.TryGetValue(senderId, out var p)) return;

        Interlocked.Exchange(ref p.Latest, jpeg);
        if (Interlocked.Exchange(ref p.Pending, 1) == 1) return;      // dang giai ma: chi giu khung MOI NHAT

        _ = Task.Run(() =>
        {
            try
            {
                byte[]? data;
                while ((data = Interlocked.Exchange(ref p.Latest, null)) != null)
                {
                    var frame = Decode(data);
                    if (frame == null) continue;
                    p.LastVideoUtc = DateTime.UtcNow;
                    _ui.BeginInvoke(new Action(() => { p.Frame = frame; p.HasVideo = true; }), DispatcherPriority.Render);
                }
            }
            finally { Interlocked.Exchange(ref p.Pending, 0); }
        });
    }

    private static BitmapSource? Decode(byte[] jpeg)
    {
        try
        {
            using var ms = new MemoryStream(jpeg);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    // ------------------------------------------------------------- MICRO / CAMERA
    private void ToggleMic()
    {
        IsMicOn = !IsMicOn;
        if (_audio != null) _audio.Muted = !IsMicOn;
    }

    private void ToggleCamera()
    {
        var video = _video;
        if (video == null || Phase != CallPhase.Active) return;

        if (IsCameraOn)
        {
            IsCameraOn = false;
            LocalFrame = null;
            video.Stop();
        }
        else
        {
            WarningText = "";
            IsCameraOn = true;
            video.Start(UserSettings.Current.CameraMoniker);
        }
    }

    /// <summary>Chon camera khac (luu lai cho lan sau); dang bat camera thi doi sang camera moi ngay.</summary>
    public void SelectCamera(CameraInfo camera)
    {
        UserSettings.Current.CameraMoniker = camera.Moniker;
        UserSettings.Current.Save();

        if (IsCameraOn && _video != null)
        {
            WarningText = "";
            _video.Start(camera.Moniker);              // Start tu dong dung camera cu truoc
        }
    }

    // --------------------------------------------------------------------- KET THUC
    private void UpdateDuration()
    {
        var t = DateTime.UtcNow - _activeSince;
        DurationText = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
    }

    /// <summary>Ket thuc phia nay. notifyServer: bao Server (dung khi loi ben minh, vd mat socket media).</summary>
    private void Finish(string message, bool notifyServer)
    {
        if (Phase == CallPhase.Ended) return;

        if (notifyServer && !string.IsNullOrEmpty(_callId))
            _ = _chat.SendCallRequestAsync(new CallSignalDto { Action = CallActions.End, CallId = _callId });

        Phase = CallPhase.Ended;
        StatusText = message;
        foreach (var p in Participants) p.HasVideo = false;
        IsCameraOn = false;
        _clock.Stop();
        _videoWatch.Stop();
        StopMedia();
        Ended?.Invoke(message);
    }

    private void StopMedia()
    {
        var media = _media; var audio = _audio; var video = _video;
        _media = null; _audio = null; _video = null;
        _ = Task.Run(() =>
        {
            try { video?.Dispose(); } catch { }
            try { audio?.Dispose(); } catch { }
            try { media?.Dispose(); } catch { }
        });
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _ring.Stop();
        _clock.Stop();
        _videoWatch.Stop();
        StopMedia();
    }
}
