namespace ChatSystem.Server.Core;

public sealed record BandwidthSample(DateTime Time, long UploadBytesPerSec, long DownloadBytesPerSec);

/// <summary>
/// Dem so byte gui/nhan (thread-safe). Moi giay phat 1 BandwidthSample
/// de Dashboard (LiveCharts) ve bieu do Upload/Download.
/// Upload = Server gui di, Download = Server nhan ve.
/// </summary>
public sealed class BandwidthMonitor : IDisposable
{
    private long _upTotal, _downTotal, _upWindow, _downWindow;
    private Timer? _timer;

    public event Action<BandwidthSample>? Sampled;

    public long TotalUploadBytes => Interlocked.Read(ref _upTotal);
    public long TotalDownloadBytes => Interlocked.Read(ref _downTotal);

    public void AddUpload(long bytes)
    {
        Interlocked.Add(ref _upTotal, bytes);
        Interlocked.Add(ref _upWindow, bytes);
    }

    public void AddDownload(long bytes)
    {
        Interlocked.Add(ref _downTotal, bytes);
        Interlocked.Add(ref _downWindow, bytes);
    }

    public void Start()
    {
        _timer ??= new Timer(_ => Tick(), null, 1000, 1000);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void Tick()
    {
        long up = Interlocked.Exchange(ref _upWindow, 0);
        long down = Interlocked.Exchange(ref _downWindow, 0);
        try { Sampled?.Invoke(new BandwidthSample(DateTime.Now, up, down)); } catch { }
    }

    public void Dispose() => Stop();
}