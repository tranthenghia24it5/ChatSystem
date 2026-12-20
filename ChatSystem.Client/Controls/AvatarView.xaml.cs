using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChatSystem.Client.Models;
using ChatSystem.Client.Services;

namespace ChatSystem.Client.Controls;

/// <summary>Avatar tron (anh dai dien neu co, khong thi chu cai dau) kem cham xanh Online. Size = duong kinh.</summary>
public partial class AvatarView : UserControl
{
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(AvatarView),
        new PropertyMetadata(40.0, (d, _) => ((AvatarView)d).ApplySize()));

    public static readonly DependencyProperty ShowOnlineDotProperty = DependencyProperty.Register(
        nameof(ShowOnlineDot), typeof(bool), typeof(AvatarView),
        new PropertyMetadata(true, (d, e) =>
        {
            var self = (AvatarView)d;
            if (self.DotHost != null)
                self.DotHost.Visibility = (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;
        }));

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public bool ShowOnlineDot
    {
        get => (bool)GetValue(ShowOnlineDotProperty);
        set => SetValue(ShowOnlineDotProperty, value);
    }

    private int _userId;

    public AvatarView()
    {
        InitializeComponent();
        ApplySize();
        DataContextChanged += (_, _) => Refresh();
        Loaded += (_, _) =>
        {
            var service = AvatarService.Instance;
            if (service != null) { service.Updated -= OnAvatarUpdated; service.Updated += OnAvatarUpdated; }
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            if (AvatarService.Instance is { } service) service.Updated -= OnAvatarUpdated;
        };
    }

    /// <summary>Nguoi dung (Id > 0) va nhom (Id am) deu co the co anh dai dien; khoa tra anh chinh la UserModel.Id.</summary>
    private void Refresh()
    {
        _userId = DataContext is UserModel { Id: not 0 } user ? user.Id : 0;
        ShowPhoto();
        if (_userId != 0) AvatarService.Instance?.Request(_userId);
    }

    private void OnAvatarUpdated(int userId)
    {
        if (userId == _userId) ShowPhoto();
    }

    private void ShowPhoto()
    {
        var image = _userId != 0 ? AvatarService.Instance?.Get(_userId) : null;
        if (image == null)
        {
            PhotoEllipse.Visibility = Visibility.Collapsed;
            InitialsText.Visibility = Visibility.Visible;
            return;
        }

        PhotoEllipse.Fill = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        PhotoEllipse.Visibility = Visibility.Visible;
        InitialsText.Visibility = Visibility.Collapsed;
    }

    private void ApplySize()
    {
        if (Container == null) return;
        Container.Width = Container.Height = Size;
        InitialsText.FontSize = Math.Max(10, Size * 0.4);
        Dot.Width = Dot.Height = Math.Max(10, Size * 0.28);
    }
}