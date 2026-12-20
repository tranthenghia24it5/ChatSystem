using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChatSystem.Server.Core;
using ChatSystem.Server.Helpers;

namespace ChatSystem.Server.Controls;

/// <summary>Bieu do duong 60 giay gan nhat: Upload (xanh duong) va Download (xanh la). Tu doi thang do.</summary>
public partial class BandwidthChart : UserControl
{
    private const int MaxPoints = 60;
    private const double MinScaleBytesPerSecond = 10 * 1024;   // thang toi thieu 10 KB/s

    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
        nameof(Samples), typeof(IReadOnlyList<BandwidthSample>), typeof(BandwidthChart),
        new PropertyMetadata(null, (d, _) => ((BandwidthChart)d).Redraw()));

    public IReadOnlyList<BandwidthSample>? Samples
    {
        get => (IReadOnlyList<BandwidthSample>?)GetValue(SamplesProperty);
        set => SetValue(SamplesProperty, value);
    }

    public BandwidthChart()
    {
        InitializeComponent();
        PlotCanvas.SizeChanged += (_, _) => Redraw();
    }

    private void Redraw()
    {
        if (PlotCanvas == null) return;
        double w = PlotCanvas.ActualWidth;
        double h = PlotCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;

        var samples = Samples ?? Array.Empty<BandwidthSample>();

        double max = MinScaleBytesPerSecond;
        foreach (var s in samples)
            max = Math.Max(max, Math.Max(s.UploadBytesPerSec, s.DownloadBytesPerSec));
        max = NiceCeiling(max);

        MaxLabel.Text = ByteFormat.FormatRate((long)max);
        MidLabel.Text = ByteFormat.FormatRate((long)(max / 2));

        var upload = new PointCollection();
        var download = new PointCollection();
        int n = samples.Count;
        for (int i = 0; i < n; i++)
        {
            // mau moi nhat nam sat mep phai
            double x = w * (MaxPoints - n + i) / (MaxPoints - 1);
            upload.Add(new Point(x, h - h * samples[i].UploadBytesPerSec / max));
            download.Add(new Point(x, h - h * samples[i].DownloadBytesPerSec / max));
        }

        UploadLine.Points = upload;
        DownloadLine.Points = download;
    }

    /// <summary>Lam tron len 1, 2 hoac 5 nhan luy thua cua 10 (de nhan truc "tron").</summary>
    private static double NiceCeiling(double value)
    {
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        foreach (double step in new[] { 1.0, 2.0, 5.0 })
            if (value <= step * magnitude) return step * magnitude;
        return 10 * magnitude;
    }
}
