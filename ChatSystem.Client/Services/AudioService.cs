using System;
using System.Collections.Generic;
using ChatSystem.Shared.Dtos;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace ChatSystem.Client.Services;

/// <summary>
/// Am thanh cuoc goi bang NAudio, ho tro nhieu nguoi noi cung luc (cuoc goi nhom).
///  Ghi: WaveInEvent PCM 16 kHz / 16-bit / mono, moi khung 20 ms -> khu vong (EchoCanceller) -> su kien FrameCaptured.
///  Phat: moi nguoi gui co 1 BufferedWaveProvider ngan rieng, tat ca duoc tron bang MixingSampleProvider roi ra loa
///        (WaveOutEvent do tre thap). Bo dem cua moi nguoi vuot ~240 ms thi xoa de khong bi tre dan.
/// Chinh tieng dang dua ra loa duoc cap cho bo khu vong lam tin hieu tham chieu.
/// </summary>
public sealed class AudioService : IDisposable
{
    private const double MaxBufferedMs = 240;

    private readonly object _voiceLock = new();
    private readonly Dictionary<int, Voice> _voices = new();
    private readonly EchoCanceller _aec = new();
    private readonly WaveFormat _pcm = new(CallAudio.SampleRate, CallAudio.Bits, CallAudio.Channels);

    private MixingSampleProvider? _mixer;
    private WaveInEvent? _in;
    private WaveOutEvent? _out;
    private float[] _samples = new float[2048];

    private sealed class Voice
    {
        public BufferedWaveProvider Buffer { get; init; } = null!;
        public ISampleProvider Sample { get; init; } = null!;
    }

    /// <summary>Khung PCM vua ghi (da khu vong, thread nen). Khong phat khi dang tat micro.</summary>
    public event Action<byte[]>? FrameCaptured;

    public bool Muted { get; set; }

    /// <summary>Bat / tat khu vong (mac dinh bat).</summary>
    public bool EchoCancellation { get; set; } = true;

    /// <summary>Mo loa va micro. Tra ve thong bao loi (null neu ok): thieu micro khong lam hong ca cuoc goi.</summary>
    public string? Start()
    {
        string? error = null;

        try
        {
            _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(CallAudio.SampleRate, CallAudio.Channels))
            {
                ReadFully = true                                   // luon phat (im lang neu chua ai noi) de dong ho loa chay lien tuc
            };
            var tap = new TapSampleProvider(_mixer, _aec.PushFar);
            _out = new WaveOutEvent { DesiredLatency = 80 };
            _out.Init(new SampleToWaveProvider16(tap));
            _out.Play();
        }
        catch (Exception ex)
        {
            error = "Không mở được loa: " + ex.Message;
        }

        try
        {
            _in = new WaveInEvent { WaveFormat = _pcm, BufferMilliseconds = CallAudio.FrameMs };
            _in.DataAvailable += OnData;
            _in.StartRecording();
        }
        catch (Exception ex)
        {
            _in?.Dispose();
            _in = null;
            error = (error == null ? "" : error + " ") + "Không tìm thấy micro (" + ex.Message + ").";
        }

        return error;
    }

    private void OnData(object? sender, WaveInEventArgs e)
    {
        int n = e.BytesRecorded / 2;
        if (n == 0) return;

        if (_samples.Length < n) _samples = new float[n];
        for (int i = 0; i < n; i++) _samples[i] = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f;

        bool hasVoices;
        lock (_voiceLock) hasVoices = _voices.Count > 0;
        if (EchoCancellation && hasVoices) _aec.Process(_samples, n);       // luon xu ly (ke ca dang tat micro) de bo loc khong lech

        if (Muted) return;

        var frame = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            int v = (int)MathF.Round(_samples[i] * 32768f);
            if (v > short.MaxValue) v = short.MaxValue; else if (v < short.MinValue) v = short.MinValue;
            frame[i * 2] = (byte)(v & 0xFF);
            frame[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        FrameCaptured?.Invoke(frame);
    }

    /// <summary>Phat 1 khung PCM nhan tu 1 nguoi (moi nguoi 1 bo dem, cac nguoi duoc tron lai).</summary>
    public void Play(int senderId, byte[] pcm)
    {
        Voice? voice;
        lock (_voiceLock)
        {
            if (!_voices.TryGetValue(senderId, out voice))
            {
                var buffer = new BufferedWaveProvider(_pcm)
                {
                    BufferDuration = TimeSpan.FromMilliseconds(400),
                    DiscardOnBufferOverflow = true
                };
                voice = new Voice { Buffer = buffer, Sample = buffer.ToSampleProvider() };
                _voices[senderId] = voice;
                _mixer?.AddMixerInput(voice.Sample);
            }
        }

        if (voice.Buffer.BufferedDuration.TotalMilliseconds > MaxBufferedMs)
            voice.Buffer.ClearBuffer();                                     // giu do tre thap: bo phan tich tre

        voice.Buffer.AddSamples(pcm, 0, pcm.Length);
    }

    /// <summary>Nguoi nay roi cuoc goi: ngung tron tieng cua ho.</summary>
    public void RemoveVoice(int senderId)
    {
        lock (_voiceLock)
        {
            if (!_voices.Remove(senderId, out var voice)) return;
            _mixer?.RemoveMixerInput(voice.Sample);
        }
    }

    public void Dispose()
    {
        try { if (_in != null) { _in.DataAvailable -= OnData; _in.StopRecording(); _in.Dispose(); } } catch { }
        try { _out?.Stop(); _out?.Dispose(); } catch { }
        _in = null;
        _out = null;
        _mixer = null;
        lock (_voiceLock) _voices.Clear();
    }

    /// <summary>Boc quanh bo tron: moi lan loa doc mau thi dua ban sao cho bo khu vong (tin hieu tham chieu).</summary>
    private sealed class TapSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private readonly Action<float[], int, int> _tap;

        public TapSampleProvider(ISampleProvider source, Action<float[], int, int> tap)
        {
            _source = source;
            _tap = tap;
        }

        public WaveFormat WaveFormat => _source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            int n = _source.Read(buffer, offset, count);
            if (n > 0) _tap(buffer, offset, n);
            return n;
        }
    }
}
