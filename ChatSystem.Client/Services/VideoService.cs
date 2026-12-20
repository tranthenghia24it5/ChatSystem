using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AForge.Video;
using AForge.Video.DirectShow;
using ChatSystem.Shared.Dtos;
using Drawing = System.Drawing;
using DrawingImaging = System.Drawing.Imaging;

namespace ChatSystem.Client.Services;

public sealed record CameraInfo(string Name, string Moniker);

/// <summary>Danh sach camera (thiet bi DirectShow) kem ten de nguoi dung chon.</summary>
public static class CameraDevices
{
    public static List<CameraInfo> List()
    {
        var result = new List<CameraInfo>();
        try
        {
            var devices = new FilterInfoCollection(FilterCategory.VideoInputDevice);
            foreach (FilterInfo info in devices)
                result.Add(new CameraInfo(info.Name, info.MonikerString));
        }
        catch
        {
            // khong liet ke duoc: coi nhu khong co camera
        }
        return result;
    }
}

/// <summary>
/// Webcam bang AForge.Video.DirectShow: chon camera theo ten, can giua theo ti le 4:3, thu nho ve 320x240 va nen JPEG
/// (chat luong 60) khoang 12 khung/giay. Moi khung phat 2 su kien: FrameEncoded (JPEG de gui) va LocalFrame (anh xem
/// truoc cua minh). Su kien phat tren luong cua camera (noi nhan tu marshal len UI neu can).
/// </summary>
public sealed class VideoService : IDisposable
{
    private static readonly DrawingImaging.ImageCodecInfo JpegCodec =
        DrawingImaging.ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == DrawingImaging.ImageFormat.Jpeg.Guid);

    private VideoCaptureDevice? _device;
    private long _lastFrameTicks;

    /// <summary>1 anh JPEG da nen.</summary>
    public event Action<byte[]>? FrameEncoded;

    /// <summary>Anh xem truoc cua chinh minh (BitmapSource da Freeze nen dung duoc tren UI thread).</summary>
    public event Action<BitmapSource>? LocalFrame;

    /// <summary>Khong mo duoc camera / camera bi rut ra.</summary>
    public event Action<string>? Failed;

    public bool IsRunning => _device is { IsRunning: true };

    /// <summary>Bat camera co Moniker nay (null / khong thay thi dung camera dau tien).</summary>
    public void Start(string? moniker)
    {
        Stop();
        try
        {
            var devices = CameraDevices.List();
            if (devices.Count == 0) { Failed?.Invoke("Không tìm thấy camera nào."); return; }

            var info = devices.FirstOrDefault(d => d.Moniker == moniker) ?? devices[0];
            var device = new VideoCaptureDevice(info.Moniker);

            // do phan giai nho nhat >= 320x240 de nhe CPU
            var caps = device.VideoCapabilities;
            if (caps is { Length: > 0 })
            {
                static int Area(VideoCapabilities c) => c.FrameSize.Width * c.FrameSize.Height;
                device.VideoResolution = caps
                    .Where(c => c.FrameSize.Width >= CallVideo.Width && c.FrameSize.Height >= CallVideo.Height)
                    .OrderBy(Area).FirstOrDefault() ?? caps.OrderByDescending(Area).First();
            }

            device.NewFrame += OnNewFrame;
            device.VideoSourceError += (_, e) => Failed?.Invoke("Lỗi camera: " + e.Description);
            _device = device;
            _lastFrameTicks = 0;
            device.Start();
        }
        catch (Exception ex)
        {
            Failed?.Invoke("Không mở được camera: " + ex.Message);
        }
    }

    public void Stop()
    {
        var device = Interlocked.Exchange(ref _device, null);
        if (device == null) return;

        device.NewFrame -= OnNewFrame;
        try { device.SignalToStop(); } catch { }
        _ = Task.Run(() => { try { device.WaitForStop(); } catch { } });
    }

    private void OnNewFrame(object sender, NewFrameEventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastFrameTicks != 0 && (now - _lastFrameTicks) * 1000.0 / Stopwatch.Frequency < 1000.0 / CallVideo.FramesPerSecond)
            return;                                                  // camera 30 fps -> ~12 fps
        _lastFrameTicks = now;

        try
        {
            using var small = Render(e.Frame);
            FrameEncoded?.Invoke(EncodeJpeg(small));
            LocalFrame?.Invoke(ToBitmapSource(small));
        }
        catch
        {
            // bo qua khung loi
        }
    }

    /// <summary>Can giua theo ti le 4:3 roi thu ve 320x240 (khong bi meo hinh khi camera 16:9).</summary>
    private static Drawing.Bitmap Render(Drawing.Bitmap source)
    {
        int w = source.Width, h = source.Height;
        int cropW = w, cropH = h;
        if (w * 3 > h * 4) cropW = h * 4 / 3; else cropH = w * 3 / 4;

        var target = new Drawing.Bitmap(CallVideo.Width, CallVideo.Height, DrawingImaging.PixelFormat.Format24bppRgb);
        using var g = Drawing.Graphics.FromImage(target);
        g.InterpolationMode = Drawing.Drawing2D.InterpolationMode.Bilinear;
        g.DrawImage(source,
            new Drawing.Rectangle(0, 0, target.Width, target.Height),
            new Drawing.Rectangle((w - cropW) / 2, (h - cropH) / 2, cropW, cropH),
            Drawing.GraphicsUnit.Pixel);
        return target;
    }

    private static byte[] EncodeJpeg(Drawing.Bitmap bitmap)
    {
        using var parameters = new DrawingImaging.EncoderParameters(1);
        parameters.Param[0] = new DrawingImaging.EncoderParameter(DrawingImaging.Encoder.Quality, (long)CallVideo.JpegQuality);
        using var ms = new MemoryStream();
        bitmap.Save(ms, JpegCodec, parameters);
        return ms.ToArray();
    }

    private static BitmapSource ToBitmapSource(Drawing.Bitmap bitmap)
    {
        var rect = new Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(rect, DrawingImaging.ImageLockMode.ReadOnly, DrawingImaging.PixelFormat.Format24bppRgb);
        try
        {
            var source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgr24, null,
                data.Scan0, data.Stride * bitmap.Height, data.Stride);
            source.Freeze();
            return source;
        }
        finally { bitmap.UnlockBits(data); }
    }

    public void Dispose() => Stop();
}
