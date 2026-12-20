using System.IO;
using Newtonsoft.Json;

namespace ChatSystem.Server.Core;

public sealed class ServerConfig
{
    public int Port { get; set; } = 9000;

    /// <summary>Cong TCP RIENG cho am thanh / hinh anh cuoc goi (can mo trong tuong lua neu goi qua mang LAN).</summary>
    public int MediaPort { get; set; } = 9001;
    public string ConnectionString { get; set; } = "";

    /// <summary>Dich vu dich (tuy chon, co mac dinh). Endpoint tuong thich Google "translate_a/single".</summary>
    public string TranslateEndpoint { get; set; } = "https://translate.googleapis.com/translate_a/single";
    public int TranslateTimeoutSeconds { get; set; } = 6;

    /// <summary>Thu muc luu tep da gui (tuong doi so voi file .exe neu khong phai duong dan day du).</summary>
    public string StoragePath { get; set; } = "Storage";

    /// <summary>Doc appsettings.json nam canh file .exe (can CopyToOutputDirectory).</summary>
    public static ServerConfig Load(string fileName = "appsettings.json")
    {
        string path = Path.Combine(AppContext.BaseDirectory, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Khong tim thay {fileName} tai: {path}");

        var cfg = JsonConvert.DeserializeObject<ServerConfig>(File.ReadAllText(path)) ?? new ServerConfig();
        if (string.IsNullOrWhiteSpace(cfg.ConnectionString))
            throw new InvalidDataException("ConnectionString trong appsettings.json dang trong.");
        return cfg;
    }
}