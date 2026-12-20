using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Server.Services;

public sealed record ProcessedImage(byte[] Jpeg, int Width, int Height);

/// <summary>
/// Chuan hoa anh bai viet: giai ma (kiem tra la anh that), thu nho de canh dai nhat toi da 960 px,
/// nen lai JPEG chat luong 82 (khong phong to anh nho). Khong tin du lieu Client.
/// </summary>
public static class PostImageProcessor
{
    public static ProcessedImage? Normalize(byte[]? input)
    {
        if (input == null || input.Length == 0 || input.Length > PostLimits.MaxImageUploadBytes) return null;

        try
        {
            using var ms = new MemoryStream(input);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];

            int w = frame.PixelWidth, h = frame.PixelHeight;
            if (w < 8 || h < 8 || (long)w * h > 60_000_000) return null;

            int longest = Math.Max(w, h);
            if (longest > PostLimits.MaxImageSide)
            {
                double scale = (double)PostLimits.MaxImageSide / longest;
                frame = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
            }
            frame = new FormatConvertedBitmap(frame, PixelFormats.Bgr32, null, 0);

            var encoder = new JpegBitmapEncoder { QualityLevel = 82 };
            encoder.Frames.Add(BitmapFrame.Create(frame));
            using var output = new MemoryStream();
            encoder.Save(output);
            return new ProcessedImage(output.ToArray(), frame.PixelWidth, frame.PixelHeight);
        }
        catch
        {
            return null;
        }
    }
}
