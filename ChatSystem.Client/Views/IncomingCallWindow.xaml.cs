using System;
using System.ComponentModel;
using System.Windows;
using ChatSystem.Client.ViewModels;

namespace ChatSystem.Client.Views;

/// <summary>Hop thoai cuoc goi den: Nghe / Tu choi. Dong cua so bang X = tu choi.</summary>
public partial class IncomingCallWindow : Window
{
    private readonly CallVM _vm;
    private bool _decided;

    /// <summary>Nguoi dung bam Nghe (cua so da dong; noi tao co the mo CallWindow).</summary>
    public event Action? AcceptRequested;

    public IncomingCallWindow(CallVM vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        _decided = true;
        AcceptRequested?.Invoke();
        Close();
    }

    private void Decline_Click(object sender, RoutedEventArgs e)
    {
        _decided = true;
        _ = _vm.DeclineAsync();
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_decided && !_vm.IsEnded) _ = _vm.DeclineAsync();        // dong bang X = tu choi
        base.OnClosing(e);
    }
}
