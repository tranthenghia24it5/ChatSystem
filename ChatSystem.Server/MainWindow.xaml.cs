using System.ComponentModel;
using System.Windows;
using ChatSystem.Server.ViewModels;

namespace ChatSystem.Server;

public partial class MainWindow : Window
{
    private readonly ServerMainVM _vm = new();
    private bool _stopping;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    /// <summary>Dong cua so khi Server dang chay: dung Server (ngat ket noi, tra user ve Offline) roi moi dong.</summary>
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_vm.IsRunning || _stopping) return;

        e.Cancel = true;
        _stopping = true;
        await _vm.StopAsync();
        Close();
    }
}
