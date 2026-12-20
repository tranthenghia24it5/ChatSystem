using System.IO;
using Newtonsoft.Json;

namespace ChatSystem.Client.Services;

public sealed class ClientConfig
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 9000;

    /// <summary>Ngon ngu dich tin nhan sang (nut "Dich"): vi, en, ja, ko, zh-CN...</summary>
    public string TranslateLanguage { get; set; } = "vi";

    public static ClientConfig Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path)) return new ClientConfig();
        try { return JsonConvert.DeserializeObject<ClientConfig>(File.ReadAllText(path)) ?? new ClientConfig(); }
        catch { return new ClientConfig(); }
    }
}