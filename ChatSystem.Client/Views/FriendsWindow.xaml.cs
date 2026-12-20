using System.Collections.Generic;
using System.Windows;
using ChatSystem.Client.Services;
using ChatSystem.Client.ViewModels;

namespace ChatSystem.Client.Views;

public partial class FriendsWindow : Window
{
    private readonly FriendsViewModel _vm;

    public FriendsWindow(ChatService chat, IEnumerable<string>? acceptedNames = null)
    {
        InitializeComponent();

        _vm = new FriendsViewModel(chat, acceptedNames);
        DataContext = _vm;

        Loaded += async (_, _) => await _vm.LoadPendingAsync();
        Closed += (_, _) => _vm.Dispose();
    }
}