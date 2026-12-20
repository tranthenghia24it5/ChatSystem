using System;
using NAudio.Wave;

namespace ChatSystem.Client.Services;

public sealed class VoiceMessagePlaybackService : IDisposable
{
    private readonly object _gate = new();

    private sealed class Playback
    {
        public long Id { get; init; }
        public AudioFileReader Reader { get; init; } = null!;
        public WaveOutEvent Output { get; init; } = null!;
    }

    private Playback? _current;
    private long _nextId;

    public event Action<long>? PlaybackStopped;

    public long Play(string path)
    {
        Stop();

        var reader = new AudioFileReader(path);
        var output = new WaveOutEvent();
        var playback = new Playback { Id = ++_nextId, Reader = reader, Output = output };
        output.PlaybackStopped += (_, _) => OnPlaybackStopped(playback);

        try
        {
            output.Init(reader);
            lock (_gate) _current = playback;
            output.Play();
            return playback.Id;
        }
        catch
        {
            lock (_gate)
            {
                if (ReferenceEquals(_current, playback)) _current = null;
            }
            output.Dispose();
            reader.Dispose();
            throw;
        }
    }

    public void Stop()
    {
        Playback? playback;
        lock (_gate)
        {
            playback = _current;
            _current = null;
        }
        if (playback == null) return;

        try
        {
            playback.Output.Stop();
        }
        catch
        {
            playback.Output.Dispose();
            playback.Reader.Dispose();
            throw;
        }
    }

    private void OnPlaybackStopped(Playback playback)
    {
        playback.Output.Dispose();
        playback.Reader.Dispose();
        lock (_gate)
        {
            if (!ReferenceEquals(_current, playback)) return;
            _current = null;
        }

        PlaybackStopped?.Invoke(playback.Id);
    }

    public void Dispose()
    {
        Stop();
    }
}
