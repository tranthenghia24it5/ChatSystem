using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ChatSystem.Client.Services;
using Microsoft.Win32;

namespace ChatSystem.Client.Views;

/// <summary>
/// Chon vung anh dai dien: keo de di chuyen, cuon chuot / thanh truot de phong to (1x - 4x), vong tron la phan se thanh anh.
/// Khung 320x320; zoom 1x la vua khit canh ngan cua anh nen anh luon phu kin khung (khong bao gio lo nen den).
/// Ket qua: ResultJpeg = vung vuong da chon, 256x256, JPEG.
/// </summary>
public partial class AvatarCropWindow : Window
{
    private const double View = 320;
    private const double MaxZoom = 4;

    private readonly BitmapSource _source;
    private readonly double _baseScale;      // View / min(w, h)
    private double _zoom = 1;
    private double _ox, _oy;                 // goc tren trai cua anh so voi khung (px)
    private Point _dragStart;
    private double _dragOx, _dragOy;
    private bool _dragging;
    private bool _settingSlider;

    public byte[]? ResultJpeg { get; private set; }

    private AvatarCropWindow(BitmapSource source, string title)
    {
        InitializeComponent();
        _source = source;
        _baseScale = View / Math.Min(source.PixelWidth, source.PixelHeight);
        TitleText.Text = title;
        Title = title;

        Photo.Source = source;
        _ox = (View - source.PixelWidth * _baseScale) / 2;     // can anh vao giua
        _oy = (View - source.PixelHeight * _baseScale) / 2;
        Apply();
    }

    /// <summary>Hop thoai chon tep -> cong cu cat. Tra ve JPEG 256x256, hoac null neu nguoi dung huy / anh loi.</summary>
    public static byte[]? ChooseAndCrop(Window owner, string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.bmp;*.gif|Tất cả tệp|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(owner) != true) return null;

        BitmapSource source;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.UriSource = new Uri(dialog.FileName);
            bmp.EndInit();
            bmp.Freeze();
            if (bmp.PixelWidth < 16 || bmp.PixelHeight < 16) throw new InvalidOperationException("Ảnh quá nhỏ.");
            source = bmp;
        }
        catch (Exception)
        {
            MessageBox.Show(owner, "Không đọc được ảnh này, hãy chọn ảnh khác.", "Chat System",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        var window = new AvatarCropWindow(source, title) { Owner = owner };
        return window.ShowDialog() == true ? window.ResultJpeg : null;
    }

    // ----------------------------------------------------------------- TOAN HOC
    private double Scale => _baseScale * _zoom;

    /// <summary>Giu anh phu kin khung: goc tren trai khong duoc vuot qua 0 va khong de ho mep duoi / phai.</summary>
    private void Apply()
    {
        double w = _source.PixelWidth * Scale, h = _source.PixelHeight * Scale;
        _ox = Math.Min(0, Math.Max(View - w, _ox));
        _oy = Math.Min(0, Math.Max(View - h, _oy));

        Photo.Width = w;
        Photo.Height = h;
        Canvas.SetLeft(Photo, _ox);
        Canvas.SetTop(Photo, _oy);
    }

    /// <summary>Phong to / thu nho quanh TAM khung: diem dang nam o giua khung giu nguyen vi tri.</summary>
    private void SetZoom(double zoom)
    {
        zoom = Math.Min(MaxZoom, Math.Max(1, zoom));
        double old = Scale;
        double c = View / 2;
        double px = (c - _ox) / old, py = (c - _oy) / old;     // diem (toa do anh goc) dang o tam khung

        _zoom = zoom;
        double s = Scale;
        _ox = c - px * s;
        _oy = c - py * s;
        Apply();

        _settingSlider = true;
        ZoomSlider.Value = _zoom;
        _settingSlider = false;
    }

    // ----------------------------------------------------------------- CHUOT
    private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _dragStart = e.GetPosition(Viewport);
        _dragOx = _ox;
        _dragOy = _oy;
        Viewport.CaptureMouse();
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var p = e.GetPosition(Viewport);
        _ox = _dragOx + (p.X - _dragStart.X);
        _oy = _dragOy + (p.Y - _dragStart.Y);
        Apply();
    }

    private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        Viewport.ReleaseMouseCapture();
    }

    private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
        => SetZoom(_zoom * (e.Delta > 0 ? 1.12 : 1 / 1.12));

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_settingSlider && IsLoaded) SetZoom(e.NewValue);
    }

    // ------------------------------------------------------------------ KET QUA
    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        double s = Scale;
        int w = _source.PixelWidth, h = _source.PixelHeight;

        int size = (int)Math.Round(View / s);
        size = Math.Max(16, Math.Min(size, Math.Min(w, h)));
        int x = Math.Max(0, Math.Min(w - size, (int)Math.Round(-_ox / s)));
        int y = Math.Max(0, Math.Min(h - size, (int)Math.Round(-_oy / s)));

        ResultJpeg = AvatarService.EncodeCrop(_source, new Int32Rect(x, y, size, size));
        if (ResultJpeg == null)
        {
            MessageBox.Show(this, "Không xử lý được ảnh này.", "Chat System", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
