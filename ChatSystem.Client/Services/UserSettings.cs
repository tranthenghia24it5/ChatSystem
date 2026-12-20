using System;
using System.IO;
using Newtonsoft.Json;

namespace ChatSystem.Client.Services;

/// <summary>Cai dat cuc bo cua nguoi dung tren may nay (%LOCALAPPDATA%\ChatSystem\settings.json), vd camera da chon.</summary>
public sealed class UserSettings
{
    private static readonly string FilePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatSystem", "settings.json");

    private static UserSettings? _current;

    /// <summary>Moniker cua camera da chon lan gan nhat (null = camera dau tien).</summary>
    public string? CameraMoniker { get; set; }

    public static UserSettings Current => _current ??= Load();

    private static UserSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonConvert.DeserializeObject<UserSettings>(File.ReadAllText(FilePath)) ?? new UserSettings();
        }
        catch { }
        return new UserSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
        }
        catch { }
    }
}
