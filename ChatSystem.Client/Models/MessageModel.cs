using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ChatSystem.Client.Helpers;
using ChatSystem.Client.ViewModels;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Models;

public enum MessageStatus { Sending, Sent, Delivered, Seen, Failed }

/// <summary>Mot tin nhan trong khung chat. IsMe = true: bong bong xanh ben phai.</summary>
public sealed class MessageModel : ViewModelBase
{
    public const string RecalledText = "Tin nhắn đã bị thu hồi";

    private long _id;
    private string _text = "";
    private MessageStatus _status = MessageStatus.Sent;
    private bool _showStatus;
    private bool _showAvatar;
    private bool _isRecalled;
    private int _myReaction;
    private List<ReactionItemDto> _reactions = new();
    private bool _isReactionPickerOpen;
    private bool _isMenuOpen;
    private bool _showSenderName;
    private bool _canRecallOthers;
    private string? _translatedText;
    private string _translationNote = "";
    private bool _translationVisible;
    private bool _translationFailed;
    private bool _isTranslating;
    private bool _sameLanguage;
    private FileAttachmentDto? _attachment;
    private string? _localPath;
    private BitmapSource? _imageSource;
    private bool _isTransferring;
    private double _transferProgress;
    private string _transferText = "";
    private long _transferTotal;
    private string? _transferError;
    private bool _isVoicePlaying;
    private string _highlightedKeyword = "";

    public MessageModel()
    {
        OpenReactionPickerCommand = new RelayCommand(_ => IsReactionPickerOpen = true);
        OpenMenuCommand = new RelayCommand(_ => IsMenuOpen = true);
    }

    /// <summary>Id tren Server. Tin vua gui co Id am (tam) cho den khi Server xac nhan.</summary>
    public long Id
    {
        get => _id;
        set
        {
            if (!SetProperty(ref _id, value)) return;
            if (value > 0 && IsMe && IsTransferring) EndTransfer();   // Server da luu xong tep minh gui
            OnPropertyChanged(nameof(CanReact));
            OnPropertyChanged(nameof(CanRecall));
            OnPropertyChanged(nameof(CanTranslate));
        }
    }

    /// <summary>Ma tam do Client tao de doi chieu ack tu Server.</summary>
    public string? TempId { get; init; }

    public DateTime SentAt { get; init; } = DateTime.Now;
    public bool IsMe { get; init; }

    /// <summary>Tin trong nhom chat: an thanh hanh dong (thu hoi / reaction / dich) vi nhom chua ho tro.</summary>
    public bool IsGroupMessage { get; init; }

    public long? ReplyToMessageId { get; init; }
    public string ReplyToText { get; init; } = "";
    public string ReplyToSenderName { get; init; } = "";
    public bool IsForwarded { get; init; }
    public string ForwardedFromSenderName { get; init; } = "";
    public bool HasReply => ReplyToMessageId.HasValue;
    public string ReplySummary => $"{ReplyToSenderName}: {ReplyToText}";
    public string ForwardLabel => string.IsNullOrWhiteSpace(ForwardedFromSenderName)
        ? "Đã chuyển tiếp"
        : $"Đã chuyển tiếp từ {ForwardedFromSenderName}";

    /// <summary>Ten nguoi gui (chi dung trong nhom).</summary>
    public string SenderName { get; init; } = "";

    /// <summary>Hien ten nguoi gui o dau moi cum tin lien tiep cua cung 1 nguoi (nhom).</summary>
    public bool ShowSenderName { get => _showSenderName; set => SetProperty(ref _showSenderName, value); }

    /// <summary>ChatMessageTypes; file va tin thoai chua JSON FileAttachmentDto.</summary>
    public int Type { get; init; }
    public bool IsSticker => Type == ChatMessageTypes.Sticker;
    public bool IsVoiceMessage => Type == ChatMessageTypes.VoiceMessage;

    /// <summary>Nguoi gui (dung de ve avatar nho ben canh tin nhan nhan duoc).</summary>
    public UserModel? Sender { get; init; }

    public string Text
    {
        get => _text;
        set
        {
            if (!SetProperty(ref _text, value)) return;
            OnPropertyChanged(nameof(DisplayText));
            OnPropertyChanged(nameof(CanTranslate));
        }
    }

