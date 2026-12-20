using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using ChatSystem.Server.Core;

namespace ChatSystem.Server.ViewModels;

/// <summary>Gui thong bao toi tat ca nguoi dung dang online (Client hien pop-up).</summary>
public sealed class BroadcastVM : ViewModelBase
{
    private ServerRuntime? _rt;
    private string _message = "";
    private string _statusMessage = "";
    private bool _statusIsError;

    public BroadcastVM()
    {
        SendCommand = new AsyncCommand(_ => SendAsync(), _ => _rt != null && _message.Trim().Length > 0);
    }

    public ObservableCollection<string> History { get; } = new();
    public AsyncCommand SendCommand { get; }

    public string Message
    {
        get => _message;
        set
        {
            if (!SetProperty(ref _message, value)) return;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public void Attach(ServerRuntime rt)
    {
        _rt = rt;
        SetStatus("", false);
        CommandManager.InvalidateRequerySuggested();
    }

    public void Detach()
    {
        _rt = null;
        SetStatus("Bật Server để gửi thông báo.", true);
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task SendAsync()
    {
        var rt = _rt;
        if (rt == null) return;

        string text = Message.Trim();
        if (text.Length == 0) return;
        if (text.Length > 1000) { SetStatus("Thông báo tối đa 1000 ký tự.", true); return; }

        int recipients = await rt.Admin.BroadcastAsync(text);
        History.Insert(0, $"[{DateTime.Now:HH:mm:ss}]  {text}   (tới {recipients} người dùng online)");
        Message = "";
        SetStatus($"Đã gửi tới {recipients} người dùng đang online.", false);
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}
