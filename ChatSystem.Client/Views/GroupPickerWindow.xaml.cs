using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ChatSystem.Client.Models;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Views;

/// <summary>Chon ban be (kem o nhap ten nhom khi tao nhom moi) -> dung de Tao nhom va Them thanh vien.</summary>
public partial class GroupPickerWindow : Window
{
    public sealed class PickItem
    {
        public PickItem(UserModel user) => User = user;
        public UserModel User { get; }
        public string Name => User.DisplayName;
        public string Subtitle => User.IsGroup ? $"{User.MemberCount} thành viên" : "@" + User.Username;
        public bool IsChecked { get; set; }
    }

    private readonly bool _askName;
    private readonly List<PickItem> _items;
    private readonly ICollectionView _view;

    public string GroupName { get; private set; } = "";
    public List<int> SelectedIds { get; private set; } = new();

    public GroupPickerWindow(string title, string confirmText, IEnumerable<UserModel> candidates, bool askName)
    {
        InitializeComponent();
        _askName = askName;
        _items = candidates.Select(u => new PickItem(u)).ToList();

        Title = title;
        TitleText.Text = title;
        OkButton.Content = confirmText;
        HintText.Text = askName
            ? $"Chọn bạn bè để thêm vào nhóm (tối đa {GroupLimits.MaxMembers - 1} người)."
            : _items.Any(item => item.User.IsGroup) ? "Chọn các đoạn chat nhận tin nhắn chuyển tiếp."
            : "Chọn bạn bè để thêm vào nhóm.";
        NameBox.Visibility = askName ? Visibility.Visible : Visibility.Collapsed;

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = o => o is PickItem i && Matches(i, SearchBox.Text.Trim());
        FriendList.ItemsSource = _view;

        Loaded += (_, _) => { if (askName) NameBox.Focus(); else SearchBox.Focus(); };
    }

    private static bool Matches(PickItem i, string key)
        => key.Length == 0
           || i.Name.Contains(key, StringComparison.OrdinalIgnoreCase)
           || i.User.Username.Contains(key, StringComparison.OrdinalIgnoreCase);

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => _view?.Refresh();

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (_askName && name.Length == 0)
        {
            MessageBox.Show(this, "Hãy đặt tên cho nhóm.", "Chat System", MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        var ids = _items.Where(i => i.IsChecked).Select(i => i.User.Id).ToList();   // gom ca nguoi dang bi loc an
        if (ids.Count == 0)
        {
            MessageBox.Show(this, "Hãy chọn ít nhất một người bạn.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        GroupName = name;
        SelectedIds = ids;
        DialogResult = true;
    }
}
