using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Client.Models;
using ChatSystem.Client.Services;

namespace ChatSystem.Client.ViewModels;

/// <summary>Mot dong ket qua tim kiem. Relation: 0 chua ket ban, 1 da gui loi moi, 2 ho moi minh, 3 ban be.</summary>
public sealed class SearchResultItem : ViewModelBase
{
    private int _relation;

    public SearchResultItem(UserModel user, int relation)
    {
        User = user;
        _relation = relation;
    }

    public UserModel User { get; }

    public int Relation
    {
        get => _relation;
        set
        {
            if (!SetProperty(ref _relation, value)) return;
            OnPropertyChanged(nameof(ActionText));
            OnPropertyChanged(nameof(CanAct));
        }
    }

    public string ActionText => Relation switch
    {
        0 => "Kết bạn",
        1 => "Đã gửi lời mời",
        2 => "Chấp nhận",
        3 => "Bạn bè",
        _ => ""
    };

    public bool CanAct => Relation is 0 or 2;
}

public sealed class PendingRequestItem
{
    public PendingRequestItem(UserModel user) => User = user;
    public UserModel User { get; }
}

/// <summary>Cua so "Kết bạn": loi moi dang cho + tim nguoi dung de gui loi moi.</summary>
public sealed class FriendsViewModel : ViewModelBase, IDisposable
{
    private readonly ChatService _chat;
    private string _searchText = "";
    private string _statusMessage = "";
    private bool _statusIsError;
    private string _lastKeyword = "";

    public FriendsViewModel(ChatService chat, IEnumerable<string>? acceptedNames = null)
    {
        _chat = chat;

        PendingRequests.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasPending));
        AcceptedNotices.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNotices));
        if (acceptedNames != null)
            foreach (var name in acceptedNames) AcceptedNotices.Add(NoticeText(name));

        SearchCommand = new AsyncRelayCommand(SearchAsync);
        ActCommand = new RelayCommand(p =>
        {
            if (p is SearchResultItem item) _ = ActAsync(item);
        });
        AcceptCommand = new RelayCommand(p =>
        {
            if (p is PendingRequestItem item) _ = RespondAsync(item, true);
        });
        DeclineCommand = new RelayCommand(p =>
        {
            if (p is PendingRequestItem item) _ = RespondAsync(item, false);
        });

        _chat.FriendNotified += OnFriendNotified;
    }

    public ObservableCollection<PendingRequestItem> PendingRequests { get; } = new();
    public ObservableCollection<SearchResultItem> Results { get; } = new();
    public ObservableCollection<string> AcceptedNotices { get; } = new();

    public bool HasPending => PendingRequests.Count > 0;
    public bool HasNotices => AcceptedNotices.Count > 0;

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public AsyncRelayCommand SearchCommand { get; }
    public RelayCommand ActCommand { get; }
    public RelayCommand AcceptCommand { get; }
    public RelayCommand DeclineCommand { get; }

    public void Dispose() => _chat.FriendNotified -= OnFriendNotified;

    private static string NoticeText(string name) => name + " đã chấp nhận lời mời kết bạn của bạn.";

    private async Task AddAcceptedNoticeAsync(int userId)
    {
        try
        {
            var res = await _chat.GetFriendsAsync();
            var f = res.Friends.FirstOrDefault(x => x.UserId == userId);
            string name = f == null ? "Một người bạn mới"
                : string.IsNullOrWhiteSpace(f.Nickname) ? f.DisplayName : f.Nickname!;
            AcceptedNotices.Add(NoticeText(name));
        }
        catch
        {
            // Bo qua neu khong lay duoc danh sach ban.
        }
    }

    private void OnFriendNotified(ChatSystem.Shared.Dtos.FriendNotifyDto d)
    {
        if (d.Kind == "accepted") _ = AddAcceptedNoticeAsync(d.UserId);
        _ = LoadPendingAsync();
        if (_lastKeyword.Length > 0) _ = LoadResultsAsync(_lastKeyword);
    }

    // ------------------------------------------------------------ LOI MOI
    public async Task LoadPendingAsync()
    {
        try
        {
            var res = await _chat.GetFriendsAsync();
            if (!res.Success) return;

            PendingRequests.Clear();
            foreach (var p in res.PendingRequests)
            {
                PendingRequests.Add(new PendingRequestItem(new UserModel
                {
                    Id = p.UserId,
                    Username = p.Username,
                    DisplayName = p.DisplayName
                }));
            }
        }
        catch (Exception ex) { SetStatus(Describe(ex), true); }
    }

    private async Task RespondAsync(PendingRequestItem item, bool accept)
    {
        try
        {
            var r = await _chat.RespondFriendRequestAsync(item.User.Id, accept);
            SetStatus(r.Message, !r.Success);
            await LoadPendingAsync();
            if (_lastKeyword.Length > 0) await LoadResultsAsync(_lastKeyword);
        }
        catch (Exception ex) { SetStatus(Describe(ex), true); }
    }

    // ----------------------------------------------------------- TIM KIEM
    private async Task SearchAsync()
    {
        string keyword = SearchText.Trim();
        if (keyword.Length == 0)
        {
            SetStatus("Nhập tên đăng nhập hoặc tên hiển thị để tìm.", true);
            return;
        }

        _lastKeyword = keyword;
        SetStatus("Đang tìm...", false);
        if (await LoadResultsAsync(keyword))
            SetStatus(Results.Count == 0 ? "Không tìm thấy người dùng phù hợp." : "", false);
    }

    private async Task<bool> LoadResultsAsync(string keyword)
    {
        try
        {
            var res = await _chat.SearchUsersAsync(keyword);
            Results.Clear();
            if (!res.Success)
            {
                SetStatus(res.Message, true);
                return false;
            }

            foreach (var u in res.Users)
            {
                Results.Add(new SearchResultItem(new UserModel
                {
                    Id = u.UserId,
                    Username = u.Username,
                    DisplayName = u.DisplayName,
                    IsOnline = u.IsOnline
                }, u.Relation));
            }
            return true;
        }
        catch (Exception ex)
        {
            SetStatus(Describe(ex), true);
            return false;
        }
    }

    private async Task ActAsync(SearchResultItem item)
    {
        try
        {
            if (item.Relation == 0)
            {
                var r = await _chat.SendFriendRequestAsync(item.User.Id);
                SetStatus(r.Message, !r.Success);
            }
            else if (item.Relation == 2)
            {
                var r = await _chat.RespondFriendRequestAsync(item.User.Id, true);
                SetStatus(r.Message, !r.Success);
            }
            else return;

            if (_lastKeyword.Length > 0) await LoadResultsAsync(_lastKeyword);
            await LoadPendingAsync();
        }
        catch (Exception ex) { SetStatus(Describe(ex), true); }
    }

    // ------------------------------------------------------------- TIEN ICH
    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }

    private static string Describe(Exception ex) => ex switch
    {
        TimeoutException => "Máy chủ không phản hồi, vui lòng thử lại.",
        _ => ex.Message
    };
}