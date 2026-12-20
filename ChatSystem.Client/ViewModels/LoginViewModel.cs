using System.IO;
using System.Net.Sockets;
using ChatSystem.Client.Network;
using ChatSystem.Client.Services;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly AuthService _auth;
    private string _username = "", _password = "", _displayName = "", _statusMessage = "";
    private bool _isRegisterMode, _statusIsError;

    public event Action<AuthResponse>? LoginSucceeded;

    public LoginViewModel(AuthService auth)
    {
        _auth = auth;
        SubmitCommand = new AsyncRelayCommand(SubmitAsync);
        ToggleModeCommand = new AsyncRelayCommand(() =>
        {
            IsRegisterMode = !IsRegisterMode;
            SetStatus("", false);
            return Task.CompletedTask;
        });
    }

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public bool IsRegisterMode
    {
        get => _isRegisterMode;
        set
        {
            if (!SetProperty(ref _isRegisterMode, value)) return;
            OnPropertyChanged(nameof(TitleText));
            OnPropertyChanged(nameof(SubtitleText));
            OnPropertyChanged(nameof(SubmitText));
            OnPropertyChanged(nameof(ToggleText));
        }
    }

    public string TitleText => IsRegisterMode ? "Tạo tài khoản" : "Đăng nhập";
    public string SubtitleText => IsRegisterMode
        ? "Tạo tài khoản để kết nối và trò chuyện cùng mọi người."
        : "Đăng nhập để tiếp tục trò chuyện với bạn bè.";
    public string SubmitText => IsRegisterMode ? "Đăng ký" : "Đăng nhập";
    public string ToggleText => IsRegisterMode ? "Đã có tài khoản? Đăng nhập" : "Chưa có tài khoản? Đăng ký";

    public AsyncRelayCommand SubmitCommand { get; }
    public AsyncRelayCommand ToggleModeCommand { get; }

    private async Task SubmitAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrEmpty(Password))
        {
            SetStatus("Vui lòng nhập tên đăng nhập và mật khẩu.", true);
            return;
        }

        SetStatus("Đang xử lý...", false);
        try
        {
            if (IsRegisterMode)
            {
                var r = await _auth.RegisterAsync(Username.Trim(), Password, DisplayName.Trim());
                if (r.Success)
                {
                    IsRegisterMode = false;
                    Password = "";   // View se xoa PasswordBox
                    SetStatus("Đăng ký thành công! Hãy đăng nhập.", false);
                }
                else SetStatus(r.Message, true);
            }
            else
            {
                var r = await _auth.LoginAsync(Username.Trim(), Password);
                if (r.Success) LoginSucceeded?.Invoke(r);
                else SetStatus(r.Message, true);
            }
        }
        catch (ServerErrorException ex) { SetStatus(ex.Message, true); }
        catch (TimeoutException) { SetStatus("Máy chủ không phản hồi, vui lòng thử lại.", true); }
        catch (OperationCanceledException) { SetStatus("Kết nối quá thời gian. Kiểm tra địa chỉ máy chủ.", true); }
        catch (SocketException) { SetStatus("Không kết nối được tới máy chủ. Server đã chạy chưa?", true); }
        catch (IOException) { SetStatus("Mất kết nối tới máy chủ.", true); }
        catch (Exception ex) { SetStatus($"Lỗi: {ex.Message}", true); }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}