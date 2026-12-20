using System;
using System.Numerics;
using System.Threading;

namespace ChatSystem.Client.Services;

/// <summary>
/// Khu vong (acoustic echo cancellation) cho cuoc goi, tu cai dat (khong can thu vien ngoai), 16 kHz mono.
///
/// Y tuong: tieng doi phuong phat ra loa lai lot vao micro cua minh va bi gui nguoc ve. Ta biet CHINH XAC tieng dang phat
/// (PushFar, goi tu luong phat am thanh), nen uoc luong "duong di cua tieng vong" va tru no khoi micro (Process):
///  1. Can chinh theo BO DEM MAU (khong theo thoi diem khung toi) nen khong bi jitter lich trinh thiet bi.
///  2. Uoc luong do tre tong (loa + phong + micro) bang tuong quan duong bao (moi 0,5 giay), dat cua so loc quanh do tre do.
///  3. Bo loc thich nghi NLMS 2048 tap (128 ms) tren tin hieu da nhan manh (pre-emphasis 0,9) de hoi tu nhanh voi tieng noi.
///  4. Cat sai so kieu Huber de khi HAI BEN CUNG NOI (double-talk) bo loc khong bi tieng cua minh lam hong.
///  5. Bo trieu vong du: giam do lon theo ty le nang luong con lai / nang luong micro, chi khi doi phuong dang noi.
/// Mo phong tren tieng noi tong hop + duong vang 140 ms: suy giam vong ~15 dB sau 4 s, ~25-30 dB khi on dinh.
/// Nen dung tai nghe neu co the: khu vong phan mem khong the hoan hao voi loa to / phong vang.
/// </summary>
public sealed class EchoCanceller
{
    private const int Ring = 1 << 16;              // 4 giay mau
    private const int RingMask = Ring - 1;
    private const int Dec = 16;                    // 1 khoi duong bao = 16 mau = 1 ms
    private const int EnvRing = Ring / Dec;
    private const int EnvMask = EnvRing - 1;
    private const int MaxLagBlocks = 600;          // tim do tre toi da 600 ms
    private const int WindowBlocks = 2000;         // dung ~2 giay duong bao de tuong quan
    private const int MinBlocks = 800;
    private const int Taps = 2048;
    private const int BaseMargin = 512;            // cua so loc bat dau som hon do tre uoc luong 32 ms
    private const int DelayUpdateEveryCalls = 25;  // ~0,5 giay (moi khung 20 ms)
    private const int DelayJumpToMove = 640;       // chi doi cua so khi do tre lech > 40 ms
    private const float Mu = 0.5f;
    private const float PreEmphasis = 0.9f;
    private const float HuberK = 2.5f;
    private const float GainMin = 0.12f;
    private const float FarActiveNorm = Taps * 2e-5f;

    // ---- tieng dang phat (viet tu luong phat, doc tu luong ghi) ----
    private readonly float[] _farRaw = new float[Ring];
    private readonly float[] _farPre = new float[Ring];
    private long _farPos;
    private float _farPrev;

    // ---- micro ----
    private readonly float[] _nearEnv = new float[EnvRing];
    private long _nearPos = -1;
    private long _firstNearBlock;
    private float _nearAcc;
    private int _calls;
    private float _dPrev, _ePrev;

    // ---- bo loc ----
    private readonly float[] _v = new float[Taps];
    private bool _hasDelay;
    private int _delay;
    private int _base;
    private float _sig = 0.02f;
    private float _gain = 1f;

    private float[] _xw = new float[Taps + 2048];
    private float[] _d = new float[2048];
    private float[] _e = new float[2048];

    /// <summary>Goi tu luong phat am thanh voi dung nhung mau dang duoc dua ra loa.</summary>
    public void PushFar(float[] data, int offset, int count)
    {
        long pos = _farPos;                         // chi luong nay ghi
        float prev = _farPrev;
        for (int i = 0; i < count; i++)
        {
            float x = data[offset + i];
            int idx = (int)((pos + i) & RingMask);
            _farRaw[idx] = x;
            _farPre[idx] = x - PreEmphasis * prev;
            prev = x;
        }
        _farPrev = prev;
        Volatile.Write(ref _farPos, pos + count);
    }

