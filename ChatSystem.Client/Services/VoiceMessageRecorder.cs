using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace ChatSystem.Client.Services;

public sealed class VoiceMessageRecorder : IDisposable
{
    private readonly object _gate = new();
    private readonly TaskCompletionSource _stopped =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _firstDataAvailable =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WaveInEvent? _input;
    private WaveFileWriter? _writer;
    private Timer? _maxDurationTimer;
    private Exception? _recordingError;
    private bool _stopRequested;
    private long _recordedBytes;

    public long RecordedBytes
    {
        get { lock (_gate) return _recordedBytes; }
    }

    public async Task<bool> WaitForFirstDataAsync(TimeSpan timeout)
    {
        lock (_gate)
            if (_recordedBytes > 0) return true;

        var completed = await Task.WhenAny(_firstDataAvailable.Task, Task.Delay(timeout)).ConfigureAwait(false);
        return completed == _firstDataAvailable.Task && await _firstDataAvailable.Task.ConfigureAwait(false);
    }

    public void Start(string path, TimeSpan maximumDuration)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _writer = new WaveFileWriter(path, new WaveFormat(16000, 16, 1));
        _input = new WaveInEvent
        {
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 50
        };
        _input.DataAvailable += OnDataAvailable;
        _input.RecordingStopped += OnRecordingStopped;

        try
        {
            _input.StartRecording();
            _maxDurationTimer = new Timer(_ => StopAtMaximumDuration(), null,
                maximumDuration, Timeout.InfiniteTimeSpan);
        }
        catch
        {
            _input.Dispose();
            _input = null;
            _writer.Dispose();
            _writer = null;
            throw;
        }
    }

    public async Task StopAsync()
    {
        WaveInEvent? inputToStop = null;
        lock (_gate)
        {
            if (_input != null && !_stopRequested)
            {
                _stopRequested = true;
                inputToStop = _input;
            }
        }

        if (inputToStop != null) RequestStop(inputToStop);
        await _stopped.Task.ConfigureAwait(false);
        if (_recordingError != null)
            throw new IOException("Không lưu được âm thanh từ micro.", _recordingError);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        WaveInEvent? inputToStop = null;
        lock (_gate)
        {
            if (_writer == null || e.BytesRecorded <= 0) return;
            try
            {
                _writer.Write(e.Buffer, 0, e.BytesRecorded);
                _recordedBytes += e.BytesRecorded;
                _firstDataAvailable.TrySetResult(true);
            }
            catch (Exception ex)
            {
                _recordingError = ex;
                if (!_stopRequested && _input != null)
                {
                    _stopRequested = true;
                    inputToStop = _input;
                }
            }
        }

        if (inputToStop != null) RequestStop(inputToStop);
    }

    private void RequestStop(WaveInEvent input)
    {
        try
        {
            input.StopRecording();
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_input, input)) return;
                _recordingError ??= ex;
                input.DataAvailable -= OnDataAvailable;
                input.RecordingStopped -= OnRecordingStopped;
                input.Dispose();
                _input = null;
                _writer?.Dispose();
                _writer = null;
            }
            _firstDataAvailable.TrySetResult(false);
            _stopped.TrySetResult();
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        lock (_gate)
        {
            _maxDurationTimer?.Dispose();
            _maxDurationTimer = null;
            _recordingError ??= e.Exception;
            try { _writer?.Dispose(); }
            catch (Exception ex) { _recordingError ??= ex; }
            _writer = null;

            try { _input?.Dispose(); }
            catch (Exception ex) { _recordingError ??= ex; }
            _input = null;
        }

        _firstDataAvailable.TrySetResult(false);
        _stopped.TrySetResult();
    }

    private void StopAtMaximumDuration()
    {
        WaveInEvent? inputToStop = null;
        lock (_gate)
        {
            if (_input != null && !_stopRequested)
            {
                _stopRequested = true;
                inputToStop = _input;
            }
        }

        if (inputToStop != null) RequestStop(inputToStop);
    }

    public void Dispose()
    {
        WaveInEvent? input;
        WaveFileWriter? writer;
        lock (_gate)
        {
            _maxDurationTimer?.Dispose();
            _maxDurationTimer = null;
            input = _input;
            writer = _writer;
            _input = null;
            _writer = null;
            if (input != null)
            {
                input.DataAvailable -= OnDataAvailable;
                input.RecordingStopped -= OnRecordingStopped;
            }
        }

        if (input != null)
        {
            try { input.StopRecording(); } catch (InvalidOperationException) { }
            input.Dispose();
        }
        writer?.Dispose();
    }
}