    public string HighlightedKeyword
    {
        get => _highlightedKeyword;
        set => SetProperty(ref _highlightedKeyword, value ?? "");
    }

    // ------------------------------------------------------------ THU HOI
    /// <summary>true: hai ben deu chi thay "Tin nhan da bi thu hoi".</summary>
    public bool IsRecalled
    {
        get => _isRecalled;
        set
        {
            if (!SetProperty(ref _isRecalled, value)) return;
            OnPropertyChanged(nameof(DisplayText));
            OnPropertyChanged(nameof(ShowAsSticker));
            OnPropertyChanged(nameof(CanReact));
            OnPropertyChanged(nameof(CanRecall));
            OnPropertyChanged(nameof(CanTranslate));
            OnPropertyChanged(nameof(ShowAttachment));
            OnPropertyChanged(nameof(ShowTranslationBox));
            OnPropertyChanged(nameof(HasTranslatedText));
            OnPropertyChanged(nameof(HasReactions));
        }
    }

    /// <summary>Noi dung hien tren bong bong: chu, hinh sticker (emoji lon) hoac dong thu hoi.</summary>
    public string DisplayText => IsRecalled ? RecalledText
        : IsCallLog ? CallLogText
        : IsVoiceMessage ? "Tin nhắn thoại"
        : IsAttachment ? (Attachment?.Name ?? "[Tệp đính kèm]")
        : IsSticker ? StickerCatalog.GlyphOf(Text) : Text;

    /// <summary>Sticker thi khong co nen bong bong (tin thu hoi luon ve dang bong bong vien).</summary>
    public bool ShowAsSticker => IsSticker && !IsRecalled;

    /// <summary>Chi tin MINH gui, da len Server va chua thu hoi.</summary>
    public bool CanRecall => (IsMe || CanRecallOthers) && !IsRecalled && !IsCallLog && Id > 0;

    /// <summary>Quan tri vien nhom duoc thu hoi tin cua thanh vien khac.</summary>
    public bool CanRecallOthers
    {
        get => _canRecallOthers;
        set
        {
            if (!SetProperty(ref _canRecallOthers, value)) return;
            OnPropertyChanged(nameof(CanRecall));
        }
    }
    public bool CanReact => !IsRecalled && !IsCallLog && Id > 0;
    public bool CanReply => !IsRecalled && !IsCallLog && Id > 0;
    public bool CanForward => !IsRecalled && !IsCallLog && Id > 0;

    // --------------------------------------------------- NHAT KY CUOC GOI
    /// <summary>Dong "Cuoc goi thoai · 05:23" / "Cuoc goi nho" do Server tao khi cuoc goi ket thuc (khong phai bong bong chat).</summary>
    public bool IsCallLog => Type == ChatMessageTypes.CallLog;

    private string _callLogText = "";
    private bool _callLogMissed;
    private string _callLogGlyph = "\uE717";

    public string CallLogText { get => _callLogText; private set => SetProperty(ref _callLogText, value); }

    /// <summary>Cuoc goi nho (nguoi nhan khong nghe duoc): hien mau do.</summary>
    public bool CallLogMissed { get => _callLogMissed; private set => SetProperty(ref _callLogMissed, value); }

    /// <summary>Bieu tuong dien thoai / may quay (font Segoe MDL2).</summary>
    public string CallLogGlyph { get => _callLogGlyph; private set => SetProperty(ref _callLogGlyph, value); }

    /// <summary>viewerIsCaller: minh la nguoi khoi xuong cuoc goi (nguoi gui tin) -> cach dien dat khac voi nguoi nhan.</summary>
    public void SetCallLog(CallLogDto log, bool viewerIsCaller)
    {
        CallLogText = CallLogFormatter.Describe(log, viewerIsCaller);
        CallLogMissed = CallLogFormatter.IsMissedFor(log, viewerIsCaller);
        CallLogGlyph = log.Video ? "\uE714" : "\uE717";
        OnPropertyChanged(nameof(DisplayText));
    }

    // ------------------------------------------------------- TEP / ANH DINH KEM
    private const double MaxImageSide = 260;

