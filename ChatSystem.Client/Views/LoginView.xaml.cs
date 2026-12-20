using System.Windows;
using ChatSystem.Client.Services;
using ChatSystem.Client.ViewModels;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Views;

public partial class LoginView : Window
{
    private readonly LoginViewModel _vm;

    public LoginView()
    {
        InitializeComponent();

        _vm = new LoginViewModel(new AuthService(App.Client, App.Config));
        DataContext = _vm;

        _vm.LoginSucceeded += OnLoginSucceeded;

        // ViewModel dat Password = "" (sau khi dang ky) -> xoa o nhap mat khau
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LoginViewModel.Password)
                && _vm.Password.Length == 0 && PasswordBox.Password.Length > 0)
                PasswordBox.Clear();
        };
    }

    // PasswordBox khong binding duoc (bao mat) nen chuyen thu cong sang ViewModel
    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        => _vm.Password = PasswordBox.Password;

    private void OnLoginSucceeded(AuthResponse r)
    {
        // Truyen thong tin tai khoan vao man hinh chinh (MainWindow tu dat tieu de)
        var main = new MainWindow(r);
        main.Show();
        Close();
    }
}