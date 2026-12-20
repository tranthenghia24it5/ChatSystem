namespace ChatSystem.Server.Helpers;

public static class ByteFormat
{
    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int i = 0;
        while (value >= 1024 && i < units.Length - 1)
        {
            value /= 1024;
            i++;
        }
        return i == 0 ? $"{bytes} B" : $"{value:0.##} {units[i]}";
    }

    public static string FormatRate(long bytesPerSecond) => FormatBytes(bytesPerSecond) + "/s";
}