    /// <summary>Xu ly 1 khung micro tai cho (count mau float trong [-1, 1]); goi tu luong ghi am.</summary>
    public void Process(float[] near, int count)
    {
        if (count <= 0) return;
        long farPos = Volatile.Read(ref _farPos);
        if (_nearPos < 0)
        {
            _nearPos = farPos;                      // bo dem micro bat dau tai bo dem loa => do tre luon >= 0
            _firstNearBlock = farPos / Dec + 1;
        }
        long t0 = _nearPos;
        _nearPos += count;

        // ---- duong bao micro (dung de uoc luong do tre) ----
        for (int i = 0; i < count; i++)
        {
            _nearAcc += MathF.Abs(near[i]);
            if ((t0 + i + 1) % Dec == 0)
            {
                _nearEnv[(int)(((t0 + i) / Dec) & EnvMask)] = _nearAcc / Dec;
                _nearAcc = 0;
            }
        }

        if (++_calls % DelayUpdateEveryCalls == 0) EstimateDelay(t0 + count, farPos);

        if (!_hasDelay)
        {
            _dPrev = near[count - 1];
            _ePrev = near[count - 1];
            return;                                 // chua biet do tre: giu nguyen tieng micro
        }

        if (_d.Length < count) { _d = new float[count]; _e = new float[count]; }

        // ---- nhan manh micro ----
        float dp = _dPrev;
        for (int i = 0; i < count; i++)
        {
            _d[i] = near[i] - PreEmphasis * dp;
            dp = near[i];
        }
        _dPrev = dp;

        // ---- cua so tieng loa quanh do tre: chi so (t0 - base - (Taps-1)) ... (t0 + count - 1 - base) ----
        int winLen = Taps + count - 1;
        if (_xw.Length < winLen) _xw = new float[winLen];
        long start = t0 - _base - (Taps - 1);
        long maxFar = Volatile.Read(ref _farPos);
        for (int j = 0; j < winLen; j++)
        {
            long fi = start + j;
            _xw[j] = (fi >= 0 && fi < maxFar && fi > maxFar - Ring) ? _farPre[(int)(fi & RingMask)] : 0f;
        }

        float norm = 0;
        for (int j = 0; j < Taps; j++) norm += _xw[j] * _xw[j];

        // ---- NLMS ----
        for (int i = 0; i < count; i++)
        {
            float yhat = Dot(_v, _xw, i, Taps);
            float err = _d[i] - yhat;

            if (norm > FarActiveNorm)
            {
                float ec = err;
                float limit = HuberK * _sig;
                if (MathF.Abs(err) > limit) ec = err > 0 ? limit : -limit;      // double-talk: khong de tieng minh lam hong bo loc
                else
                {
                    _sig += 0.001f * (MathF.Abs(err) - _sig);
                    if (_sig < 1e-4f) _sig = 1e-4f;
                }
                Axpy(_v, _xw, i, Taps, Mu * ec / (norm + 1e-3f + Taps * 1e-5f));
            }

            _e[i] = err;
            if (i + Taps < winLen)
            {
                norm += _xw[i + Taps] * _xw[i + Taps] - _xw[i] * _xw[i];
                if (norm < 0) norm = 0;
            }
        }

        // ---- bo nhan manh + bo trieu vong du ----
        float s = _ePrev;
        double pe = 0, pd = 0;
        for (int i = 0; i < count; i++)
        {
            s = _e[i] + PreEmphasis * s;
            _e[i] = s;
            pe += s * s;
            pd += near[i] * near[i];
        }
        _ePrev = s;

        float target = 1f;
        if (norm > FarActiveNorm)
        {
            double ratio = (pe / count) / (pd / count + 1e-9);
            target = (float)Math.Min(1.0, Math.Max(GainMin, Math.Sqrt(ratio)));
        }

        for (int i = 0; i < count; i++)
        {
            _gain += (target < _gain ? 0.02f : 0.005f) * (target - _gain);       // gap nhanh, nha cham
            near[i] = _e[i] * _gain;
        }
    }

