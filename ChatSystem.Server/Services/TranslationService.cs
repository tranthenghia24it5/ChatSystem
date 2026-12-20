using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ChatSystem.Server.Services;

public sealed record TranslationResult(string Text, string SourceLang);

/// <summary>
/// Server goi dich vu dich roi tra ket qua ve Client. Mac dinh dung endpoint "gtx" cong khai cua
/// Google Translate (khong can API key - hop de demo; day la endpoint khong chinh thuc, khong co cam ket
/// do on dinh). Muon dung ban chinh thuc / LibreTranslate thi chi can sua rieng ham CallServiceAsync.
/// Co cache (cung noi dung + ngon ngu dich = khong goi lai) va gioi han so request dong thoi.
/// </summary>
public sealed class TranslationService
{
    private const int MaxCacheEntries = 2000;
    private const int MaxGetLength = 1200;       // dai hon thi gui bang POST de khong vuot gioi han URL

    private static readonly HttpClient Http = new();

    private readonly string _endpoint;
    private readonly TimeSpan _timeout;
    private readonly ServerLog _log;
    private readonly SemaphoreSlim _gate = new(4, 4);
    private readonly ConcurrentDictionary<string, TranslationResult> _cache = new();

    public TranslationService(ServerConfig config, ServerLog log)
    {
        _endpoint = config.TranslateEndpoint;
        _timeout = TimeSpan.FromSeconds(Math.Clamp(config.TranslateTimeoutSeconds, 2, 30));
        _log = log;
    }

    /// <summary>Tra ve null neu dich vu loi / het thoi gian (Client se hien thong bao thu lai).</summary>
    public async Task<TranslationResult?> TranslateAsync(string text, string targetLang)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        string key = targetLang + "\n" + text;
        if (_cache.TryGetValue(key, out var cached)) return cached;

        using var cts = new CancellationTokenSource(_timeout);
        bool entered = false;
        try
        {
            await _gate.WaitAsync(cts.Token).ConfigureAwait(false);
            entered = true;
            var result = await CallServiceAsync(text, targetLang, cts.Token).ConfigureAwait(false);
            if (result != null)
            {
                if (_cache.Count >= MaxCacheEntries) _cache.Clear();
                _cache[key] = result;
            }
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                      or OperationCanceledException or JsonException or InvalidCastException)
        {
            _log.Warn($"Dich that bai: {ex.Message}");
            return null;
        }
        finally { if (entered) _gate.Release(); }
    }

    private async Task<TranslationResult?> CallServiceAsync(string text, string targetLang, CancellationToken ct)
    {
        string baseUrl = $"{_endpoint}?client=gtx&sl=auto&tl={Uri.EscapeDataString(targetLang)}&dt=t";

        HttpResponseMessage response;
        if (text.Length <= MaxGetLength)
        {
            response = await Http.GetAsync(baseUrl + "&q=" + Uri.EscapeDataString(text), ct).ConfigureAwait(false);
        }
        else
        {
            using var body = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("q", text) });
            response = await Http.PostAsync(baseUrl, body, ct).ConfigureAwait(false);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"Dich vu dich tra ve HTTP {(int)response.StatusCode}.");
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return Parse(json);
        }
    }

    /// <summary>Dinh dang: [ [ ["ban dich","goc",...], ... ], null, "ma ngon ngu goc", ... ]</summary>
    private static TranslationResult? Parse(string json)
    {
        var root = JArray.Parse(json);
        if (root.Count == 0 || root[0] is not JArray segments) return null;

        var sb = new StringBuilder();
        foreach (var seg in segments)
        {
            if (seg is JArray parts && parts.Count > 0 && parts[0].Type == JTokenType.String)
                sb.Append((string?)parts[0]);
        }
        if (sb.Length == 0) return null;

        string source = root.Count > 2 && root[2].Type == JTokenType.String ? (string?)root[2] ?? "" : "";
        return new TranslationResult(sb.ToString(), source);
    }
}
