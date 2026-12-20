using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Services;

public sealed record PreparedImage(byte[] Jpeg, BitmapSource Preview);

public static class ImageTools
{
    /// <summary>
    /// Doc anh nguoi dung chon cho BAI VIET: thu nho de canh dai nhat toi da 960 px va nen JPEG (~100-400 KB).
    /// Tra ve anh nen + ban xem truoc; null neu khong doc duoc anh.
    /// </summary>
    public static PreparedImage? PrepareForPost(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();

            BitmapSource source = bmp;
            int longest = Math.Max(bmp.PixelWidth, bmp.PixelHeight);
            if (longest < 8) return null;
            if (longest > PostLimits.MaxImageSide)
            {
                double scale = (double)PostLimits.MaxImageSide / longest;
                source = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            }
            source = new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);

            var encoder = new JpegBitmapEncoder { QualityLevel = 82 };
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            byte[] jpeg = ms.ToArray();

            var preview = new BitmapImage();
            using var pms = new MemoryStream(jpeg);
            preview.BeginInit();
            preview.CacheOption = BitmapCacheOption.OnLoad;
            preview.StreamSource = pms;
            preview.EndInit();
            preview.Freeze();
            return new PreparedImage(jpeg, preview);
        }
        catch { return null; }
    }
}