    private static readonly string[] SafeToOpen =
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv", ".zip",
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".mp3", ".mp4"
    };

    /// <summary>Tin anh hoac tep (Text la JSON FileAttachmentDto, da giai ma vao Attachment).</summary>
    public bool IsAttachment => Type == ChatMessageTypes.Image || Type == ChatMessageTypes.File
        || Type == ChatMessageTypes.VoiceMessage;

    /// <summary>Tin thu hoi thi chi con dong "Tin nhan da bi thu hoi", khong hien tep nua.</summary>
    public bool ShowAttachment => IsAttachment && !IsRecalled;
    public bool IsImageAttachment => Type == ChatMessageTypes.Image;
    public bool IsFileAttachment => Type == ChatMessageTypes.File;

    public FileAttachmentDto? Attachment
    {
        get => _attachment;
        set
        {
            if (!SetProperty(ref _attachment, value)) return;
            OnPropertyChanged(nameof(FileName));
            OnPropertyChanged(nameof(FileSizeText));
            OnPropertyChanged(nameof(VoiceDurationText));
            OnPropertyChanged(nameof(ImageDisplayWidth));
            OnPropertyChanged(nameof(ImageDisplayHeight));
            OnPropertyChanged(nameof(DisplayText));
        }
    }

    public string FileName => Attachment?.Name ?? "";
    public string FileSizeText => FormatBytes(Attachment?.Size ?? 0);
    public string VoiceDurationText
    {
        get
        {
            if (!IsVoiceMessage || !string.Equals(Attachment?.Mime, "audio/wav", StringComparison.OrdinalIgnoreCase))
                return "Tin nhắn thoại";
            long seconds = Math.Max(0, ((Attachment?.Size ?? 44) - 44) / 32000);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }

    public bool IsVoicePlaying
    {
        get => _isVoicePlaying;
        set
        {
            if (!SetProperty(ref _isVoicePlaying, value)) return;
            OnPropertyChanged(nameof(VoicePlaybackGlyph));
        }
    }

    public string VoicePlaybackGlyph => IsVoicePlaying ? "\uE769" : "\uE768";

    /// <summary>Duong dan tren may nay (tep minh gui, hoac tep da tai ve). null = chua co.</summary>
    public string? LocalPath
    {
        get => _localPath;
        set
        {
            if (!SetProperty(ref _localPath, value)) return;
            OnPropertyChanged(nameof(HasLocalFile));
            OnPropertyChanged(nameof(AttachmentActionText));
        }
    }

    public bool HasLocalFile => !string.IsNullOrEmpty(_localPath) && File.Exists(_localPath);

    /// <summary>Tep co mo thang bang ung dung mac dinh duoc khong (tep thuc thi thi chi hien trong thu muc).</summary>
    public bool CanOpenDirectly
        => IsImageAttachment || SafeToOpen.Contains(Path.GetExtension(FileName), StringComparer.OrdinalIgnoreCase);

    public string AttachmentActionText => HasLocalFile ? (CanOpenDirectly ? "Mở" : "Hiện trong thư mục") : "Tải về";

    /// <summary>Anh xem truoc trong khung chat (anh thu nho 360px, hoac chinh anh vua chon khi dang gui).</summary>
    public BitmapSource? ImageSource
    {
        get => _imageSource;
        set
        {
            if (!SetProperty(ref _imageSource, value)) return;
            OnPropertyChanged(nameof(HasImage));
        }
    }

    public bool HasImage => _imageSource != null;

    /// <summary>Khung xem truoc giu dung ti le ngay ca khi anh chua tai xong (khong bi nhay layout).</summary>
    public double ImageDisplayWidth => DisplaySize().W;
    public double ImageDisplayHeight => DisplaySize().H;

    private (double W, double H) DisplaySize()
    {
        int w = Attachment?.Width ?? 0, h = Attachment?.Height ?? 0;
        if (w <= 0 || h <= 0) return (200, 150);
        double scale = Math.Min(1.0, MaxImageSide / Math.Max(w, h));
        return (Math.Max(60, Math.Round(w * scale)), Math.Max(60, Math.Round(h * scale)));
    }

    // ---- Thanh tien trinh (gui di / tai ve) ----
    public bool IsTransferring { get => _isTransferring; private set => SetProperty(ref _isTransferring, value); }
    public double TransferProgress { get => _transferProgress; private set => SetProperty(ref _transferProgress, value); }
    public string TransferText { get => _transferText; private set => SetProperty(ref _transferText, value); }
    public string? TransferError
    {
        get => _transferError;
        private set
        {
            if (!SetProperty(ref _transferError, value)) return;
            OnPropertyChanged(nameof(HasTransferError));
        }
    }
    public bool HasTransferError => !string.IsNullOrEmpty(_transferError);

    public void BeginTransfer(long total)
    {
        _transferTotal = Math.Max(1, total);
        TransferError = null;
        TransferProgress = 0;
        TransferText = "0%";
        IsTransferring = true;
    }

    public void ReportProgress(long done)
    {
        if (!IsTransferring) return;
        double pct = Math.Min(100.0, done * 100.0 / _transferTotal);
        TransferProgress = pct;
        TransferText = $"{FormatBytes(done)} / {FormatBytes(_transferTotal)} · {pct:0}%";
    }

    /// <summary>Da day het byte len Server, cho Server luu tep va xac nhan.</summary>
    public void MarkProcessing()
    {
        TransferProgress = 100;
        TransferText = "Đang xử lý...";
    }

    public void EndTransfer(string? error = null)
    {
        IsTransferring = false;
        TransferError = error;
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        double v = bytes / 1024.0;
        if (v < 1024) return v.ToString("0.#") + " KB";
        v /= 1024;
        if (v < 1024) return v.ToString("0.#") + " MB";
        return (v / 1024).ToString("0.##") + " GB";
    }

    public ICommand? OpenAttachmentCommand { get; set; }
    public ICommand? PlayVoiceMessageCommand { get; set; }

    // -------------------------------------------------------------- DICH
    /// <summary>
    /// Nut "Dich" chi hien o tin chu NHAN duoc, da len Server, chua thu hoi, co chu de dich
    /// va (khi ngon ngu dich la tieng Viet) KHONG phai tieng Viet.
    /// </summary>
    public bool CanTranslate => !IsMe && !IsRecalled && !IsSticker && !IsAttachment && !IsCallLog && Id > 0 && !_sameLanguage
        && LanguageDetector.ShouldOfferTranslation(Text, skipVietnamese: TargetIsVietnamese);

    private static bool TargetIsVietnamese
        => App.Config.TranslateLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase);

    /// <summary>Ban dich (null = chua dich). Bam nut lan sau chi an / hien lai, khong goi Server nua.</summary>
    public string? TranslatedText => _translatedText;

    /// <summary>Dong phu: "Đã dịch từ EN" hoac thong bao loi.</summary>
    public string TranslationNote => _translationNote;

    public bool TranslationFailed => _translationFailed;

    public bool IsTranslating
    {
        get => _isTranslating;
        private set
        {
            if (!SetProperty(ref _isTranslating, value)) return;
            OnPropertyChanged(nameof(TranslateButtonText));
        }
    }

    public bool TranslationVisible => _translationVisible;

    public bool HasTranslatedText => !IsRecalled && _translationVisible && _translatedText != null;
    public bool ShowTranslationBox => !IsRecalled && (_translationFailed || _sameLanguage || HasTranslatedText);

    public string TranslateButtonText
        => IsTranslating ? "Đang dịch..."
         : _translationFailed ? "Thử dịch lại"
         : _translatedText == null ? "Dịch"
         : _translationVisible ? "Ẩn bản dịch" : "Xem bản dịch";

    public bool HasTranslation => _translatedText != null;

    public void SetTranslating() { IsTranslating = true; }

    public void SetTranslation(string text, string note)
    {
        _translatedText = text;
        _translationNote = note;
        _translationFailed = false;
        _translationVisible = true;
        IsTranslating = false;
        RaiseTranslationChanged();
    }

    /// <summary>Server bao tin da bang ngon ngu cua minh: giu 1 dong ghi chu, bo nut "Dich".</summary>
    public void MarkSameLanguage(string note)
    {
        _sameLanguage = true;
        _translationNote = note;
        _translationFailed = false;
        IsTranslating = false;
        OnPropertyChanged(nameof(CanTranslate));
        RaiseTranslationChanged();
    }

    public void SetTranslationError(string message)
    {
        _translationNote = message;
        _translationFailed = true;
        IsTranslating = false;
        RaiseTranslationChanged();
    }

    public void ToggleTranslation()
    {
        _translationVisible = !_translationVisible;
        RaiseTranslationChanged();
    }

    private void RaiseTranslationChanged()
    {
        OnPropertyChanged(nameof(TranslatedText));
        OnPropertyChanged(nameof(TranslationNote));
        OnPropertyChanged(nameof(TranslationFailed));
        OnPropertyChanged(nameof(TranslationVisible));
        OnPropertyChanged(nameof(HasTranslatedText));
        OnPropertyChanged(nameof(ShowTranslationBox));
        OnPropertyChanged(nameof(TranslateButtonText));
    }

    // ----------------------------------------------------------- REACTION
    /// <summary>Cam xuc cua chinh minh tren tin nay (0 = chua tha).</summary>
    public int MyReaction
    {
        get => _myReaction;
        private set => SetProperty(ref _myReaction, value);
    }

    public bool HasReactions => !IsRecalled && _reactions.Count > 0;

    /// <summary>Vd "👍❤️ 3": toi da 3 loai pho bien nhat, kem TONG so luot.</summary>
    public string ReactionSummary
    {
        get
        {
            if (_reactions.Count == 0) return "";
            var top = _reactions.GroupBy(r => r.Type)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Take(3).Select(g => ReactionCatalog.GlyphOf(g.Key));
            return string.Concat(top) + " " + _reactions.Count;
        }
    }

    /// <summary>Chi tiet tung loai: "👍 1   ❤️ 2".</summary>
    public string ReactionTooltip
        => string.Join("   ", _reactions.GroupBy(r => r.Type).OrderBy(g => g.Key)
            .Select(g => ReactionCatalog.GlyphOf(g.Key) + " " + g.Count()));

    /// <summary>Thay toan bo danh sach reaction bang trang thai moi nhat tu Server.</summary>
    public void SetReactions(IEnumerable<ReactionItemDto>? items, int myUserId)
    {
        _reactions = items?.ToList() ?? new List<ReactionItemDto>();
        MyReaction = _reactions.FirstOrDefault(r => r.UserId == myUserId)?.Type ?? ReactionTypes.None;
        OnPropertyChanged(nameof(HasReactions));
        OnPropertyChanged(nameof(ReactionSummary));
        OnPropertyChanged(nameof(ReactionTooltip));
    }

    // ------------------------------------- THANH HANH DONG KHI RE CHUOT
    public bool IsReactionPickerOpen
    {
        get => _isReactionPickerOpen;
        set => SetProperty(ref _isReactionPickerOpen, value);
    }

    public bool IsMenuOpen
    {
        get => _isMenuOpen;
        set => SetProperty(ref _isMenuOpen, value);
    }

    public ICommand OpenReactionPickerCommand { get; }
    public ICommand OpenMenuCommand { get; }

    /// <summary>MainViewModel gan khi tao tin. ReactCommand: CommandParameter = loai cam xuc (1..6).</summary>
    public ICommand? ReactCommand { get; set; }
    public ICommand? RecallCommand { get; set; }
    public ICommand? DeleteCommand { get; set; }
    public ICommand? TranslateCommand { get; set; }
    public ICommand? ReplyCommand { get; set; }
    public ICommand? ForwardCommand { get; set; }

    // -------------------------------------------------------------------
    public MessageStatus Status
    {
        get => _status;
        set
        {
            if (!SetProperty(ref _status, value)) return;
            if (value == MessageStatus.Failed && IsTransferring) EndTransfer();
            OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>Chi tin gui CUOI CUNG moi hien "Đã gửi / Đã xem".</summary>
    public bool ShowStatus { get => _showStatus; set => SetProperty(ref _showStatus, value); }

    /// <summary>Chi tin cuoi cua mot cum lien tiep moi hien avatar nguoi gui.</summary>
    public bool ShowAvatar { get => _showAvatar; set => SetProperty(ref _showAvatar, value); }

    public string StatusText => Status switch
    {
        MessageStatus.Sending => "Đang gửi...",
        MessageStatus.Sent => "Đã gửi",
        MessageStatus.Delivered => "Đã nhận",
        MessageStatus.Seen => "Đã xem",
        MessageStatus.Failed => "Gửi thất bại",
        _ => ""
    };

    public string TimeText => SentAt.ToString("HH:mm - dd/MM/yyyy");
}
