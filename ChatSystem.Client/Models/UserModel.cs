using System;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using ChatSystem.Client.ViewModels;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Models;

/// <summary>
/// Nguoi dung / doan chat tren giao dien. Vua la 1 dong trong danh sach doan chat
/// (LastMessage, LastMessageTime, UnreadCount) vua la ban be trong thanh Online.
/// </summary>
public sealed class UserModel : ViewModelBase
{
    private static readonly Brush[] Palette = new[]
    {
        "#0084FF", "#44BEC7", "#FA3C4C", "#F5A300", "#D696BB",
        "#6699CC", "#13A10E", "#FF7E29", "#8E6BBE"
    }.Select(hex =>
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return (Brush)brush;
    }).ToArray();

    private string _displayName = "";
    private string _originalName = "";
    private string? _nickname;
    private string _lastMessage = "";
    private bool _isOnline;
    private bool _isTyping;
    private string _username = "";
    private DateTime? _lastMessageTime;
    private int _unreadCount;
    private int _memberCount;

    /// <summary>Nguoi dung: Id > 0. Nhom chat: Id = -GroupId (am, de khong bao gio trung Id nguoi dung).</summary>
    public int Id { get; init; }

    public bool IsGroup { get; init; }
    public int GroupId => IsGroup ? -Id : 0;
    public int OwnerId { get; set; }

    /// <summary>Vai tro cua MINH trong nhom (GroupRoles: 0 thanh vien, 1 quan tri vien, 2 truong nhom).</summary>
    public int MyRole { get; set; }
    public bool IsGroupAdmin => MyRole >= GroupRoles.Admin;
    public bool IsGroupOwner => MyRole >= GroupRoles.Owner;

    /// <summary>Nhom bat phe duyet: thanh vien thuong them ban phai cho quan tri vien duyet.</summary>
    public bool RequireApproval { get; set; }

    /// <summary>So yeu cau them thanh vien dang cho duyet (chi quan tri vien thay).</summary>
    public int PendingCount { get; set; }

    private string _typingName = "";

    /// <summary>Ten nguoi dang go trong nhom.</summary>
    public string TypingName
    {
        get => _typingName;
        set => SetProperty(ref _typingName, value);
    }

    public int MemberCount
    {
        get => _memberCount;
        set
        {
            if (!SetProperty(ref _memberCount, value)) return;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public string InfoTooltip => IsGroup ? "Thông tin nhóm" : "Đặt biệt danh";

    public string Username { get => _username; set => SetProperty(ref _username, value); }

    /// <summary>Doi phuong dang go (server day ve, tu tat sau ~4 giay).</summary>
    public bool IsTyping
    {
        get => _isTyping;
        set
        {
            if (!SetProperty(ref _isTyping, value)) return;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>Danh dau lan go gan nhat de bo qua bo hen gio cu.</summary>
    public int TypingStamp { get; set; }

    /// <summary>Ten that cua nguoi dung (DisplayName = biet danh neu co, nguoc lai la ten that).</summary>
    public string OriginalName { get => _originalName; set => SetProperty(ref _originalName, value); }

    /// <summary>Biet danh do CHINH MINH dat (chi minh thay); null = chua dat.</summary>
    public string? Nickname
    {
        get => _nickname;
        set
        {
            if (!SetProperty(ref _nickname, value)) return;
            OnPropertyChanged(nameof(HasNickname));
        }
    }

    public bool HasNickname => !string.IsNullOrEmpty(Nickname);

    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (!SetProperty(ref _displayName, value)) return;
            OnPropertyChanged(nameof(Initials));
            OnPropertyChanged(nameof(ShortName));
        }
    }

    public bool IsOnline
    {
        get => _isOnline;
        set
        {
            if (!SetProperty(ref _isOnline, value)) return;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public string LastMessage { get => _lastMessage; set => SetProperty(ref _lastMessage, value); }

    public DateTime? LastMessageTime
    {
        get => _lastMessageTime;
        set
        {
            if (!SetProperty(ref _lastMessageTime, value)) return;
            OnPropertyChanged(nameof(LastTimeText));
        }
    }

    public int UnreadCount
    {
        get => _unreadCount;
        set
        {
            if (!SetProperty(ref _unreadCount, value)) return;
            OnPropertyChanged(nameof(HasUnread));
        }
    }

    // ---- Thuoc tinh tinh toan cho giao dien ----
    public bool HasUnread => UnreadCount > 0;

    public Brush AvatarBrush => Palette[Math.Abs(Id) % Palette.Length];

    public string StatusText => IsGroup ? (IsTyping ? $"{TypingName} đang gõ..." : $"{MemberCount} thành viên")
        : IsTyping ? "Đang gõ..." : IsOnline ? "Đang hoạt động" : "Không hoạt động";

    /// <summary>Ten ngan (tu cuoi) hien duoi avatar o thanh Online.</summary>
    public string ShortName
    {
        get
        {
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? "" : parts[^1];
        }
    }

    /// <summary>Chu cai dau cua tu dau va tu cuoi (vd "Nguyen Van An" -> "NA").</summary>
    public string Initials
    {
        get
        {
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0][..1].ToUpper(CultureInfo.CurrentCulture);
            return (parts[0][..1] + parts[^1][..1]).ToUpper(CultureInfo.CurrentCulture);
        }
    }

    /// <summary>"5 phút", "3 giờ", "T4", "CN", hoac "dd/MM" giong danh sach Messenger.</summary>
    public string LastTimeText
    {
        get
        {
            if (LastMessageTime is not DateTime t) return "";
            TimeSpan ago = DateTime.Now - t;
            if (ago.TotalMinutes < 1) return "Vừa xong";
            if (ago.TotalMinutes < 60) return $"{(int)ago.TotalMinutes} phút";
            if (ago.TotalHours < 24) return $"{(int)ago.TotalHours} giờ";
            if (ago.TotalDays < 7)
                return t.DayOfWeek == DayOfWeek.Sunday ? "CN" : $"T{(int)t.DayOfWeek + 1}";
            return t.ToString("dd/MM");
        }
    }
}