using System.Windows;

namespace ChatSystem.Client.Views;

/// <summary>Hop thoai dat biet danh. Nickname = "" nghia la xoa biet danh.</summary>
public partial class NicknameWindow : Window
{
    /// <summary>Ket qua khi DialogResult = true (da cat khoang trang; rong = xoa).</summary>
    public string Nickname { get; private set; } = "";

    public NicknameWindow(string realName, string? currentNickname)
    {
        InitializeComponent();

        TitleText.Text = "Biệt danh cho " + realName;
        NicknameBox.Text = currentNickname ?? "";
        ResetButton.IsEnabled = !string.IsNullOrEmpty(currentNickname);

        Loaded += (_, _) =>
        {
            NicknameBox.Focus();
            NicknameBox.SelectAll();
        };
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Nickname = NicknameBox.Text.Trim();
        DialogResult = true;
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        Nickname = "";
        DialogResult = true;
    }
}
