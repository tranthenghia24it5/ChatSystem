using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ChatSystem.Client.Models;
using ChatSystem.Client.ViewModels;

namespace ChatSystem.Client.Views;

public partial class MessageSearchWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly UserModel _peer;
    private readonly ObservableCollection<MessageSearchResult> _results = new();

    public MessageSearchWindow(MainViewModel vm, UserModel peer)
    {
        InitializeComponent();
        _vm = vm;
        _peer = peer;
        DataContext = peer;
        ResultsList.ItemsSource = _results;
        Loaded += (_, _) => KeywordBox.Focus();
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        string keyword = KeywordBox.Text.Trim();
        SearchButton.IsEnabled = false;
        StatusText.Text = "Đang tìm...";
        try
        {
            var matches = await _vm.SearchMessagesAsync(_peer, keyword);
            _results.Clear();
            foreach (var match in matches) _results.Add(match);
            StatusText.Text = matches.Count == 0 ? "Không tìm thấy tin nhắn phù hợp." : $"Tìm thấy {matches.Count} tin nhắn.";
        }
        finally
        {
            SearchButton.IsEnabled = true;
        }
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (ResultsList.SelectedItem is not MessageSearchResult result)
        {
            StatusText.Text = "Hãy chọn một tin nhắn trong kết quả.";
            return;
        }

        await _vm.OpenSearchResultAsync(_peer, result.Message.MessageId, KeywordBox.Text);
        DialogResult = true;
    }

    private void Result_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsList.SelectedItem is MessageSearchResult)
            Open_Click(sender, e);
    }

    private void Keyword_TextChanged(object sender, TextChangedEventArgs e)
        => SearchButton.IsEnabled = KeywordBox.Text.Trim().Length >= 2;
}
