using System.Windows;

namespace ChatSystem.Client.Views;

public partial class GroupRenameWindow : Window
{
    public string GroupName { get; private set; } = "";

    public GroupRenameWindow(string currentName)
    {
        InitializeComponent();
        NameBox.Text = currentName;
        NameBox.SelectAll();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        GroupName = NameBox.Text.Trim();
        if (GroupName.Length == 0)
        {
            MessageBox.Show(this, "Tên nhóm không được để trống.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        DialogResult = true;
    }
}
