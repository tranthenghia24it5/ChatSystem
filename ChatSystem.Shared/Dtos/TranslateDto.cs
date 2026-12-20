namespace ChatSystem.Shared.Dtos;

/// <summary>
/// Client->Server (Chat_Translate). Chi gui MessageId: Server tu lay noi dung tu DB
/// (khong tin text do Client gui) va chi dich tin MINH NHAN duoc.
/// TargetLang: ma ngon ngu dich sang, vd "vi", "en", "ja", "zh-CN".
/// </summary>
public sealed class TranslateRequest
{
    public long MessageId { get; set; }
    public string TargetLang { get; set; } = "vi";
}

public sealed class TranslateResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public long MessageId { get; set; }
    public string TranslatedText { get; set; } = "";
    public string SourceLang { get; set; } = "";     // ngon ngu goc do dich vu tu nhan dien (vd "en")
    public string TargetLang { get; set; } = "";
}
