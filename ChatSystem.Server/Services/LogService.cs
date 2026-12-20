using System;
using System.Collections.Generic;
using System.Threading.Channels;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;

namespace ChatSystem.Server.Services;

/// <summary>Ghi moi dong log vao bang SystemLogs o nen (gom lo), khong lam cham Server.</summary>
public sealed class LogService : IDisposable
{
    private readonly ServerLog _log;
    private readonly LogRepository _repo;
    private readonly Channel<LogEntry> _channel =
        Channel.CreateUnbounded<LogEntry>(new UnboundedChannelOptions { SingleReader = true });
    private Task? _worker;

    public LogService(ServerLog log, LogRepository repo)
    {
        _log = log;
        _repo = repo;
    }

    public void Start()
    {
        _log.Logged += OnLogged;
        _worker = Task.Run(WriteLoopAsync);
    }

    /// <summary>Ngung nhan log moi, ghi not phan con lai roi dung.</summary>
    public async Task StopAsync()
    {
        _log.Logged -= OnLogged;
        _channel.Writer.TryComplete();
        if (_worker != null) await _worker.ConfigureAwait(false);
    }

    public void Dispose() => _log.Logged -= OnLogged;

    private void OnLogged(LogEntry entry) => _channel.Writer.TryWrite(entry);

    private async Task WriteLoopAsync()
    {
        var reader = _channel.Reader;
        var batch = new List<LogEntry>();
        try
        {
            while (await reader.WaitToReadAsync().ConfigureAwait(false))
            {
                batch.Clear();
                while (batch.Count < 100 && reader.TryRead(out var entry)) batch.Add(entry);

                try { await _repo.InsertBatchAsync(batch.ToArray()).ConfigureAwait(false); }
                catch { /* loi DB khi ghi log: bo qua de khong lam sap Server */ }

                await Task.Delay(300).ConfigureAwait(false);   // gom lo
            }
        }
        catch
        {
            // ket thuc worker
        }
    }
}
