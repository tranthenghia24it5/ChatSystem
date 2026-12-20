using System.Windows;

namespace ChatSystem.Client.Views;

/// <summary>Cua so pop-up hien thong bao toan he thong do Admin gui.</summary>
public partial class SystemNoticeWindow : Window
{
    public SystemNoticeWindow(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Close();
}