    // ================================================================ UOC LUONG DO TRE
    private void EstimateDelay(long nearEnd, long farPos)
    {
        long endBlk = nearEnd / Dec;
        long startBlk = Math.Max(endBlk - WindowBlocks, _firstNearBlock);
        if (endBlk - startBlk < MinBlocks) return;

        long farStartBlk = startBlk - MaxLagBlocks;
        if (farStartBlk < 0) return;
        if (endBlk * Dec > farPos) return;                          // doi phuong chua phat du lau
        if (farPos - farStartBlk * Dec > Ring - Dec) return;        // vuot vong dem

        int len = (int)(endBlk - startBlk);
        var ne = new float[len];
        for (int j = 0; j < len; j++) ne[j] = _nearEnv[(int)((startBlk + j) & EnvMask)];

        var fe = new float[len + MaxLagBlocks];
        for (int j = 0; j < fe.Length; j++)
        {
            long b0 = (farStartBlk + j) * Dec;
            float acc = 0;
            for (int k = 0; k < Dec; k++) acc += MathF.Abs(_farRaw[(int)((b0 + k) & RingMask)]);
            fe[j] = acc / Dec;
        }

        // trung binh va do lech cua duong bao micro
        double nMean = 0;
        for (int j = 0; j < len; j++) nMean += ne[j];
        nMean /= len;
        var nz = new float[len];
        double nSq = 0;
        for (int j = 0; j < len; j++) { nz[j] = (float)(ne[j] - nMean); nSq += nz[j] * (double)nz[j]; }
        double nNorm = Math.Sqrt(nSq) + 1e-9;
        if (nNorm / Math.Sqrt(len) < 1e-5) return;                  // micro im lang

        // tong luy ke de lay trung binh / do lech cua moi cua so tieng loa trong O(1)
        var ps = new double[fe.Length + 1];
        var ps2 = new double[fe.Length + 1];
        for (int j = 0; j < fe.Length; j++) { ps[j + 1] = ps[j] + fe[j]; ps2[j + 1] = ps2[j] + fe[j] * (double)fe[j]; }

        double best = -1;
        int bestLag = 0;
        for (int lag = 0; lag < MaxLagBlocks; lag++)
        {
            int off = MaxLagBlocks - lag;
            double sum = ps[off + len] - ps[off];
            double sum2 = ps2[off + len] - ps2[off];
            double fVar = sum2 - sum * sum / len;
            if (fVar <= 1e-9) continue;
            double dot = 0;
            for (int j = 0; j < len; j++) dot += nz[j] * (double)fe[off + j];
            double c = dot / (nNorm * Math.Sqrt(fVar) + 1e-9);
            if (c > best) { best = c; bestLag = lag; }
        }
        if (best < 0.2) return;                                     // khong thay vong ro rang

        int newDelay = bestLag * Dec + Dec / 2;
        int newBase = Math.Max(0, newDelay - BaseMargin);

        if (!_hasDelay)
        {
            _delay = newDelay;
            _base = newBase;
            _hasDelay = true;
        }
        else if (Math.Abs(newDelay - _delay) > DelayJumpToMove)
        {
            ShiftWeights(newBase - _base);                          // giu lai phan da hoc cua bo loc
            _delay = newDelay;
            _base = newBase;
        }
    }

    /// <summary>Tap j ung voi do tre (base + Taps - 1 - j): doi base them delta thi trong so dich j' = j + delta.</summary>
    private void ShiftWeights(int delta)
    {
        if (delta == 0) return;
        if (Math.Abs(delta) >= Taps) { Array.Clear(_v); return; }
        if (delta > 0)
        {
            Array.Copy(_v, 0, _v, delta, Taps - delta);
            Array.Clear(_v, 0, delta);
        }
        else
        {
            Array.Copy(_v, -delta, _v, 0, Taps + delta);
            Array.Clear(_v, Taps + delta, -delta);
        }
    }

    // ============================================================== VECTOR HOA
    private static float Dot(float[] a, float[] b, int bOff, int n)
    {
        int vs = Vector<float>.Count;
        var acc = Vector<float>.Zero;
        int i = 0;
        for (; i <= n - vs; i += vs) acc += new Vector<float>(a, i) * new Vector<float>(b, bOff + i);
        float sum = Vector.Sum(acc);
        for (; i < n; i++) sum += a[i] * b[bOff + i];
        return sum;
    }

    private static void Axpy(float[] a, float[] x, int xOff, int n, float k)
    {
        int vs = Vector<float>.Count;
        var kv = new Vector<float>(k);
        int i = 0;
        for (; i <= n - vs; i += vs)
            (new Vector<float>(a, i) + kv * new Vector<float>(x, xOff + i)).CopyTo(a, i);
        for (; i < n; i++) a[i] += k * x[xOff + i];
    }
}
