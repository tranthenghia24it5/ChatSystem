using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ChatSystem.Client.ViewModels;

namespace ChatSystem.Client.Views;

/// <summary>Cua so cuoc goi: khung hinh, dong ho, bat / tat micro va camera, cup may.</summary>
public partial class CallWindow : Window
{
    private readonly CallVM _vm;

    public CallWindow(CallVM vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Title = (vm.IsGroupCall ? "Cuộc gọi nhóm " : "Cuộc gọi với ") + vm.PeerName;

        vm.Ended += OnEnded;
    }

    /// <summary>Menu chon camera: danh sach thieu bi co ten, dau tich o camera dang dung.</summary>
    private void CameraMenu_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        string? current = ChatSystem.Client.Services.UserSettings.Current.CameraMoniker;

        for (int i = 0; i < _vm.Cameras.Count; i++)
        {
            var camera = _vm.Cameras[i];
            bool selected = current == null ? i == 0 : camera.Moniker == current;
            var item = new MenuItem { Header = camera.Name, IsCheckable = true, IsChecked = selected, StaysOpenOnClick = false };
            item.Click += (_, _) => _vm.SelectCamera(camera);
            menu.Items.Add(item);
        }

        menu.PlacementTarget = sender as UIElement;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        menu.IsOpen = true;
    }

    /// <summary>Cuoc goi ket thuc: de nguoi dung doc ly do ~1,5 giay roi dong.</summary>
    private async void OnEnded(string message)
    {
        await Task.Delay(1500);
        if (IsLoaded) Close();
    }

    /// <summary>Dong cua so bang nut X = cup may.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        _vm.Ended -= OnEnded;
        if (!_vm.IsEnded) _ = _vm.HangUpAsync();
        base.OnClosing(e);
    }
}
