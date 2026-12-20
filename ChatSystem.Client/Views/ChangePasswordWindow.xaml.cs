using System;
using System.Windows;
using ChatSystem.Client.Services;

namespace ChatSystem.Client.Views;

/// <summary>Doi mat khau: Client bam SHA256 ca mat khau cu va moi (cung quy uoc voi dang nhap), Server doi chieu mat khau cu.</summary>
public partial class ChangePasswordWindow : Window
{
    private readonly ChatService _chat;

    public ChangePasswordWindow(ChatService chat)
    {
        InitializeComponent();
        _chat = chat;
        Loaded += (_, _) => OldBox.Focus();
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        if (OldBox.Password.Length == 0) { ErrorText.Text = "Hãy nhập mật khẩu hiện tại."; return; }
        if (NewBox.Password.Length < 6) { ErrorText.Text = "Mật khẩu mới phải có ít nhất 6 ký tự."; return; }
        if (NewBox.Password != ConfirmBox.Password) { ErrorText.Text = "Hai lần nhập mật khẩu mới không khớp."; return; }

        SaveButton.IsEnabled = false;
        try
        {
            var res = await _chat.ChangePasswordAsync(OldBox.Password, NewBox.Password);
            if (!res.Success) { ErrorText.Text = res.Message; return; }

            MessageBox.Show(this, "Đã đổi mật khẩu. Lần đăng nhập sau hãy dùng mật khẩu mới.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex is TimeoutException ? "Máy chủ không phản hồi, vui lòng thử lại." : ex.Message;
        }
        finally { SaveButton.IsEnabled = true; }
    }
}
