using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;

namespace ChatSystem.Server.ViewModels;

/// <summary>Kiem duyet noi dung: quan ly danh sach tu cam (Server thay bang *** khi tin nhan di qua).</summary>
public sealed class ModerationVM : ViewModelBase
{
    private ServerRuntime? _rt;
    private string _newWord = "";
    private string _statusMessage = "";
    private bool _statusIsError;

    public ModerationVM()
    {
        AddCommand = new AsyncCommand(_ => AddAsync(), _ => _rt != null);
        RemoveCommand = new AsyncCommand(RemoveAsync, p => p is BlacklistWord && _rt != null);
        Words.CollectionChanged += (_, _) => OnPropertyChanged(nameof(WordCountText));
    }

    public ObservableCollection<BlacklistWord> Words { get; } = new();
    public AsyncCommand AddCommand { get; }
    public AsyncCommand RemoveCommand { get; }

    public string NewWord { get => _newWord; set => SetProperty(ref _newWord, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }
    public string WordCountText => $"Danh sách từ cấm ({Words.Count})";

    public void Attach(ServerRuntime rt)
    {
        _rt = rt;
        _ = ReloadAsync();
    }

    public void Detach()
    {
        _rt = null;
        Words.Clear();
        SetStatus("", false);
    }

    private async Task ReloadAsync()
    {
        var rt = _rt;
        if (rt == null) return;
        try
        {
            var list = await rt.Admin.GetWordsAsync();
            Words.Clear();
            foreach (var w in list) Words.Add(w);
        }
        catch (Exception ex) { SetStatus("Không tải được danh sách: " + ex.Message, true); }
    }

    private async Task AddAsync()
    {
        var rt = _rt;
        if (rt == null) return;

        string word = NewWord.Trim();
        if (word.Length == 0) { SetStatus("Nhập từ cần cấm.", true); return; }
        if (word.Length > 100) { SetStatus("Từ cấm tối đa 100 ký tự.", true); return; }

        bool added = await rt.Admin.AddWordAsync(word);
        if (added)
        {
            NewWord = "";
            SetStatus($"Đã thêm \"{word}\". Tin nhắn chứa từ này sẽ hiện là ***.", false);
            await ReloadAsync();
        }
        else SetStatus($"Từ \"{word}\" đã có trong danh sách.", true);
    }

    private async Task RemoveAsync(object? parameter)
    {
        if (parameter is not BlacklistWord word || _rt == null) return;
        await _rt.Admin.RemoveWordAsync(word);
        SetStatus($"Đã xóa \"{word.Word}\" khỏi danh sách cấm.", false);
        await ReloadAsync();
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}
