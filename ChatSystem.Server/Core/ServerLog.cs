namespace ChatSystem.Server.Core;

public static class LogLevels
{
    public const string Info = "INFO";
    public const string Warn = "WARN";
    public const string Error = "ERROR";
    public const string SocketEvent = "SOCKET_EVENT";
}

public sealed record LogEntry(DateTime Time, string Level, string Message);

/// <summary>
/// Kenh log trung tam. Event 'Logged' duoc phat tren thread bat ky
/// -> UI (WPF) phai Dispatcher.Invoke khi subscribe. Sau nay LogService se
/// subscribe vao day de ghi SystemLogs vao DB.
/// </summary>
public sealed class ServerLog
{
    public event Action<LogEntry>? Logged;

    public void Write(string level, string message)
    {
        try { Logged?.Invoke(new LogEntry(DateTime.Now, level, message)); }
        catch { /* subscriber loi khong duoc lam sap Server */ }
    }

    public void Info(string m) => Write(LogLevels.Info, m);
    public void Warn(string m) => Write(LogLevels.Warn, m);
    public void Error(string m) => Write(LogLevels.Error, m);
    public void SocketEvent(string m) => Write(LogLevels.SocketEvent, m);
}