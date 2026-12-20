using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Server.Services;

/// <summary>
/// Chuan hoa anh dai dien: giai ma anh Client gui (kiem tra la anh that), cat vuong o giua,
/// thu ve 256x256 va nen lai JPEG chat luong 85. Khong tin du lieu Client: anh khong giai ma duoc bi tu choi.
/// </summary>
public static class AvatarProcessor
{
    public static byte[]? Normalize(byte[] input)
    {
        if (input.Length == 0 || input.Length > ProfileLimits.MaxAvatarUploadBytes) return null;

        try
        {
            using var ms = new MemoryStream(input);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];

            int w = frame.PixelWidth, h = frame.PixelHeight;
            if (w < 16 || h < 16 || (long)w * h > 40_000_000) return null;

            int side = Math.Min(w, h);
            BitmapSource cropped = new CroppedBitmap(frame, new Int32Rect((w - side) / 2, (h - side) / 2, side, side));

            double scale = (double)ProfileLimits.AvatarSize / side;
            if (scale < 1.0) cropped = new TransformedBitmap(cropped, new ScaleTransform(scale, scale));
            cropped = new FormatConvertedBitmap(cropped, PixelFormats.Bgr32, null, 0);

            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(cropped));
            using var output = new MemoryStream();
            encoder.Save(output);
            return output.ToArray();
        }
        catch
        {
            return null;
        }
    }
}
