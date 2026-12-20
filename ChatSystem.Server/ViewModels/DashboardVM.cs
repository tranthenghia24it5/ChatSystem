using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using ChatSystem.Server.Core;
using ChatSystem.Server.Helpers;

namespace ChatSystem.Server.ViewModels;

/// <summary>Tong quan: so lieu he thong + bieu do bang thong Upload/Download theo thoi gian thuc.</summary>
public sealed class DashboardVM : ViewModelBase
{
    private const int MaxSamples = 60;

    private readonly DispatcherTimer _timer;
    private readonly List<BandwidthSample> _samples = new();
    private ServerRuntime? _rt;

    private string _totalUsers = "-";
    private string _onlineUsers = "0";
    private string _connections = "0";
    private string _totalGroups = "-";
    private string _totalFiles = "-";
    private string _fileCount = "";
    private string _activeCalls = "0";
    private string _callDetail = "";
    private string _uploadRate = "0 B/s";
    private string _downloadRate = "0 B/s";
    private string _totalTraffic = "";
    private IReadOnlyList<BandwidthSample> _chartSamples = Array.Empty<BandwidthSample>();

    public DashboardVM()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += async (_, _) => await RefreshStatsAsync();
    }

    public string TotalUsers { get => _totalUsers; private set => SetProperty(ref _totalUsers, value); }
    public string OnlineUsers { get => _onlineUsers; private set => SetProperty(ref _onlineUsers, value); }
    public string Connections { get => _connections; private set => SetProperty(ref _connections, value); }
    public string TotalGroups { get => _totalGroups; private set => SetProperty(ref _totalGroups, value); }
    public string TotalFiles { get => _totalFiles; private set => SetProperty(ref _totalFiles, value); }
    public string ActiveCalls { get => _activeCalls; private set => SetProperty(ref _activeCalls, value); }
    public string CallDetail { get => _callDetail; private set => SetProperty(ref _callDetail, value); }
    public string FileCount { get => _fileCount; private set => SetProperty(ref _fileCount, value); }
    public string UploadRate { get => _uploadRate; private set => SetProperty(ref _uploadRate, value); }
    public string DownloadRate { get => _downloadRate; private set => SetProperty(ref _downloadRate, value); }
    public string TotalTraffic { get => _totalTraffic; private set => SetProperty(ref _totalTraffic, value); }

    public IReadOnlyList<BandwidthSample> ChartSamples
    {
        get => _chartSamples;
        private set => SetProperty(ref _chartSamples, value);
    }

    public void Attach(ServerRuntime rt)
    {
        _rt = rt;
        _samples.Clear();
        ChartSamples = Array.Empty<BandwidthSample>();
        rt.Host.Bandwidth.Sampled += OnSampled;
        rt.Calls.Changed += OnCallsChanged;
        UpdateCalls(rt);
        _timer.Start();
        _ = RefreshStatsAsync();
    }

    public void Detach()
    {
        if (_rt != null)
        {
            _rt.Host.Bandwidth.Sampled -= OnSampled;
            _rt.Calls.Changed -= OnCallsChanged;
        }
        _rt = null;
        _timer.Stop();

        OnlineUsers = "0";
        Connections = "0";
        UploadRate = "0 B/s";
        DownloadRate = "0 B/s";
        ActiveCalls = "0";
        CallDetail = "";
    }

    private void OnCallsChanged()
        => Application.Current?.Dispatcher.InvokeAsync(() => { if (_rt != null) UpdateCalls(_rt); });

    private void UpdateCalls(ServerRuntime rt)
    {
        ActiveCalls = rt.Calls.ActiveCount.ToString();
        int ringing = rt.Calls.RingingCount;
        CallDetail = ringing > 0 ? $"{ringing} cuộc đang đổ chuông" : "Không có cuộc gọi chờ";
    }

    // BandwidthMonitor phat moi giay tren thread nen -> chuyen len UI thread
    private void OnSampled(BandwidthSample s)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            var rt = _rt;
            if (rt == null) return;

            _samples.Add(s);
            if (_samples.Count > MaxSamples) _samples.RemoveAt(0);
            ChartSamples = _samples.ToArray();

            UploadRate = ByteFormat.FormatRate(s.UploadBytesPerSec);
            DownloadRate = ByteFormat.FormatRate(s.DownloadBytesPerSec);
            TotalTraffic = $"Tổng đã gửi: {ByteFormat.FormatBytes(rt.Host.Bandwidth.TotalUploadBytes)}"
                         + $"   ·   Tổng đã nhận: {ByteFormat.FormatBytes(rt.Host.Bandwidth.TotalDownloadBytes)}";
            OnlineUsers = rt.Host.Sessions.OnlineUserCount.ToString();
            Connections = rt.Host.Sessions.ConnectionCount.ToString();
        });
    }

    private async System.Threading.Tasks.Task RefreshStatsAsync()
    {
        var rt = _rt;
        if (rt == null) return;

        try
        {
            var stats = await rt.Stats.GetAsync();
            if (_rt == null) return;

            TotalUsers = stats.TotalUsers.ToString();
            TotalGroups = stats.TotalGroups.ToString();
            TotalFiles = ByteFormat.FormatBytes(stats.TotalFileBytes);
            FileCount = $"{stats.TotalFileCount:N0} tệp · {stats.TotalImageCount:N0} ảnh";
            OnlineUsers = rt.Host.Sessions.OnlineUserCount.ToString();
            Connections = rt.Host.Sessions.ConnectionCount.ToString();
        }
        catch
        {
            // loi DB tam thoi: giu so cu
        }
    }
}
